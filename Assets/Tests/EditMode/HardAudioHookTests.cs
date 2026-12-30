using EdenFall.Core;
using NUnit.Framework;

namespace EdenFall.Tests.EditMode
{
    /// <summary>
    /// 節點 7 驗證：困難模式敵人特殊音效事件匯流排（BattleEvents.EnemyCueTriggered）訂閱與發布。
    /// </summary>
    public class HardAudioHookTests
    {
        [Test]
        public void BattleEvents_RaiseEnemyCue_DeliversAllHardCueTypes()
        {
            EnemyCueEvent[] all =
            {
                EnemyCueEvent.HardComboTelegraph,
                EnemyCueEvent.HardRangedBurst,
                EnemyCueEvent.HardShieldBash,
                EnemyCueEvent.HardDoubleDash,
                EnemyCueEvent.HardBossComboRed,
                EnemyCueEvent.HardBossOverpressure,
                EnemyCueEvent.HardWetExtended,
            };

            var received = new System.Collections.Generic.List<EnemyCueEvent>();
            void Handler(EnemyCueEvent e) => received.Add(e);

            BattleEvents.EnemyCueTriggered += Handler;
            try
            {
                foreach (EnemyCueEvent cue in all) BattleEvents.RaiseEnemyCue(cue);
            }
            finally
            {
                BattleEvents.EnemyCueTriggered -= Handler;
            }

            CollectionAssert.AreEqual(all, received);
        }
    }
}
