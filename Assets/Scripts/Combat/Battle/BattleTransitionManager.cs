using System.Collections.Generic;
using EdenFall.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EdenFall.Combat
{
    /// <summary>
    /// 2D 戰鬥流程控制（Bootstrap 常駐）：
    /// 收到 <see cref="BattleEvents.BattleRequested"/> 時請 SceneFlowController 載入戰場；戰場載入後在 <see cref="BattleArena"/>
    /// 生成 2D 玩家與敵群並套用開戰型態（投擲先制暈眩／敵先碰到的開場硬直）；
    /// 監看勝敗並發起結算（勝利先發掉落）；處理暫停選單的撤退請求（強制戰拒絕）。
    /// 不存取任何 3D 物件：3D 端的凍結與還原由 Exploration 訂閱 BattleEvents 自行處理。
    /// </summary>
    public sealed class BattleTransitionManager : MonoBehaviour
    {
        [SerializeField, Tooltip("2D 玩家 Prefab（Root 掛 CombatStateMachine）。")]
        private CombatStateMachine player2DPrefab;

        [SerializeField, Tooltip("敵人全滅後等待幾秒再結算（讓最後一擊演出）。")]
        private float victoryDelay = 1.0f;

        [SerializeField, Tooltip("玩家 HP 歸零後等待幾秒再進戰敗過場。")]
        private float defeatDelay = 0.8f;

        [SerializeField, Tooltip("Debug 直啟戰場（BattleContext 沒有敵群）時使用的編隊；僅 Editor／Development Build 生效。")]
        private BattleEncounterProfile debugFallbackProfile;

        [SerializeField, Tooltip("敵人取得攻擊權後必須開始出招的期限，逾時強制轉交（docs/02 §6 TurnTokenTimeout）。")]
        private float turnTokenTimeout = 2.5f;

        [SerializeField, Tooltip("開始出招後最多持有攻擊權的秒數（保底回收）。")]
        private float maxAttackHold = 4f;

        [SerializeField, Tooltip("攻擊權轉交給下一隻敵人前的間隔秒數。")]
        private float tokenHandoffGap = 0.25f;

        private readonly List<EnemyCombatant> _enemies = new List<EnemyCombatant>();
        private EnemyTurnScheduler _scheduler;
        private CombatStateMachine _player;
        private BattleContext _context;
        private BattleOutcome _pendingOutcome;
        private float _pendingDelay = -1f;
        private int _publishedTokenHolderId;

        private void Awake()
        {
            CoreServices.Register(this);
            _scheduler = new EnemyTurnScheduler(turnTokenTimeout, maxAttackHold, tokenHandoffGap);
#if UNITY_EDITOR || DEBUG
            _scheduler.TokenGranted += taker => Debug.Log($"[EnemyTurnScheduler] 攻擊權 → {DescribeTaker(taker)}（t={Time.time:F2}，frame={Time.frameCount}）");
            _scheduler.TokenRevoked += taker => Debug.Log($"[EnemyTurnScheduler] 強制回收 ← {DescribeTaker(taker)}（t={Time.time:F2}，frame={Time.frameCount}）");
#endif
        }

#if UNITY_EDITOR || DEBUG
        private static string DescribeTaker(IEnemyTurnTaker taker)
        {
            return taker is Component c && c != null ? $"{c.name}@x={c.transform.position.x:F1}" : "?";
        }
#endif

        private void OnEnable()
        {
            BattleEvents.BattleRequested += HandleBattleRequested;
            BattleEvents.BattleStarted += HandleBattleStarted;
            BattleEvents.BattleEnded += HandleBattleEnded;
            BattleEvents.BattleAborted += HandleBattleAborted;
            BattleEvents.RetreatRequested += HandleRetreatRequested;
        }

        private void OnDisable()
        {
            BattleEvents.BattleRequested -= HandleBattleRequested;
            BattleEvents.BattleStarted -= HandleBattleStarted;
            BattleEvents.BattleEnded -= HandleBattleEnded;
            BattleEvents.BattleAborted -= HandleBattleAborted;
            BattleEvents.RetreatRequested -= HandleRetreatRequested;
        }

        private void OnDestroy()
        {
            CoreServices.Unregister(this);
        }

        /// <summary>目前戰鬥是否可撤退（有戰鬥且非強制戰）。</summary>
        public bool CanRetreat => _context != null && !_context.IsForced;

        // ------------------------------------------------------------------ 事件

        private void HandleBattleRequested(BattleContext context)
        {
            if (context == null || !CoreServices.TryGet(out SceneFlowController flow)) return;
            if (!flow.EnterBattle(context))
            {
#if UNITY_EDITOR || DEBUG
                Debug.LogWarning($"[BattleTransitionManager] 開戰請求被拒絕（場景 {context.BattleSceneName}）。");
#endif
            }
        }

        private void HandleBattleStarted(BattleContext context)
        {
            Clear();
            _context = context;
            BattleArena arena = BattleArena.FindIn(SceneManager.GetSceneByName(context.BattleSceneName));
            if (arena == null)
            {
                Debug.LogError($"[BattleTransitionManager] 戰場 {context.BattleSceneName} 沒有 BattleArena，無法生成戰鬥單位；改以撤退結束戰鬥。");
                ScheduleFailsafeExit();
                return;
            }

            SpawnPlayer(arena, context);
            SpawnEnemies(arena, ResolveEnemies(context, arena), context.EncounterType == EncounterType.PlayerFirstStrike);
            if (arena.BattleCamera != null && _player != null) arena.BattleCamera.SetTarget(_player.transform);
            LogEconomy("開戰", context);

            // 玩家或敵人生成失敗時戰鬥永遠無法結算（強制戰無法撤退），改以撤退結束，避免卡死。
            if (_player == null || _enemies.Count == 0)
            {
                Debug.LogError($"[BattleTransitionManager] 戰場 {context.BattleSceneName} 生成失敗（玩家 {(_player != null ? "有" : "無")}、敵人 {_enemies.Count} 隻）；改以撤退結束戰鬥。");
                ScheduleFailsafeExit();
            }
        }

        // 錯誤保底：以撤退結算（不發掉落、不設勝利旗標）；Update 會等狀態進入 Combat 後才執行。
        private void ScheduleFailsafeExit() => Schedule(BattleOutcome.Retreat, 0f);

        private void HandleBattleEnded(BattleOutcome outcome, BattleContext context)
        {
            LogEconomy($"結算 {outcome}", context);
            Clear();
        }

        // 資源經濟檢算用：開戰與結算時的 HP、補品、投擲物與攻防（攻防含隱藏房裝備加成）。
        private static void LogEconomy(string label, BattleContext context)
        {
#if UNITY_EDITOR || DEBUG
            string encounter = context != null && context.Profile != null ? context.Profile.name : context != null ? context.BattleSceneName : "?";
            string stats = CoreServices.TryGet(out PlayerStats ps) ? $"HP {ps.Hp}/{ps.MaxHp}、Atk {ps.Attack} / Def {ps.Defense}" : "PlayerStats 不在";
            string items = CoreServices.TryGet(out InventoryManager inv) ? $"補品 {inv.Potions}/{inv.MaxPotions}、投擲物 {inv.Throwables}" : "Inventory 不在";
            Debug.Log($"[Economy] {label}｜{encounter}｜{stats}｜{items}（t={Time.time:F1}）");
#endif
        }

        private void HandleBattleAborted(BattleContext context) => Clear();

        private void HandleRetreatRequested()
        {
            if (!CanRetreat || _pendingDelay >= 0f) return;
            if (CoreServices.TryGet(out SceneFlowController flow)) flow.ExitBattle(BattleOutcome.Retreat);
        }

        // ------------------------------------------------------------------ 生成

        private IReadOnlyList<EnemyData> ResolveEnemies(BattleContext context, BattleArena arena)
        {
#if UNITY_EDITOR || DEBUG
            // 直啟戰場：優先用該戰場指定的 Debug 編隊（例如 Battle_Boss 直接打 Boss），其次用通用 Debug 編隊。
            BattleEncounterProfile fallback = arena.DebugEncounterProfile != null ? arena.DebugEncounterProfile : debugFallbackProfile;
            if (context.Enemies.Count == 0 && fallback != null)
            {
                context.WithProfile(fallback);
            }
#endif
            return context.Enemies;
        }

        private void SpawnPlayer(BattleArena arena, BattleContext context)
        {
            if (player2DPrefab == null)
            {
                Debug.LogError("[BattleTransitionManager] 未指定 2D 玩家 Prefab。", this);
                return;
            }
            _player = Instantiate(player2DPrefab, arena.PlayerSpawn.position, Quaternion.identity, arena.transform);
            _player.Defeated += HandlePlayerDefeated;
            _player.BeginBattle(context.EncounterType == EncounterType.EnemyAmbush);
        }

        private void SpawnEnemies(BattleArena arena, IReadOnlyList<EnemyData> enemies, bool firstStrike)
        {
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyData data = enemies[i];
                if (data == null || data.BattlePrefab == null)
                {
                    Debug.LogError($"[BattleTransitionManager] 敵人資料 {(data != null ? data.name : "null")} 缺少 BattlePrefab。", this);
                    continue;
                }
                GameObject instance = Instantiate(data.BattlePrefab, arena.EnemySpawnPosition(i), Quaternion.identity, arena.transform);
                EnemyCombatant enemy = instance.GetComponent<EnemyCombatant>();
                if (enemy == null)
                {
                    Debug.LogError($"[BattleTransitionManager] {data.BattlePrefab.name} 缺少 EnemyCombatant。", instance);
                    continue;
                }
                enemy.Initialize(data);
                if (_player != null) enemy.SetFacing(_player.transform.position.x < instance.transform.position.x ? -1 : 1);
                IEnemyBrain brain = instance.GetComponent<IEnemyBrain>();
                if (brain != null && _player != null) brain.Bind(_player.transform, _scheduler);
                enemy.Died += HandleEnemyDied;
                // 投擲命中開戰：第 1 隻敵人帶先制暈眩（Boss 免疫）。
                if (firstStrike && _enemies.Count == 0 && data.Tier != EnemyTier.Boss) enemy.Stun(data.PreemptiveStunDuration);
                _enemies.Add(enemy);
            }
        }

        // ------------------------------------------------------------------ 勝敗

        private void HandleEnemyDied(EnemyCombatant enemy)
        {
            _enemies.Remove(enemy);
            if (_enemies.Count == 0 && _pendingDelay < 0f && _player != null && _player.IsAlive)
            {
                Schedule(BattleOutcome.Victory, victoryDelay);
            }
        }

        private void HandlePlayerDefeated()
        {
            if (_pendingDelay >= 0f && _pendingOutcome == BattleOutcome.Victory) return;
            Schedule(BattleOutcome.Defeat, defeatDelay);
        }

        private void Schedule(BattleOutcome outcome, float delay)
        {
            _pendingOutcome = outcome;
            _pendingDelay = Mathf.Max(0f, delay);
        }

        private void Update()
        {
            _scheduler.SetHardMode(DifficultyManager.IsHardActive);
            _scheduler.Tick(Time.deltaTime);
            PublishTokenHolder();
            if (_pendingDelay < 0f) return;
            _pendingDelay -= Time.deltaTime;
            if (_pendingDelay > 0f) return;
            if (!CoreServices.TryGet(out SceneFlowController flow) || !CoreServices.TryGet(out GameStateManager state)) return;
            // 暫停中不結算（timeScale 0 時倒數也停住）；流程忙碌時下一幀重試。
            if (state.CurrentState != GameState.Combat || flow.IsBusy) return;

            BattleOutcome outcome = _pendingOutcome;
            BattleEncounterProfile profile = _context != null ? _context.Profile : null;
            if (flow.ExitBattle(outcome))
            {
                _pendingDelay = -1f;
                if (outcome == BattleOutcome.Victory) LootDropper.Grant(profile);
            }
        }

        // 攻擊權持有者變化時發布給 Debug 面板（正常歸還不會觸發調度器事件，所以每幀比對）。
        private void PublishTokenHolder()
        {
            int holderId = _scheduler.Holder is Component c && c != null && c.TryGetComponent(out EnemyCombatant enemy) ? enemy.HudId : 0;
            if (holderId == _publishedTokenHolderId) return;
            _publishedTokenHolderId = holderId;
            BattleEvents.RaiseAttackTokenChanged(holderId);
        }

        private void Clear()
        {
            if (_player != null) _player.Defeated -= HandlePlayerDefeated;
            foreach (EnemyCombatant enemy in _enemies)
            {
                if (enemy != null) enemy.Died -= HandleEnemyDied;
            }
            _enemies.Clear();
            _scheduler.Clear();
            _player = null;
            _context = null;
            _pendingDelay = -1f;
        }
    }
}
