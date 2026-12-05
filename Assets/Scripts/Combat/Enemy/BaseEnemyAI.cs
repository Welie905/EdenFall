using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 近戰敵人 AI（Phase 3 完整版）：向 <see cref="EnemyTurnScheduler"/> 申請攻擊權，
    /// 持有攻擊權才貼近出招（前搖／判定／後搖以秒數控制），出招完歸還；
    /// 沒輪到時在等待距離外徘徊、面向玩家，不擠在一起也不罰站。被命中、暈眩或彈反時中斷並歸還攻擊權。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BaseEnemyAI : EnemyBrainBase
    {
        private enum Phase { Idle, Startup, Active, Recovery }

        [SerializeField, Tooltip("近戰判定框。")]
        private Hitbox2D attackHitbox;

        [SerializeField, Tooltip("追擊移動速度（公尺／秒）。")]
        private float moveSpeed = 2.5f;

        [SerializeField, Tooltip("進入出招的距離（公尺，水平）。")]
        private float attackRange = 1.4f;

        [SerializeField, Tooltip("沒輪到攻擊權時與玩家保持的水平距離（公尺）。")]
        private float waitRange = 2.6f;

        [SerializeField, Tooltip("等待時的移動速度倍率（相對 moveSpeed）。")]
        private float waitSpeedMultiplier = 0.6f;

        [SerializeField, Tooltip("招式 Atk 倍率（docs/02 §4.3；小怪普攻 1.0）。")]
        private float damageMultiplier = 1f;

        [SerializeField, Tooltip("攻擊前搖秒數（給玩家反應與格擋的時間）。")]
        private float attackStartup = 0.45f;

        [SerializeField, Tooltip("攻擊判定秒數。")]
        private float attackActive = 0.15f;

        [SerializeField, Tooltip("攻擊後搖秒數。")]
        private float attackRecovery = 0.6f;

        [SerializeField, Tooltip("兩次攻擊之間的最短間隔秒數。")]
        private float attackCooldown = 1.0f;

        private Phase _phase = Phase.Idle;
        private float _phaseTime;
        private float _cooldownLeft;

        /// <inheritdoc />
        protected override void Think(float dt)
        {
            if (_cooldownLeft > 0f) _cooldownLeft -= dt;
            if (!Self.CanAct || Target == null) return;

            _phaseTime += dt;
            switch (_phase)
            {
                case Phase.Idle:
                    TickIdle();
                    break;

                case Phase.Startup:
                    Self.Move(0f);
                    if (_phaseTime >= attackStartup * Self.StartupTimeScale) // 淋濕時前搖變慢
                    {
                        EnterPhase(Phase.Active);
                        if (attackHitbox != null && Self.Data != null)
                        {
                            int attack = CombatDamageCalculator.MoveAttack(Self.Data.Attack, damageMultiplier);
                            attackHitbox.Activate(new AttackInfo(Self, attack, false, false), Self.Facing);
                        }
                    }
                    break;

                case Phase.Active:
                    if (_phaseTime >= attackActive)
                    {
                        if (attackHitbox != null) attackHitbox.Deactivate();
                        EnterPhase(Phase.Recovery);
                    }
                    break;

                case Phase.Recovery:
                    if (_phaseTime >= attackRecovery)
                    {
                        _cooldownLeft = attackCooldown;
                        ReleaseAttackToken();
                        EnterPhase(Phase.Idle);
                    }
                    break;
            }
        }

        private void TickIdle()
        {
            FaceTarget();
            float dx = DeltaXToTarget;
            float distance = Mathf.Abs(dx);
            bool ready = _cooldownLeft <= 0f;
            bool myTurn = ready && RequestAttackToken();

            if (myTurn)
            {
                if (distance > attackRange)
                {
                    Self.Move(Mathf.Sign(dx) * moveSpeed);
                }
                else
                {
                    Self.Move(0f);
                    NotifyAttackStarted();
                    EnterPhase(Phase.Startup);
                }
                return;
            }

            // 沒輪到：維持在等待距離附近（太遠靠近、太近後退），不貼身擠成一團。
            float waitSpeed = moveSpeed * waitSpeedMultiplier;
            if (distance > waitRange + 0.3f) Self.Move(Mathf.Sign(dx) * waitSpeed);
            else if (distance < waitRange - 0.5f) Self.Move(-Mathf.Sign(dx) * waitSpeed);
            else Self.Move(0f);
        }

        private void EnterPhase(Phase phase)
        {
            _phase = phase;
            _phaseTime = 0f;
        }

        /// <inheritdoc />
        protected override void OnInterrupted()
        {
            if (attackHitbox != null) attackHitbox.Deactivate();
            if (_phase == Phase.Startup || _phase == Phase.Active)
            {
                _cooldownLeft = Mathf.Max(_cooldownLeft, attackCooldown * 0.5f);
            }
            EnterPhase(Phase.Idle);
        }
    }
}
