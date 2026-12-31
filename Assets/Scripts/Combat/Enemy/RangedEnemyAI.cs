using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 遠程小怪 AI。
    /// 一般模式（本檔）：保持偏好距離帶，輪到攻擊權時單發水平投射物，玩家貼近時邊退邊射。
    /// 困難模式：改由戰鬥大腦接管，見 <c>RangedEnemyAI.Duel.cs</c>。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class RangedEnemyAI : DuelistBrain
    {
        private enum Phase { Idle, Startup, Recovery }

        [Header("基礎參數")]
        [SerializeField, Tooltip("投射物 Prefab。")]
        private EnemyProjectile2D projectilePrefab;

        [SerializeField, Tooltip("發射點相對 Root 的偏移（朝右時；朝左自動鏡像）。")]
        private Vector2 muzzleOffset = new Vector2(0.6f, 0.2f);

        [SerializeField, Tooltip("招式 Atk 倍率（遠程小怪 1.0）。")]
        private float damageMultiplier = 1f;

        [SerializeField, Tooltip("移動速度（公尺／秒）。")]
        private float moveSpeed = 2.0f;

        [SerializeField, Tooltip("偏好距離下限：比這更近就後退（公尺，水平）。")]
        private float preferredMinRange = 3.5f;

        [SerializeField, Tooltip("偏好距離上限：比這更遠就靠近；超過此距離不發射（公尺，水平）。")]
        private float preferredMaxRange = 6.5f;

        [SerializeField, Tooltip("前搖與後搖期間玩家貼近（小於偏好距離下限）時，邊瞄準邊後退的速度倍率（相對 moveSpeed；0 = 原地不動）。")]
        private float retreatWhileFiringMultiplier = 0.6f;

        [SerializeField, Tooltip("發射前搖秒數。")]
        private float fireStartup = 0.6f;

        [SerializeField, Tooltip("發射後搖秒數。")]
        private float fireRecovery = 0.6f;

        [SerializeField, Tooltip("兩次發射之間的最短間隔秒數。")]
        private float fireCooldown = 1.5f;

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
                    FaceTarget();
                    BackOffWhileFiring();
                    if (_phaseTime >= fireStartup * Self.StartupTimeScale) // 淋濕時前搖變慢
                    {
                        Fire(damageMultiplier, 0f);
                        EnterPhase(Phase.Recovery);
                    }
                    break;

                case Phase.Recovery:
                    FaceTarget();
                    BackOffWhileFiring();
                    if (_phaseTime >= fireRecovery)
                    {
                        _cooldownLeft = fireCooldown;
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

            if (_cooldownLeft <= 0f && distance <= preferredMaxRange && RequestAttackToken())
            {
                NotifyAttackStarted();
                EnterPhase(Phase.Startup);
                BackOffWhileFiring();
                return;
            }

            if (distance < preferredMinRange) Self.Move(-Mathf.Sign(dx) * moveSpeed);
            else if (distance > preferredMaxRange) Self.Move(Mathf.Sign(dx) * moveSpeed);
            else Self.Move(0f);
        }

        // 出招中仍維持面向玩家；玩家貼近時以較慢速度後退（後退射擊），否則站定。
        private void BackOffWhileFiring()
        {
            float dx = DeltaXToTarget;
            if (Mathf.Abs(dx) < preferredMinRange) Self.Move(-Mathf.Sign(dx) * moveSpeed * Mathf.Max(0f, retreatWhileFiringMultiplier));
            else Self.Move(0f);
        }

        private void Fire(float multiplier, float angleDeg)
        {
            if (projectilePrefab == null || Self.Data == null)
            {
#if UNITY_EDITOR || DEBUG
                Debug.LogWarning("[RangedEnemyAI] 未指定投射物 Prefab 或 EnemyData，略過發射。", this);
#endif
                return;
            }
            int facing = Self.Facing;
            Vector3 origin = transform.position + new Vector3(muzzleOffset.x * facing, muzzleOffset.y, 0f);
            float rad = angleDeg * Mathf.Deg2Rad;
            Vector2 heading = new Vector2(Mathf.Cos(rad) * facing, Mathf.Sin(rad));
            EnemyProjectile2D projectile = Instantiate(projectilePrefab, origin, Quaternion.identity, transform.parent);
            projectile.Launch(CalculateMoveAttack(multiplier), heading);
        }

        private void EnterPhase(Phase phase)
        {
            _phase = phase;
            _phaseTime = 0f;
        }

        /// <inheritdoc />
        protected override void OnInterrupted()
        {
            if (Dueling)
            {
                InterruptDuel();
                return;
            }
            if (_phase == Phase.Startup) _cooldownLeft = Mathf.Max(_cooldownLeft, fireCooldown * 0.5f);
            EnterPhase(Phase.Idle);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.5f);
            Vector3 p = transform.position;
            Gizmos.DrawLine(p + Vector3.left * preferredMaxRange, p + Vector3.right * preferredMaxRange);
            Gizmos.color = new Color(1f, 0.4f, 0.2f, 0.7f);
            Gizmos.DrawLine(p + Vector3.left * preferredMinRange + Vector3.up * 0.1f, p + Vector3.right * preferredMinRange + Vector3.up * 0.1f);
        }
    }
}
