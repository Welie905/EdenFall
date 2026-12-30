using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 近戰敵人 AI（一般模式 4 狀態；困難模式 7 狀態）：
    /// - 一般模式：申請攻擊權 → 貼近出招（<c>Startup / Active / Recovery</c>）→ 歸還；未輪到時在等待距離徘徊。
    /// - 困難模式：新增二段變招連擊（<c>ComboStartup / ComboActive</c>）、偵測玩家蓄力時的墊步反制（<c>FeintStep</c>），
    ///   以及未持攻擊權時繞往玩家另一側的主動包夾走位（<c>FlankReposition</c>）。
    /// 純邏輯在 <see cref="HardMeleeRules"/>；所有參數皆為 SerializeField，不複製第二套腳本。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BaseEnemyAI : EnemyBrainBase
    {
        private enum Phase { Idle, Startup, Active, ComboStartup, ComboActive, Recovery, FeintStep }

        [Header("一般模式基礎參數")]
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

        [Header("困難模式進階行為（一般模式不啟用）")]
        [SerializeField, Tooltip("困難模式二段變招觸發距離（公尺，水平）。")]
        private float hardComboTriggerRange = 2.0f;

        [SerializeField, Tooltip("困難模式二段變招前搖秒數（比第一段更快，考驗連續彈反或看清再反擊）。")]
        private float hardComboStartup = 0.32f;

        [SerializeField, Tooltip("困難模式二段變招 Atk 倍率。")]
        private float hardComboDamageMultiplier = 1.1f;

        [SerializeField, Tooltip("困難模式二段變招結束後的後搖倍率（拉長破綻作為成功防禦的獎賞）。")]
        private float hardComboRecoveryMultiplier = 1.35f;

        [SerializeField, Tooltip("困難模式偵測玩家蓄力觸發墊步反制的距離（公尺）。")]
        private float hardFeintDetectRange = 2.6f;

        [SerializeField, Tooltip("困難模式墊步持續秒數。")]
        private float hardFeintDuration = 0.22f;

        [SerializeField, Tooltip("困難模式墊步速度倍率（相對 moveSpeed）。")]
        private float hardFeintSpeedMultiplier = 2.2f;

        [SerializeField, Tooltip("困難模式墊步冷卻秒數。")]
        private float hardFeintCooldown = 3.5f;

        private Phase _phase = Phase.Idle;
        private float _phaseTime;
        private float _cooldownLeft;
        private float _feintCooldownLeft;
        private int _completedAttackCount;
        private bool _endedWithCombo;
        private int _feintDirection = 1;

        /// <inheritdoc />
        protected override void Think(float dt)
        {
            if (_cooldownLeft > 0f) _cooldownLeft -= dt;
            if (_feintCooldownLeft > 0f) _feintCooldownLeft -= dt;
            Self.SetPassThrough(false); // 只有包夾走位那一幀會重新要求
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
                        ActivateAttack(damageMultiplier);
                    }
                    break;

                case Phase.Active:
                    if (_phaseTime >= attackActive)
                    {
                        if (attackHitbox != null) attackHitbox.Deactivate();
                        float dist = Mathf.Abs(DeltaXToTarget);
                        if (HardMeleeRules.ShouldChainCombo(IsHardMode, _completedAttackCount, dist, hardComboTriggerRange))
                        {
                            FaceTarget();
                            _endedWithCombo = true;
                            BattleEvents.RaiseEnemyCue(EnemyCueEvent.HardComboTelegraph);
                            EnterPhase(Phase.ComboStartup);
                        }
                        else
                        {
                            _endedWithCombo = false;
                            EnterPhase(Phase.Recovery);
                        }
                    }
                    break;

                case Phase.ComboStartup:
                    Self.Move(0f);
                    if (_phaseTime >= hardComboStartup * Self.StartupTimeScale)
                    {
                        EnterPhase(Phase.ComboActive);
                        ActivateAttack(hardComboDamageMultiplier);
                    }
                    break;

                case Phase.ComboActive:
                    if (_phaseTime >= attackActive)
                    {
                        if (attackHitbox != null) attackHitbox.Deactivate();
                        EnterPhase(Phase.Recovery);
                    }
                    break;

                case Phase.Recovery:
                    float recoveryDuration = _endedWithCombo ? attackRecovery * hardComboRecoveryMultiplier : attackRecovery;
                    if (_phaseTime >= recoveryDuration)
                    {
                        _completedAttackCount++;
                        _endedWithCombo = false;
                        _cooldownLeft = IsHardMode ? attackCooldown * 0.85f : attackCooldown;
                        ReleaseAttackToken();
                        EnterPhase(Phase.Idle);
                    }
                    break;

                case Phase.FeintStep:
                    Self.Move(_feintDirection * moveSpeed * hardFeintSpeedMultiplier);
                    if (_phaseTime >= hardFeintDuration)
                    {
                        Self.Move(0f);
                        _feintCooldownLeft = hardFeintCooldown;
                        FaceTarget();
                        // 墊步拉開或貼近後，若持有攻擊權且在攻擊距離內立刻起攻，否則回待機。
                        if (HasAttackToken && Mathf.Abs(DeltaXToTarget) <= attackRange * 1.15f)
                        {
                            NotifyAttackStarted();
                            EnterPhase(Phase.Startup);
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

            // 困難模式：偵測玩家眼前長按蓄力，觸發墊步反制（不直接傷害，破壞無腦站樁蓄力）
            bool playerCharging = TargetCombat != null && TargetCombat.Brain != null &&
                                  TargetCombat.Brain.State == PlayerCombatState.Charging;
            if (HardMeleeRules.ShouldFeintStep(IsHardMode, playerCharging, distance, hardFeintDetectRange, _feintCooldownLeft <= 0f))
            {
                // 距離貼臉時急後撤，略遠時快步突進壓迫
                _feintDirection = distance <= attackRange ? -(dx >= 0f ? 1 : -1) : (dx >= 0f ? 1 : -1);
                BattleEvents.RaiseEnemyCue(EnemyCueEvent.HardComboTelegraph);
                EnterPhase(Phase.FeintStep);
                return;
            }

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

            // 沒輪到：一般模式在原側保持距離；困難模式若有隊友在同側則繞往玩家另一側包夾。
            float selfOffset = transform.position.x - Target.position.x;
            bool sameSideAlly = IsHardMode && HasAliveAllyOnSameSide(selfOffset);
            Self.SetPassThrough(sameSideAlly); // 本體會互相擋住，不穿身就只會一直推玩家
            float desiredSide = HardMeleeRules.ComputeDesiredWaitSide(IsHardMode, selfOffset, sameSideAlly);
            float targetX = Target.position.x + desiredSide * waitRange;
            float deltaToSlot = targetX - transform.position.x;
            float waitSpeed = moveSpeed * (sameSideAlly ? waitSpeedMultiplier * 1.25f : waitSpeedMultiplier);
            if (Mathf.Abs(deltaToSlot) > 0.35f) Self.Move(Mathf.Sign(deltaToSlot) * waitSpeed);
            else Self.Move(0f);
        }

        private bool HasAliveAllyOnSameSide(float selfOffset)
        {
            Transform parent = transform.parent;
            if (parent == null || Target == null) return false;
            int mySign = selfOffset >= 0f ? 1 : -1;
            int myId = Self != null ? Self.HudId : 0;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform sibling = parent.GetChild(i);
                if (sibling == transform) continue;
                if (!sibling.TryGetComponent(out EnemyCombatant other) || !other.IsAlive) continue;
                float otherOffset = sibling.position.x - Target.position.x;
                int otherSign = otherOffset >= 0f ? 1 : -1;
                // 只讓編號較大（後生成）的敵人主動繞背，避免兩隻互相讓位來回抖動。
                if (otherSign == mySign && other.HudId < myId) return true;
            }
            return false;
        }

        private void ActivateAttack(float multiplier)
        {
            if (attackHitbox == null || Self.Data == null) return;
            int attack = CalculateMoveAttack(multiplier);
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
            if (_phase == Phase.Startup || _phase == Phase.Active || _phase == Phase.ComboStartup || _phase == Phase.ComboActive)
            {
                _cooldownLeft = Mathf.Max(_cooldownLeft, attackCooldown * 0.5f);
            }
            _endedWithCombo = false;
            EnterPhase(Phase.Idle);
        }
    }
}
