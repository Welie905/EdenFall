using EdenFall.Combat;
using NUnit.Framework;

namespace EdenFall.Tests.EditMode
{
    /// <summary>
    /// 節點 6 驗證：困難模式汽水怪 Boss 18 狀態純邏輯（延遲二連拍、3+2 噴吐、紅光衝撞接氣泡連攜、水閥門博弈、25% 過壓、彈反延淋濕獎賞）。
    /// </summary>
    public class HardBossTests
    {
        [Test]
        public void SlamCombo_ChainsEverySecondSlamInHardMode()
        {
            Assert.IsFalse(HardBossRules.ShouldChainSlamCombo(false, 1, 1.5f, 1.8f));
            Assert.IsFalse(HardBossRules.ShouldChainSlamCombo(true, 0, 1.5f, 1.8f));
            Assert.IsTrue(HardBossRules.ShouldChainSlamCombo(true, 1, 2.0f, 1.8f));
            Assert.IsFalse(HardBossRules.ShouldChainSlamCombo(true, 1, 4.0f, 1.8f), "玩家已閃遠不空拍");
        }

        [Test]
        public void SpitBarrage_AnglesAndWaveTwo()
        {
            Assert.AreEqual(2, HardBossRules.PhaseOneHardAngles.Length);
            Assert.AreEqual(3, HardBossRules.PhaseTwoHardWaveOneAngles.Length);
            Assert.AreEqual(2, HardBossRules.PhaseTwoHardWaveTwoAngles.Length);
            Assert.IsFalse(HardBossRules.ShouldFireSpitWaveTwo(false, true));
            Assert.IsFalse(HardBossRules.ShouldFireSpitWaveTwo(true, false));
            Assert.IsTrue(HardBossRules.ShouldFireSpitWaveTwo(true, true));
        }

        [Test]
        public void ChargeToBubble_OnlyInHardPhaseTwoEverySecondCharge()
        {
            Assert.IsFalse(HardBossRules.ShouldChainChargeToBubble(false, true, 1));
            Assert.IsFalse(HardBossRules.ShouldChainChargeToBubble(true, false, 1));
            Assert.IsFalse(HardBossRules.ShouldChainChargeToBubble(true, true, 0));
            Assert.IsTrue(HardBossRules.ShouldChainChargeToBubble(true, true, 1));
            Assert.Greater(HardBossRules.ComboBubbleRecoverySeconds, 1.2f, "連攜後給更大喘息破綻");
        }

        [Test]
        public void ValveAvoidance_EscapesOnlyWhenDryAndInsideReadyZone()
        {
            Assert.AreEqual(BossMove.None, HardBossRules.ChooseValveEscapeMove(false, false, true, true, true));
            Assert.AreEqual(BossMove.None, HardBossRules.ChooseValveEscapeMove(true, true, true, true, true), "已淋濕不急著逃");
            Assert.AreEqual(BossMove.None, HardBossRules.ChooseValveEscapeMove(true, false, false, true, true));
            Assert.AreEqual(BossMove.Charge, HardBossRules.ChooseValveEscapeMove(true, false, true, true, true));
            Assert.AreEqual(BossMove.Spit, HardBossRules.ChooseValveEscapeMove(true, false, true, false, true));
            Assert.AreEqual(BossMove.None, HardBossRules.ChooseValveEscapeMove(true, false, true, false, false));
        }

        [Test]
        public void Overpressure_TriggersAt25PercentHp()
        {
            Assert.IsFalse(HardBossRules.IsOverpressureHp(false, 50, 300));
            Assert.IsFalse(HardBossRules.IsOverpressureHp(true, 76, 300));
            Assert.IsTrue(HardBossRules.IsOverpressureHp(true, 75, 300));
            Assert.IsFalse(HardBossRules.IsOverpressureHp(true, 0, 300));
        }

        [Test]
        public void HardWetDurationAndParryExtendReward()
        {
            // 困難模式 7.0s 淋濕＋20s 雙閥門仍無法永控（70% 上限）
            Assert.IsFalse(ValveCoverage.AllowsPermanentWet(2, 20f, HardBossRules.HardWetDurationSeconds));
            Assert.AreEqual(0.7f, ValveCoverage.MaxWetFraction(2, 20f, HardBossRules.HardWetDurationSeconds), 1e-4f);

            // 完美彈反／反彈命中延長淋濕 +1.5s，乾燥時不生效
            var wet = new WetStatus(0.75f, 0.75f);
            Assert.IsFalse(wet.Extend(HardBossRules.ParryOrReflectWetBonusSeconds, 12f));
            wet.Apply(HardBossRules.HardWetDurationSeconds);
            wet.Tick(3.0f); // 剩 4.0s
            Assert.IsTrue(wet.Extend(HardBossRules.ParryOrReflectWetBonusSeconds, 12f));
            Assert.AreEqual(5.5f, wet.Remaining, 1e-4f);
        }
    }
}
