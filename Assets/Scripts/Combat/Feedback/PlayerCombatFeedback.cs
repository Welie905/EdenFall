using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 2D 玩家戰鬥表現驅動（掛在 Player2D Root）：只讀取 <see cref="PlayerCombatBrain"/> 的狀態與事件，
    /// 決定「何時、哪個動作」並呼叫對應的 <see cref="CombatCue"/>；不改變任何戰鬥邏輯。
    /// 每個欄位可以留空（不顯示），也可以換成正式特效的 CombatCue。
    /// </summary>
    [RequireComponent(typeof(CombatStateMachine))]
    [DisallowMultipleComponent]
    public sealed class PlayerCombatFeedback : MonoBehaviour
    {
        [SerializeField, Tooltip("蓄力中：每幀收到 0～1 進度（佔位：手部小方塊閃爍，蓄滿常亮）。")]
        private CombatCue chargeCue;

        [SerializeField, Tooltip("飲用中：每幀收到 0～1 進度（佔位：頭上綠色進度條）。")]
        private CombatCue healCue;

        [SerializeField, Tooltip("飲用完成（已扣補品並回血）時觸發一次。")]
        private CombatCue healCompletedCue;

        [SerializeField, Tooltip("飲用被閃避或受擊打斷（不扣補品）時觸發一次。")]
        private CombatCue healInterruptedCue;

        [SerializeField, Tooltip("格擋中持續顯示。")]
        private CombatCue blockCue;

        [SerializeField, Tooltip("完美格擋（彈反）成功時觸發一次。")]
        private CombatCue parryCue;

        [SerializeField, Tooltip("閃避（無敵）中持續顯示。")]
        private CombatCue dodgeCue;

        [SerializeField, Tooltip("受擊硬直中持續顯示。")]
        private CombatCue hitstunCue;

        [SerializeField, Tooltip("開場硬直（被偷襲）中持續顯示。")]
        private CombatCue openingStaggerCue;

        [SerializeField, Tooltip("在 Console 印出狀態切換（僅 Editor／Development Build）。")]
        private bool logStateChanges = true;

        private PlayerCombatBrain _brain;
        private bool _healEndPending;
        private bool _healCompleted;

        private void Start()
        {
            _brain = GetComponent<CombatStateMachine>().Brain;
            if (_brain == null) return;
            _brain.StateChanged += HandleStateChanged;
            _brain.HealCompleted += HandleHealCompleted;
            // 開場硬直等狀態可能在本元件 Start 前就已進入。
            PlayCue(CueFor(_brain.State));
        }

        private void OnDestroy()
        {
            if (_brain == null) return;
            _brain.StateChanged -= HandleStateChanged;
            _brain.HealCompleted -= HandleHealCompleted;
        }

        private void Update()
        {
            if (_brain == null) return;
            if (_brain.State == PlayerCombatState.Charging && chargeCue != null) chargeCue.SetProgress(_brain.ChargeProgress);
            if (_brain.State == PlayerCombatState.Healing && healCue != null) healCue.SetProgress(_brain.HealProgress);
        }

        private void LateUpdate()
        {
            // 狀態機先切出 Healing、之後才發 HealCompleted，所以「是否被打斷」等到本幀尾端再判斷。
            if (!_healEndPending) return;
            _healEndPending = false;
            if (!_healCompleted)
            {
                TriggerCue(healInterruptedCue);
                Log("飲用被打斷（不扣補品）");
            }
        }

        private void HandleStateChanged(PlayerCombatState from, PlayerCombatState to)
        {
            StopCue(CueFor(from));
            if (from == PlayerCombatState.Healing) _healEndPending = true;
            if (to == PlayerCombatState.Healing) _healCompleted = false;
            if (to == PlayerCombatState.ParryCounter) TriggerCue(parryCue);
            PlayCue(CueFor(to));
            Log($"{from} → {to}");
        }

        private void HandleHealCompleted()
        {
            _healCompleted = true;
            TriggerCue(healCompletedCue);
            Log("飲用完成");
        }

        private CombatCue CueFor(PlayerCombatState state)
        {
            switch (state)
            {
                case PlayerCombatState.Charging: return chargeCue;
                case PlayerCombatState.Healing: return healCue;
                case PlayerCombatState.Blocking: return blockCue;
                case PlayerCombatState.Dodging: return dodgeCue;
                case PlayerCombatState.Hitstun: return hitstunCue;
                case PlayerCombatState.OpeningStagger: return openingStaggerCue;
                default: return null;
            }
        }

        private static void PlayCue(CombatCue cue)
        {
            if (cue != null) cue.Play();
        }

        private static void StopCue(CombatCue cue)
        {
            if (cue != null) cue.Stop();
        }

        private static void TriggerCue(CombatCue cue)
        {
            if (cue != null) cue.Trigger();
        }

        private void Log(string message)
        {
#if UNITY_EDITOR || DEBUG
            if (logStateChanges) Debug.Log($"[PlayerCombat] {message}", this);
#endif
        }
    }
}
