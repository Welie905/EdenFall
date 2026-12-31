using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 遠程小怪的困難模式。共用流程在 <see cref="DuelistBrain"/>，招式與權重在 <see cref="HardRangedRules"/>；
    /// 本檔是他獨有的部分：保持距離、被貼近就跳開、隊友主攻時改用掩護槽打單發。
    /// </summary>
    public sealed partial class RangedEnemyAI
    {
        [Header("困難模式")]
        [SerializeField, Tooltip("招式表（順序同 RangedDuelMove）。")]
        private DuelMove[] duelMoves = HardRangedRules.CreateMoves();

        [SerializeField, Tooltip("節奏與架勢。")]
        private DuelTuning duelTuning = new DuelTuning
        {
            postureMax = 50f,
            postureRegenDelay = 2f,
            postureRegen = 10f,
            postureLight = 6f,
            postureHeavy = 20f,
            postureBreakStun = 2f,
            reactionTime = 0.25f,
            thinkPause = new Vector2(0.3f, 0.9f),
            speedMultiplier = 1.5f,
            dodgeCatchChance = 0.7f,
            chainChance = 0f,
            evadeDistance = 3f,
            evadeDuration = 0.28f,
            evadeRecovery = 0.3f,
            evadeCooldown = 4f,
        };

        [SerializeField, Tooltip("子彈被彈回來打中時累積的架勢（預設一發就崩潰）。")]
        private float postureReflect = 50f;

        [SerializeField, Tooltip("玩家比這更近就跳開（公尺，水平）。")]
        private float evadeRange = 2f;

        [SerializeField, Tooltip("玩家比自己高出這麼多就往上打（公尺）。")]
        private float antiAirHeight = 0.85f;

        [SerializeField, Tooltip("往上打的仰角（度）。")]
        private float antiAirAngle = 14f;

        private float _keepRange = 5f;
        private float _keepLeft;

        // 別人正在主攻：這一輪只能掩護。
        private bool Assisting => !HasAttackToken && Scheduler.Holder != null;

        /// <inheritdoc />
        protected override DuelTuning Tuning => duelTuning;
        /// <inheritdoc />
        protected override DuelMove[] Moves => duelMoves;
        /// <inheritdoc />
        protected override TelegraphController Telegraph => null; // 沒有紅光招
        /// <inheritdoc />
        protected override float BaseMoveSpeed => moveSpeed;
        /// <inheritdoc />
        protected override int FeintFollowUp => (int)RangedDuelMove.Burst;
        /// <inheritdoc />
        protected override bool ShrugsOffHits => false; // 被貼身砍到就會中斷
        /// <inheritdoc />
        protected override float GroupMercy => 0.6f;

        /// <inheritdoc />
        protected override float MoveWeight(int move, float distance) => HardRangedRules.Weight((RangedDuelMove)move, BuildContext(distance));

        private MobDuelContext BuildContext(float distance) => new MobDuelContext
        {
            Distance = distance,
            EvadeReady = EvadeReady,
            Assisting = Assisting,
            GuardHabit = Reader.GuardHabit,
            DodgeHabit = Reader.DodgeHabit,
            ParryHabit = Reader.ParryHabit,
        };

        // 有隊友要主攻時只用掩護槽，不搶他們的攻擊權；沒人要用時才自己主攻。
        /// <inheritdoc />
        protected override bool TakeTurn()
        {
            if (HasAttackToken || RequestAssistToken()) return true;
            return Scheduler.Holder == null && Scheduler.QueueCount == 0 && RequestAttackToken();
        }

        /// <inheritdoc />
        protected override bool BeforeNeutral(float dt, float distance)
        {
            FaceTargetNow();
            return !HasQueuedMove && distance <= evadeRange && TryEvade(false, (int)RangedDuelMove.PointBlank);
        }

        /// <inheritdoc />
        protected override bool React(PlayerIntent intent, float distance, float roll)
        {
            switch (HardRangedRules.React(intent, BuildContext(distance), roll))
            {
                case RangedReaction.Shot: return BeginOrQueue((int)RangedDuelMove.Shot);
                case RangedReaction.EvadeBack: return TryEvade(false, (int)RangedDuelMove.PointBlank);
                default: return false;
            }
        }

        // 在偏好距離帶內換位置，不站樁。
        /// <inheritdoc />
        protected override void Footwork(float dt, float dx, float distance)
        {
            if ((_keepLeft -= dt) <= 0f)
            {
                _keepRange = Random.Range(preferredMinRange, preferredMaxRange);
                _keepLeft = Random.Range(0.8f, 1.8f);
            }
            float off = distance - _keepRange;
            Self.Move(Mathf.Abs(off) > 0.3f ? Mathf.Sign(dx) * Mathf.Sign(off) * moveSpeed * duelTuning.speedMultiplier : 0f);
        }

        /// <inheritdoc />
        protected override float PostureFor(EnemyHitReport hit) => hit.FromReflectedProjectile ? postureReflect : base.PostureFor(hit);

        /// <inheritdoc />
        protected override EnemyCueEvent? CueFor(int move) =>
            Assisting || Moves[move].strikes.Length > 1 ? EnemyCueEvent.HardRangedBurst : (EnemyCueEvent?)null;

        /// <inheritdoc />
        protected override void OpenStrike(DuelStrike strike) =>
            Fire(strike.damage, HardRangedRules.ComputeShotAngleDeg(Target.position.y - transform.position.y, antiAirHeight, antiAirAngle));

        /// <inheritdoc />
        protected override void CloseStrikes() { } // 子彈射出去就不歸他管
    }
}
