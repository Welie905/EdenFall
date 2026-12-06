using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 2D 玩家音效驅動（掛在 Player2D Root）：只監聽 <see cref="PlayerCombatBrain"/> 與 <see cref="CombatStateMachine"/>
    /// 的既有事件，決定播哪個 <see cref="SoundCue"/>；不改變任何戰鬥邏輯。欄位留空則不出聲。
    /// </summary>
    [RequireComponent(typeof(CombatStateMachine))]
    [DisallowMultipleComponent]
    public sealed class PlayerCombatSfxDriver : MonoBehaviour
    {
        [SerializeField, Tooltip("地面輕擊出手（判定開啟）時。")]
        private SoundCue lightAttackCue;

        [SerializeField, Tooltip("空中攻擊出手時。")]
        private SoundCue airAttackCue;

        [SerializeField, Tooltip("蓄力重擊出手時。")]
        private SoundCue heavyAttackCue;

        [SerializeField, Tooltip("起跳時。")]
        private SoundCue jumpCue;

        [SerializeField, Tooltip("閃避時。")]
        private SoundCue dodgeCue;

        [SerializeField, Tooltip("普通格擋擋下攻擊時。")]
        private SoundCue blockCue;

        [SerializeField, Tooltip("完美格擋（彈反）成功時。")]
        private SoundCue parryCue;

        [SerializeField, Tooltip("玩家受擊時。")]
        private SoundCue hurtCue;

        [SerializeField, Tooltip("喝藥完成（已回血）時。")]
        private SoundCue healCompletedCue;

        [SerializeField, Tooltip("喝藥被閃避或受擊打斷時。")]
        private SoundCue healInterruptedCue;

        [SerializeField, Tooltip("玩家倒下時。")]
        private SoundCue defeatedCue;

        private CombatStateMachine _machine;
        private PlayerCombatBrain _brain;
        private bool _healEndPending;
        private bool _healCompleted;

        private void Awake()
        {
            _machine = GetComponent<CombatStateMachine>();
            _machine.HitResolved += HandleHitResolved;
            _machine.Defeated += HandleDefeated;
        }

        private void Start()
        {
            _brain = _machine.Brain;
            if (_brain == null) return;
            _brain.AttackActiveStarted += HandleAttackActiveStarted;
            _brain.JumpStarted += HandleJumpStarted;
            _brain.DodgeStarted += HandleDodgeStarted;
            _brain.HealCompleted += HandleHealCompleted;
            _brain.StateChanged += HandleStateChanged;
        }

        private void OnDestroy()
        {
            if (_machine != null)
            {
                _machine.HitResolved -= HandleHitResolved;
                _machine.Defeated -= HandleDefeated;
            }
            if (_brain == null) return;
            _brain.AttackActiveStarted -= HandleAttackActiveStarted;
            _brain.JumpStarted -= HandleJumpStarted;
            _brain.DodgeStarted -= HandleDodgeStarted;
            _brain.HealCompleted -= HandleHealCompleted;
            _brain.StateChanged -= HandleStateChanged;
        }

        private void LateUpdate()
        {
            // 狀態機先切出 Healing、之後才發 HealCompleted，所以「是否被打斷」等到本幀尾端再判斷（同 PlayerCombatFeedback）。
            if (!_healEndPending) return;
            _healEndPending = false;
            if (!_healCompleted) Play(healInterruptedCue);
        }

        private void HandleAttackActiveStarted(PlayerAttackKind kind, int comboIndex)
        {
            switch (kind)
            {
                case PlayerAttackKind.Air: Play(airAttackCue); break;
                case PlayerAttackKind.Heavy: Play(heavyAttackCue); break;
                default: Play(lightAttackCue); break;
            }
        }

        private void HandleJumpStarted() => Play(jumpCue);

        private void HandleDodgeStarted() => Play(dodgeCue);

        private void HandleHealCompleted()
        {
            _healCompleted = true;
            Play(healCompletedCue);
        }

        private void HandleStateChanged(PlayerCombatState from, PlayerCombatState to)
        {
            if (from == PlayerCombatState.Healing) _healEndPending = true;
            if (to == PlayerCombatState.Healing) _healCompleted = false;
        }

        private void HandleHitResolved(HitOutcome outcome, AttackInfo info)
        {
            switch (outcome)
            {
                case HitOutcome.Parried: Play(parryCue); break;
                case HitOutcome.Blocked: Play(blockCue); break;
                case HitOutcome.Hit: Play(hurtCue); break;
            }
        }

        private void HandleDefeated() => Play(defeatedCue);

        private static void Play(SoundCue cue)
        {
            if (cue != null) cue.Play();
        }
    }
}
