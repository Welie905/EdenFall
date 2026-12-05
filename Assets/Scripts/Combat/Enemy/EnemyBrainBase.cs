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

        /// <summary>申請攻擊權（重複呼叫不會重複排隊）；回傳是否已持有。</summary>
        protected bool RequestAttackToken() => Scheduler == null || Scheduler.RequestToken(this);

        /// <summary>開始出招前搖時通知調度器（停止「未出招」逾時計時）。</summary>
        protected void NotifyAttackStarted() => Scheduler?.NotifyAttackStarted(this);

        /// <summary>出招結束或被中斷時歸還攻擊權。</summary>
        protected void ReleaseAttackToken() => Scheduler?.ReleaseToken(this);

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
            OnInterrupted();
            Scheduler?.Unregister(this);
        }
    }
}
