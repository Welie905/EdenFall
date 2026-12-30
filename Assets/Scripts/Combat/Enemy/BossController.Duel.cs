using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 汽水怪 Boss 的困難模式。共用流程在 <see cref="DuelistBrain"/>，招式與權重在 <see cref="BossDuelRules"/>；
    /// 本檔是他獨有的部分：噴吐與地面震波、化成汽水滑開、避開閥門、轉階段與殘血過壓、技巧獎賞（延長或觸發淋濕）。
    /// </summary>
    public sealed partial class BossController
    {
        [Header("困難模式：招式表（順序同 BossDuelMove）")]
        [SerializeField, Tooltip("每一招的前搖、判定、倍率、距離與破綻。")]
        private DuelMove[] duelMoves = BossDuelRules.CreateMoves();

        [SerializeField, Tooltip("困難模式的節奏與架勢。")]
        private DuelTuning duelTuning = new DuelTuning
        {
            postureMax = 150f,
            postureRegenDelay = 2.5f,
            postureRegen = 10f,
            postureLight = 3f,
            postureHeavy = 12f,
            postureParry = 22f,
            postureBreakStun = 2.6f,
            thinkPause = new Vector2(0.15f, 0.6f),
            speedMultiplier = 1.5f,
            catchesJump = true,
            chainChance = 0.3f,
            evadeDistance = 3.2f,
            evadeDuration = 0.35f,
            evadeRecovery = 0.3f,
            evadeCooldown = 4f,
        };

        [SerializeField, Tooltip("把噴吐彈回去打中 Boss 累積的架勢。")]
        private float postureReflect = 14f;

        [SerializeField, Tooltip("架勢崩潰時至少淋濕幾秒（外殼破裂：不靠閥門也能打進傷害）。")]
        private float brokenWetSeconds = 4f;

        [SerializeField, Tooltip("第二階段、殘血過壓的停頓倍率。")]
        private Vector2 phaseTempo = new Vector2(0.8f, 0.65f);

        [SerializeField, Tooltip("第二階段、殘血過壓額外的接招機率。")]
        private Vector2 phaseChainBonus = new Vector2(0.15f, 0.3f);

        [SerializeField, Tooltip("殘血過壓短咆哮秒數。")]
        private float overpressureRoarDuration = 0.8f;

        private WaterValveMechanism[] _arenaValves = new WaterValveMechanism[0];
        private bool _overpressureTriggered;

        /// <summary>困難模式是否已進入 25% 殘血過壓狀態。</summary>
        public bool IsOverpressured => IsHardMode && _overpressureTriggered;

        /// <inheritdoc />
        protected override DuelTuning Tuning => duelTuning;
        /// <inheritdoc />
        protected override DuelMove[] Moves => duelMoves;
        /// <inheritdoc />
        protected override TelegraphController Telegraph => telegraph;
        /// <inheritdoc />
        protected override float BaseMoveSpeed => moveSpeed;
        /// <inheritdoc />
        protected override int BackMove => (int)BossDuelMove.BackSwipe;
        /// <inheritdoc />
        protected override int DelayedMove => (int)BossDuelMove.DelayedSlam;
        /// <inheritdoc />
        protected override int FeintFollowUp => (int)(Reader.Perceived == PlayerIntent.Turtling ? BossDuelMove.Charge : BossDuelMove.Slam);
        /// <inheritdoc />
        protected override float Tempo => IsOverpressured ? phaseTempo.y : _tracker.IsPhaseTwoMoveset ? phaseTempo.x : 1f;
        /// <inheritdoc />
        protected override float ChainChance =>
            duelTuning.chainChance + (IsOverpressured ? phaseChainBonus.y : _tracker.IsPhaseTwoMoveset ? phaseChainBonus.x : 0f);
        /// <inheritdoc />
        protected override float StartupScale => Self.StartupTimeScale * (IsOverpressured ? HardBossRules.OverpressureStartupScale : 1f);
        /// <inheritdoc />
        protected override float ContactDistance => 1.35f;
        /// <inheritdoc />
        protected override float BodyHalfWidth => 0.9f;

        /// <inheritdoc />
        protected override float MoveWeight(int move, float distance) => BossDuelRules.Weight((BossDuelMove)move, BuildContext(distance));

        private BossDuelContext BuildContext(float distance) => new BossDuelContext
        {
            Distance = distance,
            PhaseTwo = _tracker.IsPhaseTwoMoveset,
            Overpressured = IsOverpressured,
            Wet = Self.IsWet,
            NearReadyValve = !Self.IsWet && IsInsideReadyValveZone(),
            EvadeReady = EvadeReady,
            GuardHabit = Reader.GuardHabit,
            DodgeHabit = Reader.DodgeHabit,
            ParryHabit = Reader.ParryHabit,
        };

        private bool IsInsideReadyValveZone()
        {
            foreach (WaterValveMechanism valve in _arenaValves)
            {
                if (valve != null && valve.IsReady && valve.ContainsSplashPoint(transform.position)) return true;
            }
            return false;
        }

        /// <inheritdoc />
        protected override void OnDuelFrame(float dt)
        {
            if (_overpressureTriggered || _tracker.Phase != BossPhase.Two || !HardBossRules.IsOverpressureHp(IsHardMode, Self.Hp, Self.Data.MaxHp)) return;
            _overpressureTriggered = true;
            CancelCurrentMove();
            InterruptDuel();
            ReleaseAttackToken();
            if (roarCue != null) roarCue.Play();
            Cue.Enrage();
            BattleEvents.RaiseEnemyCue(EnemyCueEvent.HardBossOverpressure);
            EnterSpecial();
#if UNITY_EDITOR || DEBUG
            Debug.Log($"[Boss] 困難殘血過壓啟動（HP {Self.Hp} ≤ 25%）！（t={Time.time:F2}）");
#endif
        }

        /// <inheritdoc />
        protected override void TickSpecial(float dt)
        {
            if (StateTime < overpressureRoarDuration) return;
            if (roarCue != null) roarCue.Stop();
            Rest();
            Queue((int)BossDuelMove.DoubleQuake);
        }

        /// <inheritdoc />
        protected override bool BeforeNeutral(float dt, float distance)
        {
            if (HasQueuedMove) return false; // 亮相招與閃避後的追擊優先
            // 霸體不會被打斷，但淋濕時被連砍會滑開；乾燥時不痛不癢。
            if (RecentHits >= (Self.IsWet ? 3 : 5)
                && TryEvade(_tracker.IsPhaseTwoMoveset && Random.value < 0.5f, (int)(Random.value < 0.5f ? BossDuelMove.HopSlam : BossDuelMove.SpitBurst))) return true;

            int facing = Self.Facing;
            FaceTargetNow();
            return Self.Facing != facing && InRange(BackMove, distance) && Random.value < 0.7f && BeginOrQueue(BackAnswer);
        }

        /// <inheritdoc />
        protected override bool React(PlayerIntent intent, float distance, float roll)
        {
            switch (BossDuelRules.React(intent, BuildContext(distance), roll))
            {
                case BossReaction.HopSlam: return BeginOrQueue((int)BossDuelMove.HopSlam);
                case BossReaction.Charge: return IsReady((int)BossDuelMove.Charge) && BeginOrQueue((int)BossDuelMove.Charge);
                case BossReaction.Twin: return BeginOrQueue((int)BossDuelMove.Twin);
                case BossReaction.BackSwipe: return BeginOrQueue(BackAnswer);
                case BossReaction.EvadeBack: return TryEvade(false, (int)(Random.value < 0.5f ? BossDuelMove.HopSlam : BossDuelMove.SpitBurst));
                case BossReaction.EvadeBehind: return TryEvade(true, BackMove);
                default: return false;
            }
        }

        /// <inheritdoc />
        protected override EnemyCueEvent? CueFor(int move)
        {
            switch ((BossDuelMove)move)
            {
                case BossDuelMove.ChargeQuake:
                case BossDuelMove.DoubleCharge:
                case BossDuelMove.DoubleQuake:
                case BossDuelMove.Flurry:
                    return EnemyCueEvent.HardBossComboRed;
                default:
                    return base.CueFor(move);
            }
        }

        /// <inheritdoc />
        protected override void OpenStrike(DuelStrike strike)
        {
            switch (strike.kind)
            {
                case DuelStrikeKind.Projectile:
                    FireSpit(strike.angles, strike.damage);
                    break;
                case DuelStrikeKind.Ground:
                    ActivateHitbox(bubbleHitbox, strike.damage, true);
                    break;
                case DuelStrikeKind.Dash:
                    ActivateHitbox(chargeHitbox, strike.damage, strike.unblockable);
                    break;
                default:
                    ActivateHitbox(slamHitbox, strike.damage, strike.unblockable);
                    break;
            }
        }

        /// <inheritdoc />
        protected override void CloseStrikes()
        {
            if (slamHitbox != null) slamHitbox.Deactivate();
            if (chargeHitbox != null) chargeHitbox.Deactivate();
            if (bubbleHitbox != null) bubbleHitbox.Deactivate();
        }

        // ------------------------------------------------------------------ 架勢與技巧獎賞

        /// <inheritdoc />
        protected override float PostureFor(EnemyHitReport hit)
        {
            if (_tracker.Phase == BossPhase.Roar || InSpecial) return 0f; // 咆哮演出中不崩
            return hit.FromReflectedProjectile ? postureReflect : base.PostureFor(hit);
        }

        /// <inheritdoc />
        protected override void OnPostureBroken()
        {
            if (Self.WetRemaining < brokenWetSeconds) Self.ApplyWet(brokenWetSeconds);
        }

        private void HandleParried(ICombatant _) => RewardSkillfulCounter("完美格擋");

        private void HandleHitReceived(EnemyHitReport hit)
        {
            if (hit.FromReflectedProjectile) RewardSkillfulCounter("反彈噴吐命中");
        }

        private void RewardSkillfulCounter(string reason)
        {
            if (!IsHardMode || !Self.ExtendWet(HardBossRules.ParryOrReflectWetBonusSeconds)) return;
            BattleEvents.RaiseEnemyCue(EnemyCueEvent.HardWetExtended);
#if UNITY_EDITOR || DEBUG
            Debug.Log($"[Boss] 困難技巧獎賞（{reason}）：淋濕延長 +{HardBossRules.ParryOrReflectWetBonusSeconds:F1}s！");
#endif
        }
    }
}
