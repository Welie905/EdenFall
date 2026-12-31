using System;

namespace EdenFall.Combat
{
    /// <summary>2D 玩家戰鬥狀態（docs/02 §2.2 矩陣）。攻擊的前搖／判定／後搖拆成三態。</summary>
    public enum PlayerCombatState
    {
        /// <summary>待機／移動。</summary>
        IdleMove,
        /// <summary>空中。</summary>
        Airborne,
        /// <summary>格擋中（前 0.20s 為完美窗口）。</summary>
        Blocking,
        /// <summary>完美格擋後的反擊窗口。</summary>
        ParryCounter,
        /// <summary>攻擊前搖。</summary>
        AttackStartup,
        /// <summary>攻擊判定中。</summary>
        AttackActive,
        /// <summary>攻擊後搖。</summary>
        AttackRecovery,
        /// <summary>地面蓄力中。</summary>
        Charging,
        /// <summary>飲用補品中。</summary>
        Healing,
        /// <summary>閃避中（無敵）。</summary>
        Dodging,
        /// <summary>受擊硬直。</summary>
        Hitstun,
        /// <summary>開場硬直（敵先碰到玩家）。</summary>
        OpeningStagger,
        /// <summary>暈眩（目前沒有來源，保留擴充）。</summary>
        Stunned,
        /// <summary>戰敗。</summary>
        Dead,
    }

    /// <summary>攻擊種類。</summary>
    public enum PlayerAttackKind
    {
        /// <summary>地面普攻（連段）。</summary>
        Light,
        /// <summary>空中普攻。</summary>
        Air,
        /// <summary>蓄力重擊。</summary>
        Heavy,
    }

    /// <summary>玩家指令；數值越大優先權越高（閃避 &gt; 跳躍 &gt; 格擋 &gt; 攻擊 &gt; 補品）。</summary>
    public enum CombatCommand
    {
        /// <summary>無。</summary>
        None = 0,
        /// <summary>飲用補品（Q）。</summary>
        Potion = 1,
        /// <summary>攻擊（LMB 按下）。</summary>
        Attack = 2,
        /// <summary>格擋（RMB 按下）。</summary>
        Block = 3,
        /// <summary>跳躍（Space）。</summary>
        Jump = 4,
        /// <summary>閃避（Shift）。</summary>
        Dodge = 5,
    }

    /// <summary>玩家被攻擊時的反應（§2.4 受擊總則）。</summary>
    public enum HitOutcome
    {
        /// <summary>無效（閃避無敵、已死亡）。</summary>
        Ignored,
        /// <summary>完美格擋：0 傷害，進 ParryCounter，呼叫端震退攻擊者。</summary>
        Parried,
        /// <summary>普通格擋：減傷，維持 Blocking 並進格擋硬直。</summary>
        Blocked,
        /// <summary>受擊：進 Hitstun（喝藥被打斷不扣道具）。</summary>
        Hit,
    }

    /// <summary>
    /// 2D 玩家戰鬥狀態機的純邏輯（不依賴 Unity 物件，供 EditMode 測試）。
    /// 負責：零延遲輕擊轉蓄力、禁空中蓄力與落地取消、0.15s 統一輸入緩衝（保留最高優先權／最新指令）、
    /// 取消優先權、閃避冷卻與無敵、格擋／完美格擋、§2.4 受擊總則。
    /// 由 <c>CombatStateMachine</c> 每幀呼叫 <see cref="Tick"/>，並把輸入事件轉成 Press／Release 呼叫。
    /// </summary>
    public sealed class PlayerCombatBrain
    {
        // 起跳後忽略「仍在地面」回報的時間，避免起跳同一幀就判定落地。
        private const float JumpGroundIgnoreTime = 0.1f;

        private readonly PlayerCombatTuning _t;
        private readonly Func<bool> _canDrinkPotion;

        private float _stateTime;
        private float _timeSinceJump = JumpGroundIgnoreTime;
        private bool _grounded = true;
        private bool _attackHeld;
        private float _attackHeldTime;
        private bool _blockHeld;
        private float _blockTime;
        private bool _blockStunned;
        private float _blockStunLeft;
        private float _dodgeCooldownLeft;
        private float _stunDuration;
        private float _recoveryDuration;
        private bool _recoveryOpensCombo;
        private int _nextComboIndex;
        private bool _comboWindowOpen;
        private CombatCommand _buffered;
        private float _bufferAge;

        /// <summary>狀態切換（舊, 新）。</summary>
        public event Action<PlayerCombatState, PlayerCombatState> StateChanged;
        /// <summary>需要起跳（由 Motor 施加跳躍速度）。</summary>
        public event Action JumpStarted;
        /// <summary>閃避開始（由 Motor 施加衝刺與穿身）。</summary>
        public event Action DodgeStarted;
        /// <summary>攻擊進入判定（種類, 連段序號）；開啟 Hitbox。</summary>
        public event Action<PlayerAttackKind, int> AttackActiveStarted;
        /// <summary>攻擊判定結束（含被取消）；關閉 Hitbox。</summary>
        public event Action AttackActiveEnded;
        /// <summary>飲用動作完成（呼叫端此時才扣道具並回血）。</summary>
        public event Action HealCompleted;

        /// <summary>目前狀態。</summary>
        public PlayerCombatState State { get; private set; } = PlayerCombatState.IdleMove;
        /// <summary>目前（或最後一次）攻擊種類。</summary>
        public PlayerAttackKind AttackKind { get; private set; }
        /// <summary>目前地面普攻連段序號（1 起算）。</summary>
        public int ComboIndex { get; private set; }
        /// <summary>目前狀態已持續秒數。</summary>
        public float StateTime => _stateTime;
        /// <summary>蓄力是否已蓄滿。</summary>
        public bool IsChargeFull => State == PlayerCombatState.Charging && _stateTime >= _t.chargeFullTime;
        /// <summary>蓄力進度 0～1（非蓄力狀態為 0；供表現層顯示）。</summary>
        public float ChargeProgress => State == PlayerCombatState.Charging ? Progress01(_stateTime, _t.chargeFullTime) : 0f;
        /// <summary>飲用進度 0～1（非飲用狀態為 0；供表現層顯示）。</summary>
        public float HealProgress => State == PlayerCombatState.Healing ? Progress01(_stateTime, _t.healDuration) : 0f;
        /// <summary>緩衝槽中的指令。</summary>
        public CombatCommand BufferedCommand => _buffered;
        /// <summary>是否無敵（閃避中）。</summary>
        public bool IsInvincible => State == PlayerCombatState.Dodging;
        /// <summary>是否處於格擋硬直。</summary>
        public bool IsBlockStunned => State == PlayerCombatState.Blocking && _blockStunned;
        /// <summary>閃避冷卻剩餘秒數。</summary>
        public float DodgeCooldownLeft => _dodgeCooldownLeft;
        /// <summary>完美格擋後的反擊窗口內可否立刻再格擋（困難模式開啟，讓連段可以一下一下彈開）。</summary>
        public bool AllowChainParry { get; set; }
        /// <summary>是否已戰敗。</summary>
        public bool IsDead => State == PlayerCombatState.Dead;

        /// <summary>可否水平移動（待機、空中與空中普攻保留微調；格擋鎖定）。</summary>
        public bool CanMoveHorizontally
        {
            get
            {
                switch (State)
                {
                    case PlayerCombatState.IdleMove:
                    case PlayerCombatState.Airborne:
                        return true;
                    case PlayerCombatState.AttackStartup:
                    case PlayerCombatState.AttackActive:
                    case PlayerCombatState.AttackRecovery:
                        return AttackKind == PlayerAttackKind.Air;
                    default:
                        return false;
                }
            }
        }

        /// <summary>建立狀態機；<paramref name="canDrinkPotion"/> 回傳目前可否喝補品（HP 未滿且有補品）。</summary>
        public PlayerCombatBrain(PlayerCombatTuning tuning, Func<bool> canDrinkPotion)
        {
            _t = tuning ?? new PlayerCombatTuning();
            _canDrinkPotion = canDrinkPotion ?? (() => false);
        }

        /// <summary>開戰：一般進 IdleMove；敵先碰到玩家時進開場硬直。</summary>
        public void Begin(bool openingStagger)
        {
            _buffered = CombatCommand.None;
            _dodgeCooldownLeft = 0f;
            Enter(openingStagger ? PlayerCombatState.OpeningStagger : PlayerCombatState.IdleMove);
        }

        // ------------------------------------------------------------------ 輸入

        /// <summary>LMB 按下。</summary>
        public void PressAttack()
        {
            _attackHeld = true;
            _attackHeldTime = 0f;
            Request(CombatCommand.Attack);
        }

        /// <summary>LMB 放開：蓄滿則釋放重擊，未蓄滿則取消蓄力進後搖。</summary>
        public void ReleaseAttack()
        {
            _attackHeld = false;
            if (State != PlayerCombatState.Charging) return;
            if (_stateTime >= _t.chargeFullTime) StartAttack(PlayerAttackKind.Heavy);
            else EnterRecovery(_t.lightRecovery, false);
        }

        /// <summary>RMB 按下。</summary>
        public void PressBlock()
        {
            _blockHeld = true;
            Request(CombatCommand.Block);
        }

        /// <summary>RMB 放開：結束格擋（格擋硬直中則等硬直結束）。</summary>
        public void ReleaseBlock()
        {
            _blockHeld = false;
            if (State == PlayerCombatState.Blocking && !_blockStunned) Enter(PlayerCombatState.IdleMove);
        }

        /// <summary>Space 按下。</summary>
        public void PressJump() => Request(CombatCommand.Jump);

        /// <summary>Shift 按下。</summary>
        public void PressDodge() => Request(CombatCommand.Dodge);

        /// <summary>Q 按下。</summary>
        public void PressPotion() => Request(CombatCommand.Potion);

        /// <summary>切 Action Map 時清空按住狀態（避免卡鍵）；蓄力中視同放開未蓄滿。</summary>
        public void ResetHeldStates()
        {
            _attackHeld = false;
            _attackHeldTime = 0f;
            _blockHeld = false;
            if (State == PlayerCombatState.Charging) EnterRecovery(_t.lightRecovery, false);
            if (State == PlayerCombatState.Blocking && !_blockStunned) Enter(PlayerCombatState.IdleMove);
        }

        // ------------------------------------------------------------------ 受擊

        /// <summary>
        /// 受到攻擊（§2.4）：閃避無效；格擋中且非紅光 → 完美或普通格擋；其他 → Hitstun。
        /// 扣血由呼叫端依結果計算後呼叫 <see cref="Kill"/>（HP ≤ 0）。
        /// </summary>
        public HitOutcome ReceiveHit(bool unblockable)
        {
            if (State == PlayerCombatState.Dead || State == PlayerCombatState.Dodging) return HitOutcome.Ignored;

            if (State == PlayerCombatState.Blocking && !unblockable)
            {
                if (_blockTime < _t.perfectParryWindow)
                {
                    Enter(PlayerCombatState.ParryCounter);
                    return HitOutcome.Parried;
                }
                _blockStunned = true;
                _blockStunLeft = _t.blockStunDuration;
                return HitOutcome.Blocked;
            }

            Enter(PlayerCombatState.Hitstun);
            return HitOutcome.Hit;
        }

        /// <summary>HP ≤ 0：任何狀態立即進 Dead。</summary>
        public void Kill()
        {
            _buffered = CombatCommand.None;
            Enter(PlayerCombatState.Dead);
        }

        /// <summary>進入暈眩（保留擴充，目前沒有來源）。</summary>
        public void Stun(float duration)
        {
            if (State == PlayerCombatState.Dead) return;
            _stunDuration = Math.Max(0f, duration);
            Enter(PlayerCombatState.Stunned);
        }

        // ------------------------------------------------------------------ 每幀

        /// <summary>推進計時與狀態；<paramref name="grounded"/> 由 Motor 提供。</summary>
        public void Tick(float deltaTime, bool grounded)
        {
            _grounded = grounded;
            if (_dodgeCooldownLeft > 0f) _dodgeCooldownLeft = Math.Max(0f, _dodgeCooldownLeft - deltaTime);
            if (_attackHeld) _attackHeldTime += deltaTime;
            _stateTime += deltaTime;
            _timeSinceJump += deltaTime;
            if (State == PlayerCombatState.Blocking) _blockTime += deltaTime;

            UpdateState(deltaTime);
            ConsumeBuffer(deltaTime);
            _comboWindowOpen = false;
        }

        private void UpdateState(float deltaTime)
        {
            switch (State)
            {
                case PlayerCombatState.IdleMove:
                    if (!_grounded) Enter(PlayerCombatState.Airborne);
                    break;

                case PlayerCombatState.Airborne:
                    if (IsLanded) Enter(PlayerCombatState.IdleMove);
                    break;

                case PlayerCombatState.Blocking:
                    if (_blockStunned)
                    {
                        _blockStunLeft -= deltaTime;
                        if (_blockStunLeft <= 0f) _blockStunned = false;
                    }
                    if (!_blockHeld && !_blockStunned) Enter(PlayerCombatState.IdleMove);
                    break;

                case PlayerCombatState.ParryCounter:
                    if (_stateTime >= _t.parryCounterWindow) Enter(PlayerCombatState.IdleMove);
                    break;

                case PlayerCombatState.AttackStartup:
                    if (LandingCancel()) break;
                    if (_stateTime >= StartupOf(AttackKind))
                    {
                        Enter(PlayerCombatState.AttackActive);
                        AttackActiveStarted?.Invoke(AttackKind, ComboIndex);
                    }
                    break;

                case PlayerCombatState.AttackActive:
                    if (LandingCancel()) break;
                    if (_stateTime >= ActiveOf(AttackKind))
                    {
                        bool finisher = AttackKind == PlayerAttackKind.Light && ComboIndex >= _t.lightComboCount;
                        EnterRecovery(RecoveryOf(AttackKind, finisher), AttackKind == PlayerAttackKind.Light && !finisher);
                    }
                    break;

                case PlayerCombatState.AttackRecovery:
                    if (LandingCancel()) break;
                    if (CanStartCharging())
                    {
                        Enter(PlayerCombatState.Charging);
                        break;
                    }
                    if (_stateTime >= _recoveryDuration)
                    {
                        if (_recoveryOpensCombo)
                        {
                            _nextComboIndex = ComboIndex + 1;
                            _comboWindowOpen = true;
                        }
                        Enter(_grounded ? PlayerCombatState.IdleMove : PlayerCombatState.Airborne);
                    }
                    break;

                case PlayerCombatState.Charging:
                    // 放開由 ReleaseAttack 處理；離地（被擊飛等）視同取消。
                    if (!_grounded) EnterRecovery(_t.lightRecovery, false);
                    break;

                case PlayerCombatState.Healing:
                    if (_stateTime >= _t.healDuration)
                    {
                        Enter(PlayerCombatState.IdleMove);
                        HealCompleted?.Invoke();
                    }
                    break;

                case PlayerCombatState.Dodging:
                    if (_stateTime >= _t.dodgeInvincibleDuration) Enter(_grounded ? PlayerCombatState.IdleMove : PlayerCombatState.Airborne);
                    break;

                case PlayerCombatState.Hitstun:
                    if (_stateTime >= _t.hitstunDuration) Enter(_grounded ? PlayerCombatState.IdleMove : PlayerCombatState.Airborne);
                    break;

                case PlayerCombatState.OpeningStagger:
                    if (_stateTime >= _t.openingStaggerDuration) Enter(PlayerCombatState.IdleMove);
                    break;

                case PlayerCombatState.Stunned:
                    if (_stateTime >= _stunDuration) Enter(PlayerCombatState.IdleMove);
                    break;
            }
        }

        // 空中普攻期間觸地：立即切回 IdleMove（並於同幀消化緩衝）。
        private bool LandingCancel()
        {
            if (AttackKind != PlayerAttackKind.Air || !IsLanded) return false;
            Enter(PlayerCombatState.IdleMove);
            return true;
        }

        // 起跳後短時間內忽略 Motor 的「仍在地面」回報。
        private bool IsLanded => _grounded && _timeSinceJump >= JumpGroundIgnoreTime;

        private bool CanStartCharging()
        {
            return AttackKind == PlayerAttackKind.Light
                && _grounded
                && _attackHeld
                && _attackHeldTime >= _t.chargeThreshold;
        }

        // ------------------------------------------------------------------ 指令與緩衝

        private void Request(CombatCommand command)
        {
            if (State == PlayerCombatState.Dead) return;
            if (TryExecute(command)) return;
            Buffer(command);
        }

        private void Buffer(CombatCommand command)
        {
            // 空中不緩衝地面專屬動作（格擋、補品）。
            if (!_grounded && (command == CombatCommand.Block || command == CombatCommand.Potion)) return;
            // 保留最高優先權；同等或更高優先權時以最新的取代。
            if (_buffered != CombatCommand.None && command < _buffered) return;
            _buffered = command;
            _bufferAge = 0f;
        }

        private void ConsumeBuffer(float deltaTime)
        {
            if (_buffered == CombatCommand.None) return;
            _bufferAge += deltaTime;
            if (_bufferAge > _t.inputBufferWindow)
            {
                _buffered = CombatCommand.None;
                return;
            }
            CombatCommand command = _buffered;
            // 先清空，避免執行時又被寫回自己。
            _buffered = CombatCommand.None;
            if (!TryExecute(command))
            {
                _buffered = command;
            }
        }

        /// <summary>依 §2.2 矩陣嘗試立即執行；回傳 false 代表需進緩衝。</summary>
        private bool TryExecute(CombatCommand command)
        {
            switch (State)
            {
                case PlayerCombatState.IdleMove:
                    switch (command)
                    {
                        case CombatCommand.Dodge: return TryStartDodge();
                        case CombatCommand.Jump: return TryStartJump();
                        case CombatCommand.Block:
                            if (!_blockHeld) return true; // 已放開的緩衝格擋直接丟棄
                            StartBlock();
                            return true;
                        case CombatCommand.Attack:
                            StartAttack(_grounded ? PlayerAttackKind.Light : PlayerAttackKind.Air);
                            return true;
                        case CombatCommand.Potion:
                            if (_canDrinkPotion()) Enter(PlayerCombatState.Healing);
                            return true; // 不可喝時直接丟棄，由呼叫端提示
                    }
                    return true;

                case PlayerCombatState.Airborne:
                    switch (command)
                    {
                        case CombatCommand.Dodge: return TryStartDodge();
                        case CombatCommand.Attack:
                            StartAttack(PlayerAttackKind.Air);
                            return true;
                        case CombatCommand.Block:
                        case CombatCommand.Potion:
                            return true; // 空中不可，也不緩衝
                        default:
                            return false; // 跳躍：無二段跳，留在緩衝等落地
                    }

                case PlayerCombatState.Blocking:
                    if (command == CombatCommand.Dodge) return TryStartDodge();
                    if (command == CombatCommand.Jump) return TryStartJump();
                    if (command == CombatCommand.Block) return true;
                    return false;

                case PlayerCombatState.ParryCounter:
                    if (command == CombatCommand.Dodge) return TryStartDodge();
                    if (command == CombatCommand.Attack)
                    {
                        _comboWindowOpen = false;
                        StartAttack(PlayerAttackKind.Light);
                        return true;
                    }
                    if (command != CombatCommand.Block) return false;
                    if (AllowChainParry && _blockHeld) StartBlock(); // 一般模式不可（丟棄）
                    return true;

                case PlayerCombatState.AttackStartup:
                case PlayerCombatState.AttackActive:
                case PlayerCombatState.AttackRecovery:
                case PlayerCombatState.Charging:
                case PlayerCombatState.Healing:
                    if (command == CombatCommand.Dodge) return TryStartDodge();
                    return false;

                case PlayerCombatState.Dead:
                    return true;

                default:
                    // Dodging / Hitstun / OpeningStagger / Stunned：全部進緩衝。
                    return false;
            }
        }

        private bool TryStartDodge()
        {
            if (_dodgeCooldownLeft > 0f) return false;
            _dodgeCooldownLeft = _t.dodgeCooldown;
            // 喝藥被閃避取消：直接離開 Healing，不觸發 HealCompleted，因此不扣道具。
            Enter(PlayerCombatState.Dodging);
            DodgeStarted?.Invoke();
            return true;
        }

        private bool TryStartJump()
        {
            if (!_grounded) return false;
            _timeSinceJump = 0f;
            Enter(PlayerCombatState.Airborne);
            JumpStarted?.Invoke();
            return true;
        }

        private void StartBlock()
        {
            _blockTime = 0f;
            _blockStunned = false;
            _blockStunLeft = 0f;
            Enter(PlayerCombatState.Blocking);
        }

        private void StartAttack(PlayerAttackKind kind)
        {
            AttackKind = kind;
            if (kind == PlayerAttackKind.Light)
            {
                ComboIndex = _comboWindowOpen && _nextComboIndex <= Math.Max(1, _t.lightComboCount) ? _nextComboIndex : 1;
            }
            else
            {
                ComboIndex = 0;
            }
            _comboWindowOpen = false;
            Enter(PlayerCombatState.AttackStartup);
        }

        private void EnterRecovery(float duration, bool opensCombo)
        {
            _recoveryDuration = duration;
            _recoveryOpensCombo = opensCombo;
            Enter(PlayerCombatState.AttackRecovery);
        }

        private void Enter(PlayerCombatState next)
        {
            PlayerCombatState previous = State;
            if (previous == PlayerCombatState.AttackActive && next != PlayerCombatState.AttackActive)
            {
                AttackActiveEnded?.Invoke();
            }
            if (previous == PlayerCombatState.Blocking && next != PlayerCombatState.Blocking)
            {
                _blockStunned = false;
            }
            State = next;
            _stateTime = 0f;
            StateChanged?.Invoke(previous, next);
        }

        private float StartupOf(PlayerAttackKind kind)
        {
            switch (kind)
            {
                case PlayerAttackKind.Air: return _t.airStartup;
                case PlayerAttackKind.Heavy: return _t.heavyStartup;
                default: return _t.lightStartup;
            }
        }

        private float ActiveOf(PlayerAttackKind kind)
        {
            switch (kind)
            {
                case PlayerAttackKind.Air: return _t.airActive;
                case PlayerAttackKind.Heavy: return _t.heavyActive;
                default: return _t.lightActive;
            }
        }

        private float RecoveryOf(PlayerAttackKind kind, bool finisher)
        {
            switch (kind)
            {
                case PlayerAttackKind.Air: return _t.airRecovery;
                case PlayerAttackKind.Heavy: return _t.heavyRecovery;
                default: return finisher ? _t.lightFinisherRecovery : _t.lightRecovery;
            }
        }

        private static float Progress01(float time, float duration)
        {
            if (duration <= 0f) return 1f;
            return Math.Min(1f, Math.Max(0f, time / duration));
        }
    }
}
