using EdenFall.Combat;
using NUnit.Framework;

namespace EdenFall.Tests.EditMode
{
    /// <summary>
    /// 戰鬥表現用的純邏輯：PlayerCombatBrain 的蓄力／飲用進度，以及佔位提示的閃爍規則（蓄力閃爍、蓄滿常亮）。
    /// </summary>
    public class CombatFeedbackLogicTests
    {
        private const float Step = 0.01f;

        private PlayerCombatTuning _t;
        private PlayerCombatBrain _brain;

        [SetUp]
        public void SetUp()
        {
            _t = new PlayerCombatTuning();
            _brain = new PlayerCombatBrain(_t, () => true);
            _brain.Begin(false);
        }

        private void Run(float seconds)
        {
            int steps = UnityEngine.Mathf.RoundToInt(seconds / Step);
            for (int i = 0; i < steps; i++) _brain.Tick(Step, true);
        }

        // ---- 蓄力進度 ----

        [Test]
        public void ChargeProgress_ZeroOutsideCharging()
        {
            Assert.AreEqual(0f, _brain.ChargeProgress);
            _brain.PressAttack();
            Assert.AreEqual(0f, _brain.ChargeProgress, "輕擊前搖時不算蓄力");
        }

        [Test]
        public void ChargeProgress_RisesToOneAndClamps()
        {
            _brain.PressAttack();
            Run(0.30f);
            Assume.That(_brain.State, Is.EqualTo(PlayerCombatState.Charging));
            float early = _brain.ChargeProgress;
            Run(_t.chargeFullTime * 0.5f);
            float half = _brain.ChargeProgress;
            Assert.Greater(half, early);
            Assert.Less(half, 1f);
            Run(_t.chargeFullTime);
            Assert.AreEqual(1f, _brain.ChargeProgress, 1e-4f);
            Assert.IsTrue(_brain.IsChargeFull, "進度滿與 IsChargeFull 一致");
        }

        [Test]
        public void ChargeProgress_ResetsAfterRelease()
        {
            _brain.PressAttack();
            Run(0.30f + _t.chargeFullTime);
            _brain.ReleaseAttack();
            Assert.AreEqual(0f, _brain.ChargeProgress);
        }

        // ---- 飲用進度 ----

        [Test]
        public void HealProgress_FillsDuringHealing_ZeroAfterDodgeCancel()
        {
            _brain.PressPotion();
            Assume.That(_brain.State, Is.EqualTo(PlayerCombatState.Healing));
            Run(_t.healDuration * 0.5f);
            Assert.AreEqual(0.5f, _brain.HealProgress, 0.03f);
            _brain.PressDodge();
            Assert.AreEqual(0f, _brain.HealProgress, "被閃避取消後不再顯示進度");
        }

        // ---- 閃爍規則 ----

        [Test]
        public void Blink_FrequencyRisesWithProgress()
        {
            Assert.AreEqual(3f, CueBlink.Frequency(0f, 3f, 12f), 1e-4f);
            Assert.AreEqual(12f, CueBlink.Frequency(1f, 3f, 12f), 1e-4f);
            Assert.AreEqual(3f, CueBlink.Frequency(-1f, 3f, 12f), 1e-4f, "進度夾在 0～1");
        }

        [Test]
        public void Blink_TogglesWhileCharging_SolidWhenFull()
        {
            float phase = 0f;
            bool sawOn = false, sawOff = false;
            for (int i = 0; i < 60; i++)
            {
                phase = CueBlink.Advance(phase, 1f / 60f, 0.5f, 3f, 12f);
                if (CueBlink.IsVisible(phase, 0.5f)) sawOn = true; else sawOff = true;
            }
            Assert.IsTrue(sawOn && sawOff, "蓄力中應亮暗交替");

            for (int i = 0; i < 60; i++)
            {
                phase = CueBlink.Advance(phase, 1f / 60f, 1f, 3f, 12f);
                Assert.IsTrue(CueBlink.IsVisible(phase, 1f), "蓄滿後常亮不閃");
            }
        }

        [Test]
        public void Blink_PhaseStaysInUnitRange()
        {
            float phase = CueBlink.Advance(0.9f, 1f, 1f, 3f, 12f);
            Assert.GreaterOrEqual(phase, 0f);
            Assert.Less(phase, 1f);
        }
    }
}
