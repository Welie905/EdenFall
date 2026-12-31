using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 近戰小怪 AI（小弟與老鼠共用）。
    /// 一般模式（本檔）：申請攻擊權 → 貼近出招（<c>Startup / Active / Recovery</c>）→ 歸還；未輪到時在等待距離徘徊。
    /// 困難模式：改由戰鬥大腦接管，見 <c>BaseEnemyAI.Duel.cs</c>。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class BaseEnemyAI : DuelistBrain
    {
        private enum Phase { Idle, Startup, Active, Recovery }

        [Header("基礎參數")]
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
        protected override void Awake()
        {
            base.Awake();
            AwakeDuel();
        }

        /// <inheritdoc />
        protected override void OnDestroy()
        {
            DestroyDuel();
            base.OnDestroy();
        }

        /// <inheritdoc />
        protected override void Think(float dt)
        {
            if (_cooldownLeft > 0f) _cooldownLeft -= dt;
            if (Dueling || (IsHardMode && _phase == Phase.Idle))
            {
                ThinkDuel(dt);
                return;
            }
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
                        ActivateAttack();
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

            // 沒輪到：在原側保持距離。
            float side = dx > 0f ? -1f : 1f;
            float deltaToSlot = dx + side * waitRange;
            Self.Move(Mathf.Abs(deltaToSlot) > 0.35f ? Mathf.Sign(deltaToSlot) * moveSpeed * waitSpeedMultiplier : 0f);
        }

        private void ActivateAttack()
        {
            if (attackHitbox == null || Self.Data == null) return;
            int attack = CalculateMoveAttack(damageMultiplier);
            attackHitbox.Activate(new AttackInfo(Self, attack, false, false), Self.Facing);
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
            if (Dueling)
            {
                InterruptDuel();
                return;
            }
            if (_phase == Phase.Startup || _phase == Phase.Active)
            {
                _cooldownLeft = Mathf.Max(_cooldownLeft, attackCooldown * 0.5f);
            }
            EnterPhase(Phase.Idle);
        }
    }
}
