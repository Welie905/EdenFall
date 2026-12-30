using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 精英敵人的困難模式：持盾劍士。共用流程在 <see cref="DuelistBrain"/>，招式與權重在 <see cref="EliteDuelRules"/>；
    /// 本檔是他獨有的部分：舉盾格擋、擋幾刀後彈開反擊、盾反架勢、轉身延遲、激怒。
    /// </summary>
    public sealed partial class EliteEnemyAI
    {
        private enum Special { Counter, CounterRecovery, Enrage }

        [Header("困難模式：招式表（順序同 EliteDuelMove）")]
        [SerializeField, Tooltip("每一招的前搖、判定、倍率、距離與破綻。")]
        private DuelMove[] duelMoves = EliteDuelRules.CreateMoves();

        [SerializeField, Tooltip("困難模式的節奏與架勢。")]
        private DuelTuning duelTuning = new DuelTuning();

        [SerializeField, Tooltip("轉身延遲倍率（相對 turnDelay）。")]
        private float duelTurnScale = 0.3f;

        [Header("困難模式：舉盾格擋")]
        [SerializeField, Range(0f, 1f), Tooltip("舉盾時正面普攻的傷害倍率。")]
        private float guardDamageScale = 0.15f;

        [SerializeField, Range(0f, 1f), Tooltip("出手途中（收招破綻以外）正面普攻的傷害倍率：硬換血不划算。破甲後失效。")]
        private float swingDamageScale = 0.4f;

        [SerializeField, Tooltip("被盾擋下（或硬換血）的普攻架勢倍率：亂砍崩不了他，要靠完美格擋與抓破綻。")]
        private float postureGuardedMultiplier = 0.4f;

        [SerializeField, Tooltip("擋下幾刀後彈開反擊（最少, 最多）。")]
        private Vector2Int guardHitsToRiposte = new Vector2Int(2, 3);

        [Header("困難模式：盾反")]
        [SerializeField, Tooltip("盾反架勢維持秒數。")]
        private float counterDuration = 0.9f;

        [SerializeField, Tooltip("盾反沒人上鉤時的破綻秒數。")]
        private float counterRecovery = 0.45f;

        [SerializeField, Tooltip("盾反冷卻秒數。")]
        private float counterCooldown = 3.5f;

        [Header("困難模式：激怒")]
        [SerializeField, Range(0f, 1f), Tooltip("HP 低於此比例（或被破甲）時激怒。")]
        private float enrageHpFraction = 0.5f;

        [SerializeField, Tooltip("激怒演出秒數（不攻擊）。")]
        private float enrageDuration = 0.6f;

        [SerializeField, Tooltip("激怒後思考間隔與閃避冷卻的倍率。")]
        private float enragedTempo = 0.7f;

        private Special _special;
        private float _counterCooldownLeft;
        private int _guardedHits;
        private int _guardLimit = 2;
        private bool _counterTriggered;
        private bool _enraged;

        /// <inheritdoc />
        protected override DuelTuning Tuning => duelTuning;
        /// <inheritdoc />
        protected override DuelMove[] Moves => duelMoves;
        /// <inheritdoc />
        protected override TelegraphController Telegraph => telegraph;
        /// <inheritdoc />
        protected override float BaseMoveSpeed => moveSpeed;
        /// <inheritdoc />
        protected override int BackMove => (int)EliteDuelMove.Backhand;
        /// <inheritdoc />
        protected override int DelayedMove => (int)EliteDuelMove.DelayedSlash;
        /// <inheritdoc />
        protected override int FeintFollowUp => (int)(Reader.Perceived == PlayerIntent.Turtling ? EliteDuelMove.GuardCrush : EliteDuelMove.Bash);
        /// <inheritdoc />
        protected override float Tempo => _enraged ? enragedTempo : 1f;
        /// <inheritdoc />
        protected override float ChainChance => duelTuning.chainChance + (_enraged ? 0.2f : 0f);
        /// <inheritdoc />
        protected override float PressChance => _enraged ? 0.75f : 0.55f;
        /// <inheritdoc />
        protected override bool SpecialExposed => _special == Special.CounterRecovery;

        /// <inheritdoc />
        protected override float MoveWeight(int move, float distance) => EliteDuelRules.Weight((EliteDuelMove)move, BuildContext(distance));

        private EliteDuelContext BuildContext(float distance) => new EliteDuelContext
        {
            Distance = distance,
            Enraged = _enraged,
            HasShield = !Self.ArmorBroken,
            EvadeReady = EvadeReady,
            CounterReady = _counterCooldownLeft <= 0f,
            GuardHabit = Reader.GuardHabit,
            DodgeHabit = Reader.DodgeHabit,
            ParryHabit = Reader.ParryHabit,
        };

        /// <inheritdoc />
        protected override void OnDuelFrame(float dt)
        {
            if (_counterCooldownLeft > 0f) _counterCooldownLeft -= dt;
            bool guarding = (InSpecial && _special == Special.Counter) || (InNeutral && Self.ShieldRaised);
            Self.FrontGuardScale = Self.ArmorBroken || Self.IsStunned || IsExposed ? 1f
                : guarding ? guardDamageScale
                : InMove ? swingDamageScale : 1f;
        }

        /// <inheritdoc />
        protected override void OnDuelExited() => Self.FrontGuardScale = 1f;

        /// <inheritdoc />
        protected override bool BeforeNeutral(float dt, float distance)
        {
            if (!_enraged && (Self.ArmorBroken || Self.Hp <= Self.Data.MaxHp * enrageHpFraction))
            {
                _enraged = true;
                Cue.Enrage();
                BattleEvents.RaiseEnemyCue(EnemyCueEvent.HardBossOverpressure);
                Begin(Special.Enrage);
                return true;
            }

            // 真的吃到兩刀就閃開，不讓玩家用同一招一直磨。
            if (RecentHits >= 2 && TryEvade(_enraged, (int)(_enraged ? EliteDuelMove.Backhand : EliteDuelMove.Lunge))) return true;

            if (_turn.Tick(dt, DeltaXToTarget, duelTurnScale))
            {
                Self.SetFacing(_turn.Facing);
                if (InRange(BackMove, distance) && Random.value < 0.8f && BeginOrQueue(BackAnswer)) return true;
            }
            if (!_turn.IsTurning) return false;
            Self.Move(0f); // 繞背窗口
            return true;
        }

        /// <inheritdoc />
        protected override bool React(PlayerIntent intent, float distance, float roll)
        {
            switch (EliteDuelRules.React(intent, BuildContext(distance), roll))
            {
                case EliteReaction.Lunge: return BeginOrQueue((int)EliteDuelMove.Lunge);
                case EliteReaction.GuardCrush: return IsReady((int)EliteDuelMove.GuardCrush) && BeginOrQueue((int)EliteDuelMove.GuardCrush);
                case EliteReaction.Bash: return BeginOrQueue((int)EliteDuelMove.Bash);
                case EliteReaction.Twin: return BeginOrQueue((int)EliteDuelMove.Twin);
                case EliteReaction.EvadeBack: return TryEvade(false, Random.value < 0.6f ? (int)EliteDuelMove.Lunge : NoMove);
                case EliteReaction.EvadeBehind: return TryEvade(true, BackMove);
                case EliteReaction.Counter:
                    if (!RequestAttackToken()) return false;
                    NotifyAttackStarted();
                    _counterTriggered = false;
                    _counterCooldownLeft = counterCooldown;
                    Cue.Stance(true);
                    BattleEvents.RaiseEnemyCue(EnemyCueEvent.HardShieldBash);
                    Begin(Special.Counter);
                    return true;
                default: return false;
            }
        }

        private void Begin(Special special)
        {
            _special = special;
            EnterSpecial();
        }

        /// <inheritdoc />
        protected override void TickSpecial(float dt)
        {
            switch (_special)
            {
                case Special.Counter:
                    FaceTargetNow();
                    if (_counterTriggered)
                    {
                        Cue.Stance(false);
                        Rest();
                        BeginOrQueue((int)EliteDuelMove.Riposte);
                    }
                    else if (StateTime >= counterDuration)
                    {
                        Cue.Stance(false);
                        Cue.Recover();
                        Begin(Special.CounterRecovery);
                    }
                    break;
                case Special.CounterRecovery:
                    if (StateTime < counterRecovery) break;
                    ReleaseAttackToken();
                    Rest();
                    break;
                case Special.Enrage:
                    if (StateTime < enrageDuration) break;
                    Rest();
                    Queue((int)(InRange((int)EliteDuelMove.Flurry, Mathf.Abs(DeltaXToTarget)) ? EliteDuelMove.Flurry : EliteDuelMove.PassingSlash));
                    break;
            }
        }

        /// <inheritdoc />
        protected override void OnDuelHit(EnemyHitReport hit)
        {
            if (InSpecial && _special == Special.Counter && !hit.FromBehind) _counterTriggered = true;
            if (!hit.Guarded || !InNeutral || ++_guardedHits < _guardLimit) return;
            _guardedHits = 0;
            _guardLimit = Random.Range(guardHitsToRiposte.x, guardHitsToRiposte.y + 1);
            Queue((int)EliteDuelMove.Riposte);
        }

        /// <inheritdoc />
        protected override float PostureFor(EnemyHitReport hit) =>
            hit.Guarded ? duelTuning.postureLight * postureGuardedMultiplier : base.PostureFor(hit);

        /// <inheritdoc />
        protected override void OnMoveBegan()
        {
            _shield.BeginAttack();
            ApplyShield();
        }

        /// <inheritdoc />
        protected override void OnMoveEnded() => _shield.EndAttack();

        /// <inheritdoc />
        protected override void OnFaced() => _turn.SnapTo(Self.Facing);

        /// <inheritdoc />
        protected override EnemyCueEvent? CueFor(int move)
        {
            if (move == (int)EliteDuelMove.DoubleDash) return EnemyCueEvent.HardDoubleDash;
            return move == (int)EliteDuelMove.Bash ? EnemyCueEvent.HardShieldBash : base.CueFor(move);
        }

        /// <inheritdoc />
        protected override void OpenStrike(DuelStrike strike) =>
            ActivateHitbox(strike.kind == DuelStrikeKind.Dash ? dashHitbox : slashHitbox, strike.damage, strike.unblockable);

        /// <inheritdoc />
        protected override void CloseStrikes()
        {
            if (slashHitbox != null) slashHitbox.Deactivate();
            if (dashHitbox != null) dashHitbox.Deactivate();
        }
    }
}
