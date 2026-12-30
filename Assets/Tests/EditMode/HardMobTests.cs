using EdenFall.Combat;
using NUnit.Framework;

namespace EdenFall.Tests.EditMode
{
    /// <summary>
    /// 節點 4 驗證：困難模式雙軌群戰調度（EnemyTurnScheduler）、近戰 7 狀態純邏輯與遠程 6 狀態純邏輯。
    /// </summary>
    public class HardMobTests
    {
        private sealed class FakeTaker : IEnemyTurnTaker
        {
            public bool CanHoldToken { get; set; } = true;
        }

        // ---- 雙軌調度器 ----

        [Test]
        public void Scheduler_NormalMode_NeverGrantsAssistToken()
        {
            var s = new EnemyTurnScheduler(2.5f, 4f, 0.4f);
            var melee = new FakeTaker();
            var ranged = new FakeTaker();
            s.Register(melee);
            s.Register(ranged);

            Assert.IsTrue(s.RequestToken(melee));
            s.NotifyAttackStarted(melee);
            s.Tick(1.0f);
            Assert.IsFalse(s.RequestAssistToken(ranged));
            Assert.AreEqual(0.4f, s.EffectiveHandoffGap, 1e-4f);
        }

        [Test]
        public void Scheduler_HardMode_EnforcesMinOffsetAndCooldownForAssist()
        {
            var s = new EnemyTurnScheduler(2.5f, 4f, 0.4f);
            s.SetHardMode(true);
            Assert.AreEqual(0.2f, s.EffectiveHandoffGap, 1e-4f, "困難模式轉交空檔減半");

            var melee = new FakeTaker();
            var ranged = new FakeTaker();
            s.Register(melee);
            s.Register(ranged);

            Assert.IsTrue(s.RequestToken(melee));
            // 尚未開始出招，不可掩護
            Assert.IsFalse(s.RequestAssistToken(ranged));

            s.NotifyAttackStarted(melee);
            // 同幀或未滿 0.45s，不可重疊出招
            s.Tick(0.30f);
            Assert.IsFalse(s.RequestAssistToken(ranged));

            // 滿 0.45s 後允許掩護
            s.Tick(0.20f);
            Assert.IsTrue(s.RequestAssistToken(ranged));
            Assert.AreSame(ranged, s.AssistHolder);

            // 歸還後進入冷卻，無法立刻連發掩護
            s.ReleaseAssistToken(ranged);
            Assert.IsNull(s.AssistHolder);
            Assert.IsFalse(s.RequestAssistToken(ranged));

            s.Tick(EnemyTurnScheduler.AssistCooldownSeconds);
            Assert.IsTrue(s.RequestAssistToken(ranged));
        }

        [Test]
        public void Scheduler_AssistHolder_LeavesPrimaryQueue_SoOthersAreNotBlocked()
        {
            var s = new EnemyTurnScheduler(2.5f, 4f, 0.4f);
            s.SetHardMode(true);
            var melee = new FakeTaker();
            var ranged = new FakeTaker();
            s.Register(melee);
            s.Register(ranged);
            Assert.IsTrue(s.RequestToken(melee));
            s.NotifyAttackStarted(melee);
            Assert.IsFalse(s.RequestToken(ranged), "先排進主攻隊伍");
            s.Tick(0.5f);
            Assert.IsTrue(s.RequestAssistToken(ranged));

            s.ReleaseToken(melee);
            s.Tick(0.2f);
            s.Tick(0.01f);
            Assert.IsNull(s.Holder, "掩護中的遠程不應再被發到主攻擊權");
            Assert.IsTrue(s.RequestToken(melee), "近戰可以立刻接著出手");
        }

        // ---- 近戰困難純邏輯 ----

        [Test]
        public void HardMelee_ComboChainsEverySecondAttackInRange()
        {
            Assert.IsFalse(HardMeleeRules.ShouldChainCombo(false, 1, 1.5f, 2.0f), "一般模式不接二段");
            Assert.IsFalse(HardMeleeRules.ShouldChainCombo(true, 0, 1.5f, 2.0f), "第 1 刀不接二段");
            Assert.IsTrue(HardMeleeRules.ShouldChainCombo(true, 1, 1.5f, 2.0f), "第 2 刀距離內接二段");
            Assert.IsFalse(HardMeleeRules.ShouldChainCombo(true, 1, 2.5f, 2.0f), "超出距離不空揮二段");
        }

        [Test]
        public void HardMelee_FeintStepAndFlankSide()
        {
            Assert.IsFalse(HardMeleeRules.ShouldFeintStep(false, true, 1.5f, 2.6f, true));
            Assert.IsTrue(HardMeleeRules.ShouldFeintStep(true, true, 2.0f, 2.6f, true));
            Assert.IsFalse(HardMeleeRules.ShouldFeintStep(true, false, 2.0f, 2.6f, true));

            // 同側有隊友時，困難模式繞往另一側包夾
            Assert.AreEqual(1f, HardMeleeRules.ComputeDesiredWaitSide(false, 2f, true));
            Assert.AreEqual(-1f, HardMeleeRules.ComputeDesiredWaitSide(true, 2f, true));
            Assert.AreEqual(1f, HardMeleeRules.ComputeDesiredWaitSide(true, 2f, false));
        }

        // ---- 遠程困難純邏輯 ----

        [Test]
        public void HardRanged_BurstGapExceedsPerfectParryWindow()
        {
            // 0.28s > 0.20s 完美格擋窗口，確保兩連發都能被連續完美彈反
            Assert.Greater(HardRangedRules.BurstGapSeconds, 0.20f);
            Assert.AreEqual(1, HardRangedRules.ShotCountForTurn(false, 1));
            Assert.AreEqual(1, HardRangedRules.ShotCountForTurn(true, 0));
            Assert.AreEqual(2, HardRangedRules.ShotCountForTurn(true, 1));
        }

        [Test]
        public void HardRanged_BackstepAndAntiAirAngle()
        {
            Assert.IsFalse(HardRangedRules.ShouldBackstepHop(false, 1.5f, 2.1f, true));
            Assert.IsTrue(HardRangedRules.ShouldBackstepHop(true, 1.5f, 2.1f, true));
            Assert.AreEqual(0f, HardRangedRules.ComputeShotAngleDeg(false, 2.0f, 2, 0.85f, 14f));
            Assert.AreEqual(14f, HardRangedRules.ComputeShotAngleDeg(true, 1.2f, 0, 0.85f, 14f), 1e-4f);
            Assert.Greater(HardRangedRules.ComputeShotAngleDeg(true, 0f, 2, 0.85f, 14f), 0f, "每第 3 發有防空變化");
        }
    }
}
