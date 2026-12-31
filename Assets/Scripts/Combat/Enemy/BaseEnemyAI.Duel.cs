using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 近戰小怪的困難模式（小弟與老鼠共用）。共用流程在 <see cref="DuelistBrain"/>，招式與權重在 <see cref="HardMeleeRules"/>；
    /// 本檔是小怪獨有的部分：多隻同場時輪流上前、其餘的繞圈包夾，以及穿過隊友。
    /// </summary>
    public sealed partial class BaseEnemyAI
    {
        [Header("困難模式：小弟")]
        [SerializeField, Tooltip("招式表（順序同 MobDuelMove）。")]
        private DuelMove[] gruntMoves = HardMeleeRules.CreateGruntMoves();

        [SerializeField, Tooltip("節奏與架勢：完美格擋兩次就崩潰。")]
        private DuelTuning gruntTuning = new DuelTuning
        {
            postureMax = 60f,
            postureRegenDelay = 2f,
            postureRegen = 10f,
            postureLight = 6f,
            postureHeavy = 20f,
            postureParry = 30f,
            postureBreakStun = 1.8f,
            reactionTime = 0.25f,
            thinkPause = new Vector2(0.1f, 0.45f),
            speedMultiplier = 1.5f,
            dodgeCatchChance = 0.85f,
            chainChance = 0.35f,
            maxChain = 1,
            evadeDistance = 2.4f,
            evadeDuration = 0.26f,
            evadeRecovery = 0.3f,
            evadeCooldown = 2.6f,
        };

        [Header("困難模式：老鼠")]
        [SerializeField, Tooltip("HP 上限不高於此值的敵人使用老鼠的招式表與節奏。")]
        private int nimbleMaxHp = 30;

        [SerializeField, Tooltip("招式表（順序同 MobDuelMove）。")]
        private DuelMove[] ratMoves = HardMeleeRules.CreateRatMoves();

        [SerializeField, Tooltip("節奏與架勢：練習戰，完美格擋一次就崩潰，停頓較長。")]
        private DuelTuning ratTuning = new DuelTuning
        {
            postureMax = 30f,
            postureRegenDelay = 2f,
            postureRegen = 10f,
            postureLight = 5f,
            postureHeavy = 20f,
            postureParry = 30f,
            postureBreakStun = 1.6f,
            reactionTime = 0.3f,
            thinkPause = new Vector2(0.35f, 0.9f),
            speedMultiplier = 1.6f,
            dodgeCatchChance = 0.5f,
            chainChance = 0.2f,
            maxChain = 1,
            evadeDistance = 2.6f,
            evadeDuration = 0.26f,
            evadeRecovery = 0.35f,
            evadeCooldown = 2.2f,
        };

        private float _circleRange;
        private float _circleLeft;
        private bool _flanking;

        // shortcut: 以 HP 上限分辨老鼠，免得改 Prefab；小怪種類變多時改成 Prefab 上的欄位。
        private bool Nimble => Self.Data != null && Self.Data.MaxHp <= nimbleMaxHp;

        /// <inheritdoc />
        protected override DuelTuning Tuning => Nimble ? ratTuning : gruntTuning;
        /// <inheritdoc />
        protected override DuelMove[] Moves => Nimble ? ratMoves : gruntMoves;
        /// <inheritdoc />
        protected override TelegraphController Telegraph => null; // 沒有紅光元件，由 DuelistCue 把身體閃紅
        /// <inheritdoc />
        protected override float BaseMoveSpeed => moveSpeed;
        /// <inheritdoc />
        protected override int BackMove => (int)MobDuelMove.Backswing;
        /// <inheritdoc />
        protected override int DelayedMove => (int)MobDuelMove.DelayedSwing;
        /// <inheritdoc />
        protected override int FeintFollowUp => (int)(!Nimble && Reader.Perceived == PlayerIntent.Turtling ? MobDuelMove.Shove : MobDuelMove.Twin);
        /// <inheritdoc />
        protected override float ChainChance => Scheduler != null && Scheduler.QueueCount > 0 ? 0f : Tuning.chainChance; // 有隊友在排隊就換人
        /// <inheritdoc />
        protected override bool ShrugsOffHits => InMove && !IsExposed; // 小怪平常砍得動，只有出手途中硬撐
        /// <inheritdoc />
        protected override float GroupMercy => 0.6f;

        /// <inheritdoc />
        protected override float MoveWeight(int move, float distance) => HardMeleeRules.Weight((MobDuelMove)move, Nimble, BuildContext(distance));

        private MobDuelContext BuildContext(float distance) => new MobDuelContext
        {
            Distance = distance,
            EvadeReady = EvadeReady,
            GuardHabit = Reader.GuardHabit,
            DodgeHabit = Reader.DodgeHabit,
            ParryHabit = Reader.ParryHabit,
        };

        /// <inheritdoc />
        protected override bool BeforeNeutral(float dt, float distance)
        {
            if (HasQueuedMove) return false;
            // 不讓玩家連砍到死：老鼠挨一下、小弟挨兩下就閃開；閃避還沒好就硬撐著反打。
            if (RecentHits >= (Nimble ? 1 : 2)
                && (TryEvade(Random.value < 0.35f, (int)MobDuelMove.Rush) || BeginOrQueue((int)MobDuelMove.Swing))) return true;

            int facing = Self.Facing;
            FaceTargetNow();
            return Self.Facing != facing && InRange(BackMove, distance) && Random.value < 0.6f && BeginOrQueue(BackAnswer);
        }

        /// <inheritdoc />
        protected override bool React(PlayerIntent intent, float distance, float roll)
        {
            switch (HardMeleeRules.React(intent, Nimble, BuildContext(distance), roll))
            {
                case MobReaction.Rush: return (intent == PlayerIntent.Healing || IsReady((int)MobDuelMove.Rush)) && BeginOrQueue((int)MobDuelMove.Rush);
                case MobReaction.Twin: return BeginOrQueue((int)MobDuelMove.Twin);
                case MobReaction.Shove: return IsReady((int)MobDuelMove.Shove) && BeginOrQueue((int)MobDuelMove.Shove);
                case MobReaction.EvadeBack: return TryEvade(false, Random.value < 0.6f ? (int)MobDuelMove.Rush : NoMove);
                case MobReaction.EvadeBehind: return TryEvade(true, BackMove);
                default: return false;
            }
        }

        // 繞背途中不搶攻擊權，除非正在挨打。
        /// <inheritdoc />
        protected override bool TakeTurn() => (!_flanking || RecentHits > 0) && RequestAttackToken();

        // 同側已有隊友就先繞到玩家另一側；輪到的上前逼近，沒輪到的在外圈換距離走動。
        /// <inheritdoc />
        protected override void Footwork(float dt, float dx, float distance)
        {
            bool flanking = HasAliveAllyOnSameSide(-dx, true) && !IsWalled(dx >= 0f ? 1 : -1, distance + 1.6f);
            if (flanking && !_flanking)
            {
                Scheduler?.CancelRequest(this);
                ReleaseAttackToken();
            }
            _flanking = flanking;
            if (TakeTurn())
            {
                Self.SetPassThrough(distance > 1.6f && HasAliveAllyOnSameSide(-dx, false)); // 不被站在前面的隊友擋住
                base.Footwork(dt, dx, distance);
                return;
            }

            if ((_circleLeft -= dt) <= 0f)
            {
                _circleRange = waitRange + Random.Range(-0.2f, 0.9f);
                _circleLeft = Random.Range(0.6f, 1.3f);
            }
            Self.SetPassThrough(flanking); // 本體會互相擋住，不穿身就只會一直推玩家
            float toSlot = dx + HardMeleeRules.ComputeDesiredWaitSide(-dx, flanking) * _circleRange;
            float speed = moveSpeed * Tuning.speedMultiplier * (flanking ? 1.5f : waitSpeedMultiplier);
            Self.Move(Mathf.Abs(toSlot) > 0.25f ? Mathf.Sign(toSlot) * speed : 0f);
        }

        // earlierOnly：只看編號較小（先生成）的隊友，繞背的永遠是後生成的那隻，避免兩隻互相讓位來回抖動。
        private bool HasAliveAllyOnSameSide(float selfOffset, bool earlierOnly)
        {
            Transform parent = transform.parent;
            if (parent == null || Target == null) return false;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform sibling = parent.GetChild(i);
                if (sibling == transform || !sibling.TryGetComponent(out EnemyCombatant other) || !other.IsAlive) continue;
                if (earlierOnly && other.HudId > Self.HudId) continue;
                if ((sibling.position.x >= Target.position.x) == (selfOffset >= 0f)) return true;
            }
            return false;
        }

        /// <inheritdoc />
        protected override void OnMoveBegan() => Self.SetPassThrough(false);

        /// <inheritdoc />
        protected override void OnDuelExited() => Self.SetPassThrough(false);

        /// <inheritdoc />
        protected override EnemyCueEvent? CueFor(int move) => move == (int)MobDuelMove.Shove ? EnemyCueEvent.HardDoubleDash : base.CueFor(move);

        /// <inheritdoc />
        protected override void OpenStrike(DuelStrike strike)
        {
            if (HasAliveAllyOnSameSide(-DeltaXToTarget, false)) Self.SetPassThrough(true); // 突進不被隊友卡住
            if (attackHitbox != null) attackHitbox.Activate(new AttackInfo(Self, CalculateMoveAttack(strike.damage), false, strike.unblockable), Self.Facing);
        }

        /// <inheritdoc />
        protected override void CloseStrikes()
        {
            if (attackHitbox != null) attackHitbox.Deactivate();
        }
    }
}
