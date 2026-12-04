using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 敵人 AI 最小版（Phase 2）：追近玩家 → 單一近戰攻擊（前搖／判定／後搖以秒數控制）→ 冷卻。
    /// 被命中、暈眩或彈反時中斷出招。Phase 3 擴充攻擊權 Token、紅光與精英舉盾。
    /// </summary>
    [RequireComponent(typeof(EnemyCombatant))]
    [DisallowMultipleComponent]
    public sealed class BaseEnemyAI : MonoBehaviour
    {
        private enum Phase { Idle, Chase, Startup, Active, Recovery }

        [SerializeField, Tooltip("近戰判定框。")]
        private Hitbox2D attackHitbox;

        [SerializeField, Tooltip("追擊移動速度（公尺／秒）。")]
        private float moveSpeed = 2.5f;

        [SerializeField, Tooltip("進入出招的距離（公尺，水平）。")]
        private float attackRange = 1.4f;

        [SerializeField, Tooltip("攻擊前搖秒數（給玩家反應與格擋的時間）。")]
        private float attackStartup = 0.45f;

        [SerializeField, Tooltip("攻擊判定秒數。")]
        private float attackActive = 0.15f;

        [SerializeField, Tooltip("攻擊後搖秒數。")]
        private float attackRecovery = 0.6f;

        [SerializeField, Tooltip("兩次攻擊之間的最短間隔秒數。")]
        private float attackCooldown = 1.0f;

        [SerializeField, Tooltip("開戰後多久才開始行動（秒）。")]
        private float initialDelay = 0.5f;

        private EnemyCombatant _self;
        private Transform _target;
        private Phase _phase = Phase.Idle;
        private float _phaseTime;
        private float _cooldownLeft;
        private float _delayLeft;

        private void Awake()
        {
            _self = GetComponent<EnemyCombatant>();
            _self.Interrupted += HandleInterrupted;
            _self.Died += _ => HandleInterrupted();
            _delayLeft = initialDelay;
        }

        private void OnDestroy()
        {
            if (_self != null) _self.Interrupted -= HandleInterrupted;
        }

        /// <summary>設定追擊目標（玩家 Root）。</summary>
        public void SetTarget(Transform target)
        {
            _target = target;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_cooldownLeft > 0f) _cooldownLeft -= dt;
            if (_delayLeft > 0f)
            {
                _delayLeft -= dt;
                return;
            }
            if (!_self.CanAct || _target == null) return;

            _phaseTime += dt;
            float dx = _target.position.x - transform.position.x;

            switch (_phase)
            {
                case Phase.Idle:
                case Phase.Chase:
                    if (Mathf.Abs(dx) > 0.05f) _self.SetFacing(dx > 0f ? 1 : -1);
                    if (Mathf.Abs(dx) > attackRange)
                    {
                        _phase = Phase.Chase;
                        _self.Move(Mathf.Sign(dx) * moveSpeed);
                    }
                    else
                    {
                        _self.Move(0f);
                        if (_cooldownLeft <= 0f) EnterPhase(Phase.Startup);
                    }
                    break;

                case Phase.Startup:
                    _self.Move(0f);
                    if (_phaseTime >= attackStartup)
                    {
                        EnterPhase(Phase.Active);
                        if (attackHitbox != null && _self.Data != null)
                        {
                            attackHitbox.Activate(new AttackInfo(_self, _self.Data.Attack, false, false), _self.Facing);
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
                        EnterPhase(Phase.Idle);
                    }
                    break;
            }
        }

        private void EnterPhase(Phase phase)
        {
            _phase = phase;
            _phaseTime = 0f;
        }

        private void HandleInterrupted()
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
