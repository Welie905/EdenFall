using EdenFall.Combat;
using NUnit.Framework;

namespace EdenFall.Tests.EditMode
{
    /// <summary>
    /// 節點 5 驗證：困難模式精英怪／反叛幫組長 11 狀態純邏輯（舉盾反擊與彈反破盾、0.65x 轉身與回馬槍、半血折返衝刺、破甲狂暴）。
    /// </summary>
    public class HardEliteTests
    {
        [Test]
        public void ShieldBash_TriggeredByBlockedHeavyOrThreeFrontHits()
        {
            var tracker = new HardEliteCounterTracker();

            // 一般模式不觸發
            Assert.IsFalse(tracker.RecordHit(false, false, true, true));
            Assert.IsFalse(tracker.TryConsumeShieldBash(false, true, true));

            // 困難模式：蓄力被正面舉盾擋下立刻排入盾擊反擊
            Assert.IsTrue(tracker.RecordHit(true, false, true, true));
            Assert.IsTrue(tracker.TryConsumeShieldBash(true, true, true));
            Assert.IsFalse(tracker.TryConsumeShieldBash(true, true, true), "消耗後不再重複觸發");

            // 困難模式：正面舉盾連吃 3 下普攻排入盾擊反擊
            Assert.IsFalse(tracker.RecordHit(true, false, true, false));
            Assert.IsFalse(tracker.RecordHit(true, false, true, false));
            Assert.IsTrue(tracker.RecordHit(true, false, true, false));
            Assert.IsTrue(tracker.TryConsumeShieldBash(true, true, true));
        }

        [Test]
        public void ParriedShieldBash_ForceOpensShieldForFrontArmorBreak()
        {
            var shield = new EliteShieldLogic(0.5f);
            Assert.IsTrue(shield.Raised);

            shield.ForceOpen(HardEliteRules.ParriedShieldBashOpenSeconds);
            Assert.IsFalse(shield.Raised, "彈反盾擊後立刻收盾");
            shield.Tick(0.5f, false);
            Assert.IsFalse(shield.Raised, "仍在 0.8s 正面破甲窗口內");
            shield.Tick(0.35f, false);
            Assert.IsTrue(shield.Raised, "超過 0.8s 後重新舉盾");
        }

        [Test]
        public void HardTurnDelay_IsScaledTo65Percent_AndBackhandsEverySecondFlank()
        {
            var turn = new EliteTurnTracker(1.0f, 0.1f, 1);
            Assert.IsFalse(turn.Tick(0.60f, -2f, HardEliteRules.TurnDelayScale));
            Assert.IsTrue(turn.Tick(0.06f, -2f, HardEliteRules.TurnDelayScale), "困難模式 0.65s 完成轉身");

            var tracker = new HardEliteCounterTracker();
            Assert.IsFalse(tracker.RecordFlankTurnAndShouldBackhand(false, false), "一般模式無回馬槍");
            Assert.IsFalse(tracker.RecordFlankTurnAndShouldBackhand(true, false), "第 1 次繞背不回馬槍");
            Assert.IsTrue(tracker.RecordFlankTurnAndShouldBackhand(true, false), "第 2 次繞背觸發回馬槍");
            Assert.IsFalse(tracker.RecordFlankTurnAndShouldBackhand(true, true), "破甲後不走舉盾回馬槍");
        }

        [Test]
        public void HalfHp_UnlocksDoubleRedDash_AndArmorBreakUnlocksFrenzy()
        {
            Assert.IsFalse(HardEliteRules.ShouldDoubleDash(false, 50, 100));
            Assert.IsFalse(HardEliteRules.ShouldDoubleDash(true, 51, 100));
            Assert.IsTrue(HardEliteRules.ShouldDoubleDash(true, 50, 100));

            Assert.IsFalse(HardEliteRules.ShouldChainFrenzySlash(false, true, false, 1.2f, 1.5f));
            Assert.IsFalse(HardEliteRules.ShouldChainFrenzySlash(true, false, false, 1.2f, 1.5f));
            Assert.IsTrue(HardEliteRules.ShouldChainFrenzySlash(true, true, false, 1.2f, 1.5f));
            Assert.IsFalse(HardEliteRules.ShouldChainFrenzySlash(true, true, true, 1.2f, 1.5f), "最多二連斬，不無限連");
        }
    }
}
