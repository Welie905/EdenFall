using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>
    /// 戰鬥開始與結算的提示音（Bootstrap 常駐）：只監聽 <see cref="BattleEvents"/>，不影響任何流程。
    /// 欄位留空則不出聲。
    /// </summary>
    public sealed class BattleStingerSfx : MonoBehaviour
    {
        [SerializeField, Tooltip("2D 戰場載入、戰鬥正式開始時。")]
        private SoundCue battleStartCue;

        [SerializeField, Tooltip("戰鬥勝利時。")]
        private SoundCue victoryCue;

        [SerializeField, Tooltip("戰鬥敗北時。")]
        private SoundCue defeatCue;

        [SerializeField, Tooltip("撤退成功時。")]
        private SoundCue retreatCue;

        private void OnEnable()
        {
            BattleEvents.BattleStarted += HandleBattleStarted;
            BattleEvents.BattleEnded += HandleBattleEnded;
        }

        private void OnDisable()
        {
            BattleEvents.BattleStarted -= HandleBattleStarted;
            BattleEvents.BattleEnded -= HandleBattleEnded;
        }

        private void HandleBattleStarted(BattleContext context)
        {
            if (battleStartCue != null) battleStartCue.Play();
        }

        private void HandleBattleEnded(BattleOutcome outcome, BattleContext context)
        {
            SoundCue cue = outcome == BattleOutcome.Victory ? victoryCue
                : outcome == BattleOutcome.Defeat ? defeatCue
                : retreatCue;
            if (cue != null) cue.Play();
        }
    }
}
