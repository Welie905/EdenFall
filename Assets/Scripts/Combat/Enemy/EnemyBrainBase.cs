using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 敵人 AI 的生成接口：BattleTransitionManager 生成敵人後呼叫 <see cref="Bind"/> 交付目標與攻擊權調度器。
    /// 不同 AI（近戰、遠程、精英、Boss）各自實作，生成端不需知道具體型別。
    /// </summary>
    public interface IEnemyBrain
    {
        /// <summary>交付追擊目標與本場戰鬥的攻擊權調度器（可為 null：不排隊，直接出手）。</summary>
        void Bind(Transform target, EnemyTurnScheduler scheduler);
    }

    /// <summary>
    /// 敵人 AI 共用基底：開戰延遲、目標、攻擊權 Token 的申請／歸還，以及中斷與死亡時的清理。
    /// 子類別只寫自己的行為（<see cref="Think"/>）與被中斷時的重置（<see cref="OnInterrupted"/>）。
    /// </summary>
    [RequireComponent(typeof(EnemyCombatant))]
    public abstract class EnemyBrainBase : MonoBehaviour, IEnemyBrain, IEnemyTurnTaker
    {
        [SerializeField, Tooltip("開戰後多久才開始行動（秒）。")]
        private float initialDelay = 0.5f;

        private float _delayLeft;

        /// <summary>戰鬥本體（HP、硬直、面向、移動）。</summary>
        protected EnemyCombatant Self { get; private set; }
        /// <summary>追擊目標（玩家 Root）。</summary>
        protected Transform Target { get; private set; }
        /// <summary>追擊目標的 2D 戰鬥狀態機（可為 null，供困難模式偵測玩家蓄力等狀態）。</summary>
        protected CombatStateMachine TargetCombat { get; private set; }
        /// <summary>本場攻擊權調度器；null 代表不排隊（單獨測試或 Boss 單挑）。</summary>
        protected EnemyTurnScheduler Scheduler { get; private set; }

        /// <inheritdoc />
        public virtual bool CanHoldToken => Self != null && Self.CanAct;

        /// <summary>初始化；子類別覆寫時須呼叫 base.Awake()。</summary>
        protected virtual void Awake()
        {
            Self = GetComponent<EnemyCombatant>();
            Self.Interrupted += HandleInterrupted;
            Self.Died += HandleDied;
            _delayLeft = initialDelay;
        }

        /// <summary>清理；子類別覆寫時須呼叫 base.OnDestroy()。</summary>
        protected virtual void OnDestroy()
        {
            if (Self != null)
            {
                Self.Interrupted -= HandleInterrupted;
                Self.Died -= HandleDied;
            }
            Scheduler?.Unregister(this);
        }

        /// <inheritdoc />
        public void Bind(Transform target, EnemyTurnScheduler scheduler)
        {
            Target = target;
            TargetCombat = target != null ? target.GetComponent<CombatStateMachine>() : null;
            if (Scheduler != scheduler)
            {
                Scheduler?.Unregister(this);
                Scheduler = scheduler;
                Scheduler?.Register(this);
            }
        }

        /// <summary>只設定追擊目標（不加入攻擊權調度）。</summary>
        public void SetTarget(Transform target)
        {
            Target = target;
            TargetCombat = target != null ? target.GetComponent<CombatStateMachine>() : null;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_delayLeft > 0f)
            {
                _delayLeft -= dt;
                return;
            }
            Think(dt);
        }

        /// <summary>每幀行為（開戰延遲結束後才呼叫）。</summary>
        protected abstract void Think(float deltaTime);

        /// <summary>被命中、暈眩、彈反或死亡時呼叫：關閉判定、回到待機。</summary>
        protected abstract void OnInterrupted();

        /// <summary>目前是否持有攻擊權（沒有調度器時恆為 true）。</summary>
        protected bool HasAttackToken => Scheduler == null || Scheduler.HasToken(this);

        /// <summary>目前是否持有困難模式遠程掩護槽。</summary>
        protected bool HasAssistToken => Scheduler != null && Scheduler.HasAssistToken(this);

        /// <summary>申請攻擊權（重複呼叫不會重複排隊）；回傳是否已持有。</summary>
        protected bool RequestAttackToken() => Scheduler == null || Scheduler.RequestToken(this);

        /// <summary>困難模式申請遠程掩護槽（一般模式恆為 false）。</summary>
        protected bool RequestAssistToken() => Scheduler != null && Scheduler.RequestAssistToken(this);

        /// <summary>開始出招前搖時通知調度器（停止「未出招」逾時計時）。</summary>
        protected void NotifyAttackStarted()
        {
#if UNITY_EDITOR || DEBUG
            TraceAttackStarted();
#endif
            Scheduler?.NotifyAttackStarted(this);
        }

        /// <summary>出招結束或被中斷時歸還攻擊權與掩護槽。</summary>
        protected void ReleaseAttackToken()
        {
#if UNITY_EDITOR || DEBUG
            TraceAttackEnded("歸還");
#endif
            Scheduler?.ReleaseToken(this);
            Scheduler?.ReleaseAssistToken(this);
        }

        /// <summary>單獨歸還困難模式遠程掩護槽。</summary>
        protected void ReleaseAssistToken()
        {
            Scheduler?.ReleaseAssistToken(this);
        }

#if UNITY_EDITOR || DEBUG
        // 群戰驗收用：記錄每次出招的開始／結束幀，並在兩隻以上敵人同時處於出招中時警告（重疊出手）。
        private static readonly System.Collections.Generic.List<EnemyBrainBase> s_attacking = new System.Collections.Generic.List<EnemyBrainBase>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAttackTrace() => s_attacking.Clear();

        private void TraceAttackStarted()
        {
            if (Scheduler == null) return;
            s_attacking.RemoveAll(b => b == null);
            bool hasToken = Scheduler.HasToken(this);
            Debug.Log($"[EnemyTurnScheduler] 出招開始 ▶ {name}@x={transform.position.x:F1}（持權 {(hasToken ? "是" : "否")}，t={Time.time:F2}，frame={Time.frameCount}）");
            foreach (EnemyBrainBase other in s_attacking)
            {
                if (other != this) Debug.LogWarning($"[EnemyTurnScheduler] 重疊出手！{name} 開始出招時 {other.name} 仍在出招中（frame={Time.frameCount}）");
            }
            if (!hasToken) Debug.LogWarning($"[EnemyTurnScheduler] 未持攻擊權就出招：{name}（frame={Time.frameCount}）");
            if (!s_attacking.Contains(this)) s_attacking.Add(this);
        }

        private void TraceAttackEnded(string reason)
        {
            if (!s_attacking.Remove(this)) return;
            Debug.Log($"[EnemyTurnScheduler] 出招結束 ■ {name}（{reason}，t={Time.time:F2}，frame={Time.frameCount}）");
        }
#endif

        /// <summary>目前套用的遊戲難度（動態讀取，支援暫停選單即時切換）。</summary>
        protected GameDifficulty CurrentDifficulty => DifficultyManager.CurrentOrDefault;

        /// <summary>目前是否為困難模式。</summary>
        protected bool IsHardMode => CurrentDifficulty == GameDifficulty.Hard;

        /// <summary>依目前難度計算敵人招式攻擊力。</summary>
        protected int CalculateMoveAttack(float moveMultiplier)
        {
            return Self != null && Self.Data != null
                ? CombatDamageCalculator.MoveAttack(Self.Data.Attack, moveMultiplier, CurrentDifficulty)
                : 0;
        }

        /// <summary>水平距離（目標 X − 自己 X）；沒有目標時為 0。</summary>
        protected float DeltaXToTarget => Target != null ? Target.position.x - transform.position.x : 0f;

        /// <summary>轉向目標（距離極近時不轉，避免抖動）。</summary>
        protected void FaceTarget()
        {
            float dx = DeltaXToTarget;
            if (Mathf.Abs(dx) > 0.05f) Self.SetFacing(dx > 0f ? 1 : -1);
        }

        private void HandleInterrupted()
        {
#if UNITY_EDITOR || DEBUG
            if (Scheduler != null && Scheduler.HasToken(this))
            {
                Debug.Log($"[EnemyTurnScheduler] 受擊交還 ← {name}@x={transform.position.x:F1}（t={Time.time:F2}）");
            }
#endif
            ReleaseAttackToken();
            OnInterrupted();
        }

        private void HandleDied(EnemyCombatant _)
        {
#if UNITY_EDITOR || DEBUG
            TraceAttackEnded("死亡");
#endif
            OnInterrupted();
            Scheduler?.Unregister(this);
        }
    }
}
