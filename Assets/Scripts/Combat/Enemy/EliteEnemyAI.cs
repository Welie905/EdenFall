using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 精英敵人 AI（反叛幫組長、SC006 精英共用；一般模式 7 狀態；困難模式 11 狀態）：
    /// - 一般模式：正面舉盾、轉身延遲繞背、一般斬擊與紅光衝刺。
    /// - 困難模式新增：
    ///   1) 舉盾反擊（<c>ShieldBashStartup / ShieldBashActive</c>）：正面硬砍或蓄力撞盾即反擊，完美彈反反破出 0.8s 正面收盾窗口；
    ///   2) 受壓回馬槍（<c>TurnBackhandStartup</c>）：轉身延遲 0.65 倍，每第 2 次繞背帶橫掃反擊；
    ///   3) 半血二段折返紅光衝刺（<c>DoubleDashTelegraph</c>）：HP ≤ 50% 衝過玩家後紅光二閃折返再衝；
    ///   4) 破甲狂暴（<c>ArmorBrokenFrenzy</c>）：破甲後改採二連斬、攻擊間隔縮短 25%。
    /// 純邏輯在 <see cref="EliteTurnTracker"/>、<see cref="EliteShieldLogic"/>、<see cref="EliteMoveSelector"/>、<see cref="HardEliteCounterTracker"/>。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EliteEnemyAI : EnemyBrainBase
    {
        private enum Phase
        {
            Idle,
            SlashStartup,
            SlashActive,
            SlashRecovery,
            DashTelegraph,
            DashActive,
            DashRecovery,
            ShieldBashStartup,
            ShieldBashActive,
            TurnBackhandStartup,
            DoubleDashTelegraph,
        }

        [Header("參照")]
        [SerializeField, Tooltip("近戰斬擊判定框。")]
        private Hitbox2D slashHitbox;

        [SerializeField, Tooltip("紅光衝刺判定框（衝刺期間持續開啟）。")]
        private Hitbox2D dashHitbox;

        [SerializeField, Tooltip("紅光預警驅動（可留空：只是看不到預警）。")]
        private TelegraphController telegraph;

        [SerializeField, Tooltip("舉盾中顯示的提示（佔位色塊；可留空）。")]
        private CombatCue shieldCue;

        [Header("移動與轉身")]
        [SerializeField, Tooltip("追擊移動速度（公尺／秒）。")]
        private float moveSpeed = 2.2f;

        [SerializeField, Tooltip("沒輪到攻擊權時與玩家保持的水平距離（公尺）。")]
        private float waitRange = 2.8f;

        [SerializeField, Tooltip("等待時的移動速度倍率（相對 moveSpeed）。")]
        private float waitSpeedMultiplier = 0.6f;

        [SerializeField, Tooltip("目標跑到背後後，持續多久才轉身（秒）；這段時間就是玩家繞背蓄力的窗口。")]
        private float turnDelay = 1.0f;

        [SerializeField, Tooltip("目標水平距離小於此值時不判定方向，避免貼身抖動（公尺）。")]
        private float turnDeadZone = 0.15f;

        [Header("舉盾")]
        [SerializeField, Tooltip("出招結束（或被打斷、暈眩結束）後多久重新舉盾（秒）；這段是正面的收盾空檔。")]
        private float shieldRaiseDelay = 0.5f;

        [Header("斬擊（一般攻擊）")]
        [SerializeField, Tooltip("進入斬擊的距離（公尺，水平）。")]
        private float slashRange = 1.5f;

        [SerializeField, Tooltip("斬擊 Atk 倍率（docs/02 §4.3；1.0 = 組長打初始玩家 11）。")]
        private float slashDamageMultiplier = 1f;

        [SerializeField, Tooltip("斬擊前搖秒數。")]
        private float slashStartup = 0.5f;

        [SerializeField, Tooltip("斬擊判定秒數。")]
        private float slashActive = 0.15f;

        [SerializeField, Tooltip("斬擊後搖秒數。")]
        private float slashRecovery = 0.7f;

        [SerializeField, Tooltip("每次出招後到下次出招的最短間隔秒數。")]
        private float attackCooldown = 1.0f;

        [Header("紅光衝刺（不可格擋）")]
        [SerializeField, Tooltip("衝刺 Atk 倍率（一般模式 1.0；困難模式套用 HardEliteRules.HardDashDamageMultiplier）。")]
        private float dashDamageMultiplier = 1f;

        [SerializeField, Tooltip("紅光預警秒數（站定閃爍，之後衝出）。")]
        private float dashTelegraphDuration = 0.8f;

        [SerializeField, Tooltip("衝刺速度（公尺／秒）。")]
        private float dashSpeed = 9f;

        [SerializeField, Tooltip("衝刺距離（公尺）。")]
        private float dashDistance = 5f;

        [SerializeField, Tooltip("衝刺後搖秒數（不轉身、不舉盾，是繞背的主要窗口）。")]
        private float dashRecovery = 1.2f;

        [SerializeField, Tooltip("衝刺冷卻秒數。")]
        private float dashCooldown = 4f;

        [SerializeField, Tooltip("目標至少這麼遠才優先衝刺（公尺，水平）。")]
        private float dashMinRange = 3.5f;

        [SerializeField, Tooltip("目標超過這個距離不衝刺（公尺，水平）。")]
        private float dashMaxRange = 7.5f;

        [SerializeField, Tooltip("連續斬擊幾次後，即使距離近也改用紅光衝刺（0 = 只在遠距離衝刺）。")]
        private int slashesBeforeDash = 2;

        [Header("困難模式進階招式（一般模式不啟用）")]
        [SerializeField, Tooltip("困難模式舉盾反擊前搖秒數（可完美格擋；彈反成功會震開 0.8s 收盾破綻）。")]
        private float hardShieldBashStartup = 0.32f;

        [SerializeField, Tooltip("困難模式舉盾反擊 Atk 倍率。")]
        private float hardShieldBashMultiplier = 0.9f;

        [SerializeField, Tooltip("困難模式舉盾反擊冷卻秒數。")]
        private float hardShieldBashCooldown = 3.0f;

        [SerializeField, Tooltip("困難模式受壓回馬槍前搖秒數（可格擋）。")]
        private float hardBackhandStartup = 0.38f;

        [SerializeField, Tooltip("困難模式半血二段折返衝刺的二閃預警秒數。")]
        private float hardDoubleDashTelegraph = 0.55f;

        [SerializeField, Tooltip("困難模式破甲狂暴二連斬第二段前搖秒數。")]
        private float hardFrenzySecondSlashStartup = 0.34f;

        private EliteTurnTracker _turn;
        private EliteShieldLogic _shield;
        private HardEliteCounterTracker _counter;
        private Phase _phase = Phase.Idle;
        private float _phaseTime;
        private float _attackCooldownLeft;
        private float _dashCooldownLeft;
        private float _shieldBashCooldownLeft;
        private int _slashesSinceDash;
        private bool _shieldShown;
        private bool _frenzySecondSlashActive;
        private bool _doubleDashSecondLeg;
        private bool _inShieldBash;

        /// <inheritdoc />
        protected override void Awake()
        {
            base.Awake();
            _turn = new EliteTurnTracker(turnDelay, turnDeadZone, Self.Facing);
            _shield = new EliteShieldLogic(shieldRaiseDelay);
            _counter = new HardEliteCounterTracker();
            // 只設定判定值；提示（Cue）可能尚未 Awake，留到第一個 LateUpdate 才同步顯示。
            Self.ShieldRaised = _shield.Raised;
            Self.HitReceived += HandleHitReceived;
            Self.Parried += HandleParried;
        }

        /// <inheritdoc />
        protected override void OnDestroy()
        {
            if (Self != null)
            {
                Self.HitReceived -= HandleHitReceived;
                Self.Parried -= HandleParried;
            }
            base.OnDestroy();
        }

        // 舉盾狀態不受開戰延遲影響，每幀同步到 EnemyCombatant（命中判定讀這個值）。
        private void LateUpdate()
        {
            if (Self.ArmorBroken && !_shield.Broken)
            {
                _shield.Break();
                _counter.Reset();
            }
            _shield.Tick(Time.deltaTime, Self.IsStunned || !Self.IsAlive);
            ApplyShield();
        }

        private void HandleHitReceived(bool fromBehind, bool blockedHeavyByShield, bool _)
        {
            if (!IsHardMode || _shield.Broken) return;
            _counter.RecordHit(true, fromBehind, _shield.Raised, blockedHeavyByShield);
        }

        private void HandleParried(ICombatant _)
        {
            if (!IsHardMode) return;
            // 完美格擋精英的舉盾反擊 → 震開盾牌 0.8s，創造高回報正面破甲窗口！
            if (_inShieldBash && !_shield.Broken)
            {
                _shield.ForceOpen(HardEliteRules.ParriedShieldBashOpenSeconds);
                ApplyShield();
#if UNITY_EDITOR || DEBUG
                Debug.Log($"[EliteEnemyAI] {name} 舉盾反擊遭完美彈反！強制收盾 {HardEliteRules.ParriedShieldBashOpenSeconds:F1}s");
#endif
            }
        }

        /// <inheritdoc />
        protected override void Think(float dt)
        {
            if (_attackCooldownLeft > 0f) _attackCooldownLeft -= dt;
            if (_dashCooldownLeft > 0f) _dashCooldownLeft -= dt;
            if (_shieldBashCooldownLeft > 0f) _shieldBashCooldownLeft -= dt;
            // 生成端可能直接設定面向（BattleTransitionManager 開場面向玩家），以本體為準。
            if (_turn.Facing != Self.Facing) _turn.SnapTo(Self.Facing);
            if (!Self.CanAct || Target == null) return;

            _phaseTime += dt;
            switch (_phase)
            {
                case Phase.Idle:
                    TickIdle(dt);
                    break;

                case Phase.SlashStartup:
                    Self.Move(0f);
                    float currentSlashStartup = _frenzySecondSlashActive ? hardFrenzySecondSlashStartup : slashStartup;
                    if (_phaseTime >= currentSlashStartup)
                    {
                        EnterPhase(Phase.SlashActive);
                        ActivateHitbox(slashHitbox, slashDamageMultiplier, false);
                    }
                    break;

                case Phase.SlashActive:
                    if (_phaseTime >= slashActive)
                    {
                        if (slashHitbox != null) slashHitbox.Deactivate();
                        float dist = Mathf.Abs(DeltaXToTarget);
                        if (HardEliteRules.ShouldChainFrenzySlash(IsHardMode, Self.ArmorBroken, _frenzySecondSlashActive, dist, slashRange))
                        {
                            FaceTarget();
                            _frenzySecondSlashActive = true;
                            BattleEvents.RaiseEnemyCue(EnemyCueEvent.HardComboTelegraph);
                            EnterPhase(Phase.SlashStartup);
                        }
                        else
                        {
                            EnterPhase(Phase.SlashRecovery);
                        }
                    }
                    break;

                case Phase.SlashRecovery:
                    if (_phaseTime >= slashRecovery)
                    {
                        _slashesSinceDash++;
                        _frenzySecondSlashActive = false;
                        FinishAttack();
                    }
                    break;

                case Phase.ShieldBashStartup:
                    Self.Move(0f);
                    if (_phaseTime >= hardShieldBashStartup)
                    {
                        EnterPhase(Phase.ShieldBashActive);
                        ActivateHitbox(slashHitbox, hardShieldBashMultiplier, false);
                    }
                    break;

                case Phase.ShieldBashActive:
                    if (_phaseTime >= slashActive)
                    {
                        if (slashHitbox != null) slashHitbox.Deactivate();
                        _inShieldBash = false;
                        _shieldBashCooldownLeft = hardShieldBashCooldown;
                        EnterPhase(Phase.SlashRecovery);
                    }
                    break;

                case Phase.TurnBackhandStartup:
                    Self.Move(0f);
                    if (_phaseTime >= hardBackhandStartup)
                    {
                        EnterPhase(Phase.SlashActive);
                        ActivateHitbox(slashHitbox, slashDamageMultiplier, false);
                    }
                    break;

                case Phase.DashTelegraph:
                    Self.Move(0f);
                    float effectiveDashTelegraph = IsHardMode
                        ? dashTelegraphDuration * HardEliteRules.DashTelegraphScale
                        : dashTelegraphDuration;
                    if (_phaseTime >= effectiveDashTelegraph)
                    {
                        EnterPhase(Phase.DashActive);
                        float dashMult = IsHardMode ? HardEliteRules.HardDashDamageMultiplier : dashDamageMultiplier;
                        ActivateHitbox(dashHitbox, dashMult, true);
                    }
                    break;

                case Phase.DoubleDashTelegraph:
                    Self.Move(0f);
                    if (_phaseTime >= hardDoubleDashTelegraph)
                    {
                        EnterPhase(Phase.DashActive);
                        ActivateHitbox(dashHitbox, HardEliteRules.HardDashDamageMultiplier, true);
                    }
                    break;

                case Phase.DashActive:
                    Self.Move(Self.Facing * dashSpeed);
                    if (_phaseTime >= DashDuration)
                    {
                        Self.Move(0f);
                        if (dashHitbox != null) dashHitbox.Deactivate();
                        if (telegraph != null) telegraph.End();

                        int maxHp = Self.Data != null ? Self.Data.MaxHp : 0;
                        if (!_doubleDashSecondLeg && HardEliteRules.ShouldDoubleDash(IsHardMode, Self.Hp, maxHp))
                        {
                            _doubleDashSecondLeg = true;
                            FaceTarget();
                            _turn.SnapTo(Self.Facing);
                            if (telegraph != null) telegraph.Begin(hardDoubleDashTelegraph);
                            BattleEvents.RaiseEnemyCue(EnemyCueEvent.HardDoubleDash);
                            EnterPhase(Phase.DoubleDashTelegraph);
#if UNITY_EDITOR || DEBUG
                            Debug.Log($"[EliteEnemyAI] {name} 半血折返二段紅光衝刺！（t={Time.time:F2}）");
#endif
                        }
                        else
                        {
                            EnterPhase(Phase.DashRecovery);
                        }
                    }
                    break;

                case Phase.DashRecovery:
                    Self.Move(0f);
                    if (_phaseTime >= dashRecovery)
                    {
                        _slashesSinceDash = 0;
                        _doubleDashSecondLeg = false;
                        _dashCooldownLeft = dashCooldown;
                        FinishAttack();
                    }
                    break;
            }
        }

        private float DashDuration => dashSpeed > 0f ? Mathf.Max(0.05f, dashDistance / dashSpeed) : 0.05f;

        private void TickIdle(float dt)
        {
            float dx = DeltaXToTarget;
            float distance = Mathf.Abs(dx);

            // 困難模式：舉盾扛下蓄力或連扛 3 刀 → 優先發動盾擊反擊（不需等到一般冷卻結束）
            if (distance <= slashRange * 1.15f && _counter.TryConsumeShieldBash(IsHardMode, _shield.Raised, _shieldBashCooldownLeft <= 0f))
            {
                FaceTarget();
                _turn.SnapTo(Self.Facing);
                _inShieldBash = true;
                Self.Move(0f);
                BattleEvents.RaiseEnemyCue(EnemyCueEvent.HardShieldBash);
                BeginAttack(Phase.ShieldBashStartup);
                return;
            }

            float turnScale = IsHardMode ? HardEliteRules.TurnDelayScale : 1f;
            if (_turn.Tick(dt, dx, turnScale))
            {
                Self.SetFacing(_turn.Facing);
#if UNITY_EDITOR || DEBUG
                Debug.Log($"[EliteEnemyAI] {name} 轉身完成 → 面向 {(_turn.Facing > 0 ? "右" : "左")}（t={Time.time:F2}）");
#endif
                // 困難模式：每第 2 次被繞背轉身完成時帶出一記可格擋的「受壓回馬槍」
                if (distance <= slashRange * 1.3f && _counter.RecordFlankTurnAndShouldBackhand(IsHardMode, Self.ArmorBroken))
                {
                    Self.Move(0f);
                    BattleEvents.RaiseEnemyCue(EnemyCueEvent.HardComboTelegraph);
                    BeginAttack(Phase.TurnBackhandStartup);
                    return;
                }
            }
            // 目標在背後：轉身前站定，不出招也不倒退走（繞背窗口）。
            if (_turn.IsTurning)
            {
                Self.Move(0f);
                return;
            }

            bool myTurn = _attackCooldownLeft <= 0f && RequestAttackToken();
            if (myTurn)
            {
                EliteMove move = EliteMoveSelector.Choose(distance, slashRange, dashMinRange, dashMaxRange,
                    _dashCooldownLeft <= 0f, _slashesSinceDash, slashesBeforeDash);
                switch (move)
                {
                    case EliteMove.Slash:
                        Self.Move(0f);
                        _frenzySecondSlashActive = false;
                        BeginAttack(Phase.SlashStartup);
                        break;
                    case EliteMove.RedDash:
                        Self.Move(0f);
                        _doubleDashSecondLeg = false;
                        BeginAttack(Phase.DashTelegraph);
                        float teleDur = IsHardMode ? dashTelegraphDuration * HardEliteRules.DashTelegraphScale : dashTelegraphDuration;
                        if (telegraph != null) telegraph.Begin(teleDur);
#if UNITY_EDITOR || DEBUG
                        Debug.Log($"[EliteEnemyAI] {name} 紅光衝刺預警（{teleDur:F2}s，不可格擋）");
#endif
                        break;
                    default:
                        Self.Move(Mathf.Sign(dx) * moveSpeed);
                        break;
                }
                return;
            }

            // 沒輪到：維持在等待距離附近，不貼身擠成一團。
            float waitSpeed = moveSpeed * waitSpeedMultiplier;
            if (distance > waitRange + 0.3f) Self.Move(Mathf.Sign(dx) * waitSpeed);
            else if (distance < waitRange - 0.5f) Self.Move(-Mathf.Sign(dx) * waitSpeed);
            else Self.Move(0f);
        }

        private void BeginAttack(Phase phase)
        {
            _turn.CancelTurn();
            _shield.BeginAttack();
            ApplyShield();
            NotifyAttackStarted();
            EnterPhase(phase);
        }

        private void FinishAttack()
        {
            float cdScale = IsHardMode && Self.ArmorBroken ? HardEliteRules.BrokenFrenzyCooldownScale : 1f;
            _attackCooldownLeft = attackCooldown * cdScale;
            _inShieldBash = false;
            _shield.EndAttack();
            ReleaseAttackToken();
            EnterPhase(Phase.Idle);
        }

        private void ActivateHitbox(Hitbox2D hitbox, float multiplier, bool unblockable)
        {
            if (hitbox == null || Self.Data == null) return;
            int attack = CalculateMoveAttack(multiplier);
            hitbox.Activate(new AttackInfo(Self, attack, false, unblockable), Self.Facing);
        }

        private void EnterPhase(Phase phase)
        {
            _phase = phase;
            _phaseTime = 0f;
        }

        private void ApplyShield()
        {
            bool raised = _shield.Raised;
            Self.ShieldRaised = raised;
            if (shieldCue == null || raised == _shieldShown) return;
            _shieldShown = raised;
            if (raised) shieldCue.Play();
            else shieldCue.Stop();
        }

        /// <inheritdoc />
        protected override void OnInterrupted()
        {
            if (slashHitbox != null) slashHitbox.Deactivate();
            if (dashHitbox != null) dashHitbox.Deactivate();
            if (telegraph != null) telegraph.End(true);
            if (_phase != Phase.Idle)
            {
                _shield.EndAttack();
                _attackCooldownLeft = Mathf.Max(_attackCooldownLeft, attackCooldown * 0.5f);
                if (_phase == Phase.DashTelegraph || _phase == Phase.DoubleDashTelegraph || _phase == Phase.DashActive)
                {
                    _dashCooldownLeft = Mathf.Max(_dashCooldownLeft, dashCooldown * 0.5f);
                }
            }
            _inShieldBash = false;
            _frenzySecondSlashActive = false;
            _doubleDashSecondLeg = false;
            EnterPhase(Phase.Idle);
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 p = transform.position;
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.6f);
            Gizmos.DrawLine(p + Vector3.left * dashMinRange + Vector3.up * 0.15f, p + Vector3.right * dashMinRange + Vector3.up * 0.15f);
            Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.6f);
            Gizmos.DrawLine(p + Vector3.left * slashRange, p + Vector3.right * slashRange);
        }
    }
}
