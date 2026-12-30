using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 遠程小怪 AI（一般模式 3 狀態；困難模式 6 狀態）：
    /// - 一般模式：保持偏好距離帶，輪到攻擊權時單發水平投射物，玩家貼近時邊退邊射。
    /// - 困難模式：新增兩連發節奏彈（<c>BurstGap / BurstFire</c>，間隔 0.28s 供高手連彈反）、
    ///   貼臉緊急後跳（<c>BackstepHop</c>；取得攻擊權或掩護槽時才附帶牽制彈）、防空微仰角彈道，以及群戰雙軌掩護槽（<see cref="EnemyBrainBase.RequestAssistToken"/>）。
    /// 純邏輯在 <see cref="HardRangedRules"/>。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RangedEnemyAI : EnemyBrainBase
    {
        private enum Phase { Idle, Startup, BurstGap, BurstFire, Recovery, BackstepHop }

        [Header("一般模式基礎參數")]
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

        [Header("困難模式進階行為（一般模式不啟用）")]
        [SerializeField, Tooltip("困難模式玩家貼臉觸發緊急後跳的距離（公尺，水平）。")]
        private float hardBackstepTriggerRange = 2.1f;

        [SerializeField, Tooltip("困難模式緊急後跳持續秒數。")]
        private float hardBackstepDuration = 0.25f;

        [SerializeField, Tooltip("困難模式緊急後跳速度倍率（相對 moveSpeed）。")]
        private float hardBackstepSpeedMultiplier = 2.6f;

        [SerializeField, Tooltip("困難模式緊急後跳冷卻秒數（避免無限放風箏）。")]
        private float hardBackstepCooldown = 4.5f;

        [SerializeField, Tooltip("困難模式防空彈道觸發高度差（玩家 Y − 自己 Y 達此值則仰角射擊）。")]
        private float hardAntiAirThresholdY = 0.85f;

        [SerializeField, Tooltip("困難模式防空微仰角（度）。")]
        private float hardAntiAirAngleDeg = 14f;

        private Phase _phase = Phase.Idle;
        private float _phaseTime;
        private float _cooldownLeft;
        private float _backstepCooldownLeft;
        private int _shotTurnCount;
        private int _totalShotsFired;
        private int _shotsRemainingInTurn;
        private bool _usingAssistToken;
        private bool _hopWithShot;
        private int _backstepDirection = -1;

        /// <inheritdoc />
        protected override void Think(float dt)
        {
            if (_cooldownLeft > 0f) _cooldownLeft -= dt;
            if (_backstepCooldownLeft > 0f) _backstepCooldownLeft -= dt;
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
                        Fire(allowAngled: true);
                        _shotsRemainingInTurn--;
                        if (_shotsRemainingInTurn > 0)
                        {
                            EnterPhase(Phase.BurstGap);
                        }
                        else
                        {
                            EnterPhase(Phase.Recovery);
                        }
                    }
                    break;

                case Phase.BurstGap:
                    FaceTarget();
                    BackOffWhileFiring();
                    if (_phaseTime >= HardRangedRules.BurstGapSeconds * Self.StartupTimeScale)
                    {
                        EnterPhase(Phase.BurstFire);
                    }
                    break;

                case Phase.BurstFire:
                    FaceTarget();
                    Fire(allowAngled: false);
                    _shotsRemainingInTurn = 0;
                    EnterPhase(Phase.Recovery);
                    break;

                case Phase.Recovery:
                    FaceTarget();
                    BackOffWhileFiring();
                    if (_phaseTime >= fireRecovery)
                    {
                        if (!_usingAssistToken) _shotTurnCount++;
                        _cooldownLeft = IsHardMode ? fireCooldown * 0.85f : fireCooldown;
                        ReleaseTokensForCurrentTurn();
                        EnterPhase(Phase.Idle);
                    }
                    break;

                case Phase.BackstepHop:
                    Self.Move(_backstepDirection * moveSpeed * hardBackstepSpeedMultiplier);
                    if (_phaseTime >= hardBackstepDuration)
                    {
                        Self.Move(0f);
                        FaceTarget();
                        if (_hopWithShot)
                        {
                            Fire(allowAngled: false);
                            EnterPhase(Phase.Recovery);
                        }
                        else
                        {
                            EnterPhase(Phase.Idle);
                        }
                    }
                    break;
            }
        }

        private void TickIdle()
        {
            FaceTarget();
            float dx = DeltaXToTarget;
            float distance = Mathf.Abs(dx);

            // 困難模式：玩家貼臉時快速後跳拉開距離；牽制彈與一般射擊同樣要排隊，沒輪到就只後跳。
            if (HardRangedRules.ShouldBackstepHop(IsHardMode, distance, hardBackstepTriggerRange, _backstepCooldownLeft <= 0f))
            {
                _backstepDirection = dx >= 0f ? -1 : 1;
                _backstepCooldownLeft = hardBackstepCooldown;
                _hopWithShot = _cooldownLeft <= 0f && TryTakeShotTurn();
                if (_hopWithShot) BattleEvents.RaiseEnemyCue(EnemyCueEvent.HardRangedBurst);
                EnterPhase(Phase.BackstepHop);
                return;
            }

            if (_cooldownLeft <= 0f && distance <= preferredMaxRange && TryTakeShotTurn())
            {
                // 掩護槽固定單發，確保群戰公平可彈反
                _shotsRemainingInTurn = _usingAssistToken ? 1 : HardRangedRules.ShotCountForTurn(IsHardMode, _shotTurnCount);
                if (_usingAssistToken || _shotsRemainingInTurn > 1) BattleEvents.RaiseEnemyCue(EnemyCueEvent.HardRangedBurst);
                EnterPhase(Phase.Startup);
                BackOffWhileFiring();
                return;
            }

            if (distance < preferredMinRange) Self.Move(-Mathf.Sign(dx) * moveSpeed);
            else if (distance > preferredMaxRange) Self.Move(Mathf.Sign(dx) * moveSpeed);
            else Self.Move(0f);
        }

        // 優先申請主攻擊權；困難模式若別人持主權，可申請錯開至少 0.45s 的遠程掩護槽。
        private bool TryTakeShotTurn()
        {
            if (RequestAttackToken())
            {
                _usingAssistToken = false;
                NotifyAttackStarted();
                return true;
            }
            _usingAssistToken = IsHardMode && RequestAssistToken();
            return _usingAssistToken;
        }

        // 出招中仍維持面向玩家；玩家貼近時以較慢速度後退（後退射擊），否則站定。
        private void BackOffWhileFiring()
        {
            float dx = DeltaXToTarget;
            if (Mathf.Abs(dx) < preferredMinRange) Self.Move(-Mathf.Sign(dx) * moveSpeed * Mathf.Max(0f, retreatWhileFiringMultiplier));
            else Self.Move(0f);
        }

        private void Fire(bool allowAngled)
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
            float deltaY = Target != null ? Target.position.y - transform.position.y : 0f;
            float angleDeg = allowAngled
                ? HardRangedRules.ComputeShotAngleDeg(IsHardMode, deltaY, _totalShotsFired, hardAntiAirThresholdY, hardAntiAirAngleDeg)
                : 0f;
            float rad = angleDeg * Mathf.Deg2Rad;
            Vector2 heading = new Vector2(Mathf.Cos(rad) * facing, Mathf.Sin(rad));
            EnemyProjectile2D projectile = Instantiate(projectilePrefab, origin, Quaternion.identity, transform.parent);
            projectile.Launch(CalculateMoveAttack(damageMultiplier), heading);
            _totalShotsFired++;
        }

        private void ReleaseTokensForCurrentTurn()
        {
            if (_usingAssistToken) ReleaseAssistToken();
            else ReleaseAttackToken();
            _usingAssistToken = false;
        }

        private void EnterPhase(Phase phase)
        {
            _phase = phase;
            _phaseTime = 0f;
        }

        /// <inheritdoc />
        protected override void OnInterrupted()
        {
            if (_phase == Phase.Startup || _phase == Phase.BurstGap || _phase == Phase.BurstFire || (_phase == Phase.BackstepHop && _hopWithShot))
            {
                _cooldownLeft = Mathf.Max(_cooldownLeft, fireCooldown * 0.5f);
            }
            _shotsRemainingInTurn = 0;
            _usingAssistToken = false;
            _hopWithShot = false;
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
