using System;
using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 2D 玩家戰鬥狀態機（掛在 Player2D Root）：把 InputReader 的 Combat 事件交給 <see cref="PlayerCombatBrain"/>，
    /// 依狀態驅動 <see cref="Player2DMotor"/> 與 <see cref="Hitbox2D"/>，並以 <see cref="CombatDamageCalculator"/>
    /// 計算受到的傷害後寫入 Core 的 PlayerStats（HP 由 PlayerStats 單一持有）。
    /// </summary>
    [RequireComponent(typeof(Player2DMotor))]
    [DisallowMultipleComponent]
    public sealed class CombatStateMachine : MonoBehaviour, ICombatant
    {
        [SerializeField, Tooltip("手感參數（docs/02 §6、§6.1）。")]
        private PlayerCombatTuning tuning = new PlayerCombatTuning();

        [SerializeField, Tooltip("普攻與空中普攻的判定框。")]
        private Hitbox2D lightHitbox;

        [SerializeField, Tooltip("蓄力重擊的判定框；留空則共用普攻判定框。")]
        private Hitbox2D heavyHitbox;

        private Player2DMotor _motor;
        private PlayerCombatBrain _brain;
        private InputReader _input;
        private PlayerStats _stats;
        private Hitbox2D _activeHitbox;
        private bool _bound;

        /// <summary>戰敗（HP 歸零）時觸發一次。</summary>
        public event Action Defeated;

        /// <summary>被攻擊且有效（彈反、格擋或受擊）時觸發，供鏡頭震動等表現層使用。</summary>
        public event Action<HitOutcome, AttackInfo> HitResolved;

        /// <summary>純邏輯狀態機（唯讀查詢用）。</summary>
        public PlayerCombatBrain Brain => _brain;

        /// <inheritdoc />
        public CombatTeam Team => CombatTeam.Player;
        /// <inheritdoc />
        public bool IsAlive => _brain != null && !_brain.IsDead;
        /// <inheritdoc />
        public int Facing => _motor != null ? _motor.Facing : 1;
        /// <inheritdoc />
        public Transform Root => transform;

        private void Awake()
        {
            _motor = GetComponent<Player2DMotor>();
            _brain = new PlayerCombatBrain(tuning, CanDrinkPotion);
            _brain.JumpStarted += _motor.Jump;
            _brain.DodgeStarted += HandleDodgeStarted;
            _brain.StateChanged += HandleStateChanged;
            _brain.AttackActiveStarted += HandleAttackActiveStarted;
            _brain.AttackActiveEnded += HandleAttackActiveEnded;
            _brain.HealCompleted += HandleHealCompleted;
        }

        private void Start()
        {
            CoreServices.WhenReady(Bind);
        }

        private void OnDestroy()
        {
            Unbind();
        }

        /// <summary>開戰：<paramref name="openingStagger"/> 為 true 時帶開場硬直（敵先碰到玩家）。</summary>
        public void BeginBattle(bool openingStagger)
        {
            _brain.Begin(openingStagger);
        }

        private void Bind()
        {
            if (this == null || _bound) return;
            CoreServices.TryGet(out _stats);
            if (!CoreServices.TryGet(out _input)) return;
            _input.AttackPressed += _brain.PressAttack;
            _input.AttackReleased += _brain.ReleaseAttack;
            _input.BlockPressed += _brain.PressBlock;
            _input.BlockReleased += _brain.ReleaseBlock;
            _input.CombatJumpPressed += _brain.PressJump;
            _input.DodgePressed += _brain.PressDodge;
            _input.CombatPotionPressed += _brain.PressPotion;
            _input.HeldStatesReset += _brain.ResetHeldStates;
            _bound = true;
        }

        private void Unbind()
        {
            if (!_bound || _input == null) return;
            _input.AttackPressed -= _brain.PressAttack;
            _input.AttackReleased -= _brain.ReleaseAttack;
            _input.BlockPressed -= _brain.PressBlock;
            _input.BlockReleased -= _brain.ReleaseBlock;
            _input.CombatJumpPressed -= _brain.PressJump;
            _input.DodgePressed -= _brain.PressDodge;
            _input.CombatPotionPressed -= _brain.PressPotion;
            _input.HeldStatesReset -= _brain.ResetHeldStates;
            _bound = false;
        }

        private void Update()
        {
            _brain.AllowChainParry = DifficultyManager.IsHardActive;
            _brain.Tick(Time.deltaTime, _motor.IsGrounded);
            float horizontal = _input != null ? _input.CombatMove : 0f;
            _motor.SetMoveInput(horizontal, _brain.CanMoveHorizontally);
        }

        // ------------------------------------------------------------------ ICombatant

        /// <inheritdoc />
        public bool ReceiveAttack(in AttackInfo info)
        {
            if (!IsAlive) return false;
            HitOutcome outcome = _brain.ReceiveHit(info.Unblockable);
            if (outcome == HitOutcome.Ignored) return false;
            HitResolved?.Invoke(outcome, info);

            int defense = _stats != null ? _stats.Defense : 0;
            GuardResult guard = outcome == HitOutcome.Parried ? GuardResult.PerfectBlock
                : outcome == HitOutcome.Blocked ? GuardResult.NormalBlock
                : GuardResult.None;
            int damage = CombatDamageCalculator.EnemyAttackDamage(info.Attack, defense, guard, tuning.normalBlockDamageMultiplier);

            if (outcome == HitOutcome.Parried)
            {
                info.Source?.OnParried(this);
                return true;
            }

            if (_stats != null) _stats.TakeDamage(damage);
            if (outcome == HitOutcome.Hit && info.Source != null)
            {
                int away = info.Source.Root.position.x <= transform.position.x ? 1 : -1;
                _motor.Knockback(away, tuning.knockbackDistance, tuning.hitstunDuration);
            }

            if (_stats != null && _stats.Hp <= 0)
            {
                _brain.Kill();
            }
            return true;
        }

        /// <inheritdoc />
        public void OnParried(ICombatant parrier)
        {
            // 玩家攻擊不會被彈反（Phase 3 精英舉盾另行處理）。
        }

        // ------------------------------------------------------------------ 狀態事件

        private bool CanDrinkPotion()
        {
            return _stats != null && _stats.CheckPotion() == PotionUseResult.Ok;
        }

        private void HandleDodgeStarted()
        {
            _motor.Dodge(tuning.dodgeInvincibleDuration);
        }

        private void HandleStateChanged(PlayerCombatState from, PlayerCombatState to)
        {
            if (from == PlayerCombatState.Dodging) _motor.EndDodge(tuning.overlapRecoveryTimeout);
            if (to == PlayerCombatState.Dead)
            {
                _motor.Halt();
                Defeated?.Invoke();
            }
        }

        private void HandleAttackActiveStarted(PlayerAttackKind kind, int combo)
        {
            bool heavy = kind == PlayerAttackKind.Heavy;
            _activeHitbox = heavy && heavyHitbox != null ? heavyHitbox : lightHitbox;
            if (_activeHitbox == null) return;
            int attack = _stats != null ? _stats.Attack : 0;
            _activeHitbox.Activate(new AttackInfo(this, attack, heavy, false), Facing);
        }

        private void HandleAttackActiveEnded()
        {
            if (_activeHitbox != null) _activeHitbox.Deactivate();
            _activeHitbox = null;
        }

        private void HandleHealCompleted()
        {
            // 飲用完畢才扣道具並回復（被閃避或受擊中斷時不會走到這裡）。
            if (_stats != null) _stats.TryDrinkPotion();
        }
    }
}
