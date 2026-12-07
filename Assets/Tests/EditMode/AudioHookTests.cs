using EdenFall.Combat;
using EdenFall.Core;
using NUnit.Framework;

namespace EdenFall.Tests.EditMode
{
    /// <summary>
    /// 音效掛點的純邏輯：選音檔不連續重複、音高範圍、節流、搶聲道、截短淡出，以及敵人快照比對出的音效事件。
    /// </summary>
    public class AudioHookTests
    {
        // ---- 選音檔 ----

        [Test]
        public void PickClipIndex_NoClips_ReturnsMinusOne()
        {
            Assert.AreEqual(-1, SoundCueRules.PickClipIndex(0, -1, 0.5f));
        }

        [Test]
        public void PickClipIndex_SingleClip_AlwaysZero()
        {
            Assert.AreEqual(0, SoundCueRules.PickClipIndex(1, 0, 0.9f));
        }

        [TestCase(0f)]
        [TestCase(0.49f)]
        [TestCase(0.51f)]
        [TestCase(0.99f)]
        [TestCase(1f)]
        public void PickClipIndex_ManyClips_NeverRepeatsLast(float random01)
        {
            int index = SoundCueRules.PickClipIndex(3, 1, random01);
            Assert.AreNotEqual(1, index);
            Assert.That(index, Is.InRange(0, 2));
        }

        [Test]
        public void PickClipIndex_NoPrevious_StaysInRange()
        {
            Assert.That(SoundCueRules.PickClipIndex(3, -1, 0.99f), Is.InRange(0, 2));
            Assert.That(SoundCueRules.PickClipIndex(3, -1, 1f), Is.InRange(0, 2));
        }

        // ---- 音高 ----

        [Test]
        public void PickPitch_Midpoint()
        {
            Assert.AreEqual(1.0f, SoundCueRules.PickPitch(0.9f, 1.1f, 0.5f), 1e-4f);
        }

        [Test]
        public void PickPitch_SwappedRange_UsesLowerBound()
        {
            Assert.AreEqual(0.9f, SoundCueRules.PickPitch(1.1f, 0.9f, 0f), 1e-4f);
        }

        // ---- 節流 ----

        [Test]
        public void IsThrottled_WithinInterval_True()
        {
            Assert.IsTrue(SoundCueRules.IsThrottled(1.0f, 0.95f, 0.1f));
        }

        [Test]
        public void IsThrottled_AfterInterval_False()
        {
            Assert.IsFalse(SoundCueRules.IsThrottled(1.0f, 0.85f, 0.1f));
        }

        [Test]
        public void IsThrottled_ZeroInterval_False()
        {
            Assert.IsFalse(SoundCueRules.IsThrottled(1.0f, 0.99f, 0f));
        }

        [Test]
        public void IsThrottled_NeverPlayed_False()
        {
            Assert.IsFalse(SoundCueRules.IsThrottled(0f, float.NegativeInfinity, 0.1f));
        }

        // ---- 搶聲道 ----

        [Test]
        public void PickVoice_PrefersFreeVoice()
        {
            Assert.AreEqual(1, SoundCueRules.PickVoice(new[] { true, false, true }, new[] { 0f, 0f, 0f }));
        }

        [Test]
        public void PickVoice_AllBusy_StealsOldest()
        {
            Assert.AreEqual(1, SoundCueRules.PickVoice(new[] { true, true, true }, new[] { 3f, 1f, 2f }));
        }

        // ---- 敵人快照比對 ----

        private static EnemyHudStatus Status(int hp, bool armorBroken = false, bool isWet = false, EnemyTier tier = EnemyTier.Normal)
        {
            return new EnemyHudStatus(7, "Test", tier, hp, 10, armorBroken, isWet, isWet ? 8f : 0f);
        }

        [Test]
        public void EnemyDiff_FirstSnapshot_Silent()
        {
            Assert.AreEqual(EnemySoundEvent.None, EnemyStatusDiff.Compare(false, default, Status(10)));
        }

        [Test]
        public void EnemyDiff_HpDrops_Hurt()
        {
            Assert.AreEqual(EnemySoundEvent.Hurt, EnemyStatusDiff.Compare(true, Status(10), Status(7)));
        }

        [Test]
        public void EnemyDiff_Killed_DiedOnly()
        {
            Assert.AreEqual(EnemySoundEvent.Died, EnemyStatusDiff.Compare(true, Status(3), Status(0)));
        }

        [Test]
        public void EnemyDiff_ArmorBreakWithDamage_HurtAndArmorBroken()
        {
            Assert.AreEqual(EnemySoundEvent.Hurt | EnemySoundEvent.ArmorBroken,
                EnemyStatusDiff.Compare(true, Status(10), Status(5, armorBroken: true)));
        }

        [Test]
        public void EnemyDiff_StartsWet_WetStarted()
        {
            Assert.AreEqual(EnemySoundEvent.WetStarted, EnemyStatusDiff.Compare(true, Status(10), Status(10, isWet: true)));
        }

        [Test]
        public void EnemyDiff_WetReset_Silent()
        {
            Assert.AreEqual(EnemySoundEvent.None, EnemyStatusDiff.Compare(true, Status(10, isWet: true), Status(10, isWet: true)));
        }

        [Test]
        public void EnemyDiff_AlreadyDead_Silent()
        {
            Assert.AreEqual(EnemySoundEvent.None, EnemyStatusDiff.Compare(true, Status(0), Status(0)));
        }

        // ---- 截短與淡出 ----

        [Test]
        public void Envelope_NoMaxDuration_AlwaysFull()
        {
            Assert.AreEqual(1f, SoundCueRules.EnvelopeGain(5f, 0f, 0.1f));
            Assert.IsFalse(SoundCueRules.ShouldCutOff(5f, 0f));
        }

        [Test]
        public void Envelope_BeforeFade_Full_ThenLinearToZero()
        {
            Assert.AreEqual(1f, SoundCueRules.EnvelopeGain(0.2f, 0.4f, 0.1f), 1e-5f);
            Assert.AreEqual(0.5f, SoundCueRules.EnvelopeGain(0.35f, 0.4f, 0.1f), 1e-5f);
            Assert.AreEqual(0f, SoundCueRules.EnvelopeGain(0.4f, 0.4f, 0.1f), 1e-5f);
        }

        [Test]
        public void Envelope_FadeLongerThanMax_FadesFromStart()
        {
            Assert.AreEqual(0.5f, SoundCueRules.EnvelopeGain(0.1f, 0.2f, 1f), 1e-5f);
        }

        [Test]
        public void Envelope_ZeroFade_HardCut()
        {
            Assert.AreEqual(1f, SoundCueRules.EnvelopeGain(0.39f, 0.4f, 0f));
            Assert.IsTrue(SoundCueRules.ShouldCutOff(0.4f, 0.4f));
            Assert.IsFalse(SoundCueRules.ShouldCutOff(0.39f, 0.4f));
        }
    }
}
