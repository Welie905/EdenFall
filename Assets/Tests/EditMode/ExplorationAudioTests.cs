using EdenFall.Core;
using NUnit.Framework;

namespace EdenFall.Tests.EditMode
{
    /// <summary>
    /// 探索音效的純邏輯：腳步依距離累計步距、起步預累計、落地速度門檻。
    /// </summary>
    public class ExplorationAudioTests
    {
        [Test]
        public void Advance_BelowStride_NoStepAndAccumulates()
        {
            float acc = FootstepRules.Advance(0.5f, 0.5f, 1.6f, out bool step);
            Assert.IsFalse(step);
            Assert.AreEqual(1.0f, acc, 1e-5f);
        }

        [Test]
        public void Advance_ReachStride_StepsAndKeepsRemainder()
        {
            float acc = FootstepRules.Advance(1.5f, 0.3f, 1.6f, out bool step);
            Assert.IsTrue(step);
            Assert.AreEqual(0.2f, acc, 1e-5f);
        }

        [Test]
        public void Advance_HugeFrame_OnlyOneStepAndRemainderBelowStride()
        {
            float acc = FootstepRules.Advance(0f, 5f, 1.6f, out bool step);
            Assert.IsTrue(step);
            Assert.That(acc, Is.GreaterThanOrEqualTo(0f).And.LessThan(1.6f));
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        public void Advance_NonPositiveStride_NeverSteps(float stride)
        {
            float acc = FootstepRules.Advance(3f, 10f, stride, out bool step);
            Assert.IsFalse(step);
            Assert.AreEqual(3f, acc);
        }

        [Test]
        public void Advance_ZeroDistance_Unchanged()
        {
            float acc = FootstepRules.Advance(1.2f, 0f, 1.6f, out bool step);
            Assert.IsFalse(step);
            Assert.AreEqual(1.2f, acc);
        }

        [Test]
        public void Advance_SteadyWalk_StepRateMatchesStride()
        {
            // 5 m/s、60 fps 走 2 秒 = 10 公尺；步距 2 公尺、從 0 起算應剛好 5 步。
            float acc = 0f;
            int steps = 0;
            for (int i = 0; i < 120; i++)
            {
                acc = FootstepRules.Advance(acc, 5f / 60f, 2f, out bool step);
                if (step) steps++;
            }
            Assert.That(steps, Is.InRange(4, 5));
        }

        [TestCase(0.5f, 0.8f)]
        [TestCase(-1f, 0f)]
        [TestCase(2f, 1.6f)]
        public void StartValue_ClampsFraction(float fraction, float expected)
        {
            Assert.AreEqual(expected, FootstepRules.StartValue(1.6f, fraction), 1e-5f);
        }

        [Test]
        public void StartValue_NonPositiveStride_Zero()
        {
            Assert.AreEqual(0f, FootstepRules.StartValue(0f, 0.5f));
        }

        [Test]
        public void StartValue_FullFraction_FirstFrameOfMovementSteps()
        {
            // 靜止起步比例 1：一動就出第一步（蹭著走時每一小段移動都有腳步聲）。
            float acc = FootstepRules.StartValue(1.6f, 1f);
            acc = FootstepRules.Advance(acc, 5f / 60f, 1.6f, out bool step);
            Assert.IsTrue(step);
            Assert.Less(acc, 1.6f);
        }

        [TestCase(5.5f, 3f, true)]
        [TestCase(3f, 3f, true)]
        [TestCase(2.9f, 3f, false)]
        [TestCase(0f, 0f, false)]
        public void ShouldPlayLanding_UsesThreshold(float peak, float threshold, bool expected)
        {
            Assert.AreEqual(expected, FootstepRules.ShouldPlayLanding(peak, threshold));
        }
    }
}
