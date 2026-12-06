using EdenFall.Core;
using TMPro;
using UnityEngine;
#if UNITY_EDITOR || DEBUG
using System.Text;
using UnityEngine.InputSystem;
#endif

namespace EdenFall.UI
{
    /// <summary>
    /// Debug 測試面板（常駐 Canvas；docs/03 Phase 3）：只顯示資訊、以熱鍵操作，不改變遊戲狀態與輸入模式，
    /// 探索與戰鬥中（UI Map 停用、無法點按鈕）也能用。
    /// F1 開關；開啟時 1 補滿 HP／補品／投擲物、2 無敵開關、3 取得全部裝備、4／5 切換跳關目標、6 跳關（僅探索中，不自動存檔）。
    /// 顯示玩家數值、敵人 HP／有效護甲／破甲／淋濕倒數／Boss 階段與攻擊權持有者（皆來自 <see cref="BattleEvents"/>，不讀 Combat 腳本）。
    /// 邏輯只在 Editor／Development Build 編譯；發行版此物件於 Awake 停用。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class DebugPanelController : MonoBehaviour
    {
        [SerializeField, Tooltip("面板文字。")]
        private TMP_Text bodyText;

        [SerializeField, Tooltip("跳關目標場景（依序以 4／5 切換，跳到該場景的預設出生點）。")]
        private string[] jumpTargets =
        {
            "SC001_Home", "SC002_AntiqueYard", "SC003_Guild", "SC004_Checkpoint",
            "SC005_Wasteland", "SC006_SodaFactory", "SC007_BossChamber",
        };

        [SerializeField, Tooltip("面板開啟時的文字刷新間隔（秒，unscaled；暫停中也會刷新）。")]
        private float refreshInterval = 0.1f;

#if UNITY_EDITOR || DEBUG
        private CanvasGroup _group;
        private readonly EnemyHudRoster _enemies = new EnemyHudRoster(3, true);
        private readonly StringBuilder _sb = new StringBuilder();
        private int _tokenHolderId;
        private int _jumpIndex;
        private bool _open;
        private float _refreshLeft;
        private string _lastCommand = "—";

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            SetOpen(false);
            BattleEvents.EnemyStatusChanged += HandleEnemyStatus;
            BattleEvents.BossPhaseChanged += HandleBossPhase;
            BattleEvents.AttackTokenChanged += HandleTokenChanged;
            BattleEvents.BattleEnded += HandleBattleEnded;
            BattleEvents.BattleAborted += HandleBattleAborted;
        }

        private void OnDestroy()
        {
            BattleEvents.EnemyStatusChanged -= HandleEnemyStatus;
            BattleEvents.BossPhaseChanged -= HandleBossPhase;
            BattleEvents.AttackTokenChanged -= HandleTokenChanged;
            BattleEvents.BattleEnded -= HandleBattleEnded;
            BattleEvents.BattleAborted -= HandleBattleAborted;
        }

        private void Update()
        {
            // 淋濕倒數與 HUD 相同用遊戲時間；面板關閉時也持續遞減，打開時數字才正確。
            _enemies.Tick(Time.deltaTime);

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && CoreServices.IsReady)
            {
                if (keyboard.f1Key.wasPressedThisFrame) SetOpen(!_open);
                if (_open) HandleCommands(keyboard);
            }

            if (!_open) return;
            _refreshLeft -= Time.unscaledDeltaTime;
            if (_refreshLeft > 0f) return;
            _refreshLeft = Mathf.Max(0.02f, refreshInterval);
            Refresh();
        }

        // ------------------------------------------------------------------ 指令

        private void HandleCommands(Keyboard keyboard)
        {
            if (keyboard.digit1Key.wasPressedThisFrame) RefillAll();
            if (keyboard.digit2Key.wasPressedThisFrame) ToggleInvincible();
            if (keyboard.digit3Key.wasPressedThisFrame) CollectEquipment();
            if (keyboard.digit4Key.wasPressedThisFrame) StepJumpTarget(-1);
            if (keyboard.digit5Key.wasPressedThisFrame) StepJumpTarget(1);
            if (keyboard.digit6Key.wasPressedThisFrame) JumpToTarget();
        }

        private void RefillAll()
        {
            if (CoreServices.TryGet(out PlayerStats stats)) stats.RestoreFull();
            if (CoreServices.TryGet(out InventoryManager inventory))
            {
                inventory.RefillPotions();
                inventory.RefillThrowables();
            }
            Report("補滿 HP／補品／投擲物");
        }

        private void ToggleInvincible()
        {
            if (!CoreServices.TryGet(out PlayerStats stats)) return;
            stats.DebugInvincible = !stats.DebugInvincible;
            Report($"無敵 {(stats.DebugInvincible ? "開" : "關")}");
        }

        private void CollectEquipment()
        {
            if (!CoreServices.TryGet(out PlayerStats stats)) return;
            stats.DebugCollectAllEquipment();
            Report($"取得全部裝備（Atk {stats.Attack} / Def {stats.Defense}）");
        }

        private void StepJumpTarget(int delta)
        {
            _jumpIndex = DebugPanelFormatter.Cycle(_jumpIndex, delta, jumpTargets != null ? jumpTargets.Length : 0);
            Refresh();
        }

        private void JumpToTarget()
        {
            if (jumpTargets == null || jumpTargets.Length == 0) return;
            string target = jumpTargets[_jumpIndex];
            bool ok = CoreServices.TryGet(out SceneFlowController flow) && flow.RequestPortalTransition(target, null, false);
            Report(ok ? $"跳關 → {target}" : $"跳關被拒絕（只能在探索中、且沒有流程進行時）：{target}");
        }

        private void Report(string message)
        {
            _lastCommand = message;
            Debug.Log($"[DebugPanel] {message}");
            Refresh();
        }

        // ------------------------------------------------------------------ 事件

        private void HandleEnemyStatus(EnemyHudStatus status) => _enemies.Apply(status);

        private void HandleBossPhase(int enemyId, BossHudPhase phase) => _enemies.SetBossPhase(enemyId, phase);

        private void HandleTokenChanged(int holderEnemyId) => _tokenHolderId = holderEnemyId;

        private void HandleBattleEnded(BattleOutcome outcome, BattleContext context) => ClearEnemies();

        private void HandleBattleAborted(BattleContext context) => ClearEnemies();

        private void ClearEnemies()
        {
            _enemies.Clear();
            _tokenHolderId = 0;
        }

        // ------------------------------------------------------------------ 顯示

        private void SetOpen(bool open)
        {
            _open = open;
            // 只顯示，不擋滑鼠。
            _group.alpha = open ? 1f : 0f;
            _group.interactable = false;
            _group.blocksRaycasts = false;
            _refreshLeft = 0f;
            if (open) Refresh();
        }

        private void Refresh()
        {
            if (!_open || bodyText == null) return;
            _sb.Clear();
            _sb.AppendLine("<b>Debug 面板</b>　F1 關閉");

            if (CoreServices.TryGet(out GameStateManager state)) _sb.Append("狀態：").AppendLine(state.CurrentState.ToString());
            if (CoreServices.TryGet(out PlayerStats stats))
            {
                _sb.Append("玩家 HP ").Append(stats.Hp).Append('/').Append(stats.MaxHp)
                   .Append("　Atk ").Append(stats.Attack).Append(" Def ").Append(stats.Defense)
                   .Append("　無敵：").AppendLine(stats.DebugInvincible ? "<color=#FFD24D>開</color>" : "關");
            }
            if (CoreServices.TryGet(out InventoryManager inventory))
            {
                _sb.Append("補品 ").Append(inventory.Potions).Append('/').Append(inventory.MaxPotions)
                   .Append("　投擲物 ").Append(inventory.Throwables).Append('/').Append(inventory.MaxThrowables).AppendLine();
            }
            string target = jumpTargets != null && jumpTargets.Length > 0 ? jumpTargets[_jumpIndex] : "（未設定）";
            _sb.Append("跳關目標：").AppendLine(target);
            _sb.AppendLine("1 補滿　2 無敵　3 全裝備　4/5 選目標　6 跳關");

            _sb.AppendLine("— 敵人（◆ = 攻擊權）—");
            bool any = false;
            for (int i = 0; i < _enemies.SlotCount; i++)
            {
                if (!_enemies.TryGetEntry(i, out EnemyHudEntry entry)) continue;
                any = true;
                _sb.AppendLine(DebugPanelFormatter.EnemyLine(entry, entry.Status.EnemyId == _tokenHolderId));
            }
            if (!any) _sb.AppendLine("（無）");

            _sb.Append("最後指令：").Append(_lastCommand);
            bodyText.text = _sb.ToString();
        }
#else
        private void Awake()
        {
            gameObject.SetActive(false);
        }
#endif
    }
}
