using System.Collections.Generic;
using EdenFall.Core;
using NUnit.Framework;

namespace EdenFall.Tests.EditMode
{
    /// <summary>
    /// 節點 2 驗證：困難模式補給點一次性限制、戰敗重生還原、勝利後永久鎖定與一般模式無限制。
    /// </summary>
    public class RefillLimitTests
    {
        private HashSet<string> _registry;
        private RefillLimitTracker _tracker;

        [SetUp]
        public void SetUp()
        {
            _registry = new HashSet<string>();
            _tracker = new RefillLimitTracker(
                key => _registry.Contains(key),
                key => _registry.Add(key),
                key => _registry.Remove(key));
        }

        [Test]
        public void NormalMode_AllowsUnlimitedRefills()
        {
            Assert.IsTrue(_tracker.TryConsume("SC004:Refill", GameDifficulty.Normal));
            Assert.IsTrue(_tracker.TryConsume("SC004:Refill", GameDifficulty.Normal));
            Assert.IsTrue(_tracker.CanUse("SC004:Refill", GameDifficulty.Normal));
            Assert.AreEqual(0, _registry.Count);
        }

        [Test]
        public void HardMode_SingleUse_ThenBlockedUntilRestored()
        {
            Assert.IsTrue(_tracker.CanUse("SC004:Refill", GameDifficulty.Hard));
            Assert.IsTrue(_tracker.TryConsume("SC004:Refill", GameDifficulty.Hard));
            Assert.IsTrue(_tracker.IsDepleted("SC004:Refill", GameDifficulty.Hard));
            Assert.IsFalse(_tracker.TryConsume("SC004:Refill", GameDifficulty.Hard));

            // 暫停選單切回一般模式後立刻可用，再切回困難模式仍維持已耗盡
            Assert.IsTrue(_tracker.CanUse("SC004:Refill", GameDifficulty.Normal));
            Assert.IsFalse(_tracker.CanUse("SC004:Refill", GameDifficulty.Hard));
        }

        [Test]
        public void HardMode_DefeatRestoresRefillUsedBeforeDeath()
        {
            Assert.IsTrue(_tracker.TryConsume("SC007:BossRefill", GameDifficulty.Hard));
            Assert.IsTrue(_tracker.IsDepleted("SC007:BossRefill", GameDifficulty.Hard));
            Assert.AreEqual(1, _tracker.PendingCount);

            int restored = _tracker.RestorePendingOnDefeat();
            Assert.AreEqual(1, restored);
            Assert.AreEqual(0, _tracker.PendingCount);
            Assert.IsTrue(_tracker.CanUse("SC007:BossRefill", GameDifficulty.Hard));
            Assert.IsTrue(_tracker.TryConsume("SC007:BossRefill", GameDifficulty.Hard));
        }

        [Test]
        public void HardMode_VictoryCommitsRefillPermanently_SubsequentDefeatDoesNotRestoreOldOne()
        {
            // 先在組長前用補給點 A 並贏得戰鬥
            Assert.IsTrue(_tracker.TryConsume("SC004:LeaderRefill", GameDifficulty.Hard));
            _tracker.CommitPendingOnVictory();
            Assert.AreEqual(0, _tracker.PendingCount);
            Assert.IsTrue(_tracker.IsDepleted("SC004:LeaderRefill", GameDifficulty.Hard));

            // 之後在 Boss 前用補給點 B 並戰敗 → 只還原 B，不還原已鎖定的 A
            Assert.IsTrue(_tracker.TryConsume("SC007:BossRefill", GameDifficulty.Hard));
            int restored = _tracker.RestorePendingOnDefeat();
            Assert.AreEqual(1, restored);
            Assert.IsTrue(_tracker.IsDepleted("SC004:LeaderRefill", GameDifficulty.Hard));
            Assert.IsTrue(_tracker.CanUse("SC007:BossRefill", GameDifficulty.Hard));
        }

        [Test]
        public void WouldRefill_OnlyWhenARefillableStatIsNotFull()
        {
            Assert.IsFalse(RefillLimitTracker.WouldRefill(true, true, true, true, true, true), "全滿不該消耗");
            Assert.IsTrue(RefillLimitTracker.WouldRefill(true, false, true, true, true, true), "缺血可補");
            Assert.IsTrue(RefillLimitTracker.WouldRefill(true, true, true, true, true, false), "缺投擲物可補");
            Assert.IsFalse(RefillLimitTracker.WouldRefill(false, false, false, false, true, true), "這個點不補血，缺血也不算");
        }
    }
}
