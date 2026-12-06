using EdenFall.Combat;
using EdenFall.Core;
using NUnit.Framework;

namespace EdenFall.Tests.EditMode
{
    /// <summary>
    /// 頓幀的純邏輯：請求合併不疊加、unscaled 倒數、狀態切換時是否還原 timeScale，以及各打擊情況的時長挑選。
    /// </summary>
    public class HitStopTests
    {
        // ---- 合併 ----

        [Test]
        public void Merge_Idle_TakesNewRequest()
        {
            HitStopRules.Merge(0f, 1f, 0.1f, 0.05f, out float remaining, out float scale);
            Assert.AreEqual(0.1f, remaining, 1e-6f);
            Assert.AreEqual(0.05f, scale, 1e-6f);
        }

        [Test]
        public void Merge_Active_TakesLongerDurationNotSum()
        {
            HitStopRules.Merge(0.08f, 0.05f, 0.05f, 0.05f, out float remaining, out _);
            Assert.AreEqual(0.08f, remaining, 1e-6f);

            HitStopRules.Merge(0.03f, 0.05f, 0.12f, 0.05f, out remaining, out _);
            Assert.AreEqual(0.12f, remaining, 1e-6f);
        }

        [Test]
        public void Merge_Active_TakesLowerScale()
        {
            HitStopRules.Merge(0.05f, 0.2f, 0.01f, 0.05f, out _, out float scale);
            Assert.AreEqual(0.05f, scale, 1e-6f);

            HitStopRules.Merge(0.05f, 0.05f, 0.01f, 0.5f, out _, out scale);
            Assert.AreEqual(0.05f, scale, 1e-6f);
        }

        [TestCase(0f)]
        [TestCase(-0.1f)]
        public void Merge_NonPositiveDuration_Unchanged(float duration)
        {
            HitStopRules.Merge(0.04f, 0.1f, duration, 0f, out float remaining, out float scale);
            Assert.AreEqual(0.04f, remaining, 1e-6f);
            Assert.AreEqual(0.1f, scale, 1e-6f);
        }

        [TestCase(-1f, 0f)]
        [TestCase(2f, 1f)]
        public void Merge_ClampsScale(float requested, float expected)
        {
            HitStopRules.Merge(0f, 1f, 0.1f, requested, out _, out float scale);
            Assert.AreEqual(expected, scale, 1e-6f);
        }

        // ---- 倒數 ----

        [Test]
        public void Tick_CountsDownAndStopsAtZero()
        {
            Assert.AreEqual(0.05f, HitStopRules.Tick(0.1f, 0.05f), 1e-6f);
            Assert.AreEqual(0f, HitStopRules.Tick(0.03f, 0.05f));
        }

        [Test]
        public void Tick_NegativeDelta_TreatedAsZero()
        {
            Assert.AreEqual(0.1f, HitStopRules.Tick(0.1f, -1f), 1e-6f);
        }

        // ---- 狀態切換 ----

        [Test]
        public void StateChange_ToPaused_DoesNotRestore()
        {
            Assert.IsFalse(HitStopRules.ShouldRestoreOnStateChange(GameState.Paused));
        }

        [TestCase(GameState.Transitioning)]
        [TestCase(GameState.Exploration)]
        [TestCase(GameState.Combat)]
        [TestCase(GameState.Title)]
        public void StateChange_ToOthers_Restores(GameState to)
        {
            Assert.IsTrue(HitStopRules.ShouldRestoreOnStateChange(to));
        }

        // ---- 時長挑選 ----

        [Test]
        public void PlayerOutcome_MapsToConfiguredDurations()
        {
            HitStopDurations d = HitStopDurations.Default;
            Assert.AreEqual(d.parry, HitStopSelection.ForPlayerOutcome(HitOutcome.Parried, d));
            Assert.AreEqual(d.block, HitStopSelection.ForPlayerOutcome(HitOutcome.Blocked, d));
            Assert.AreEqual(d.playerHurt, HitStopSelection.ForPlayerOutcome(HitOutcome.Hit, d));
            Assert.AreEqual(0f, HitStopSelection.ForPlayerOutcome(HitOutcome.Ignored, d));
        }

        [Test]
        public void EnemyEvents_DeathWinsAndBossUsesBossDuration()
        {
            HitStopDurations d = HitStopDurations.Default;
            Assert.AreEqual(d.enemyDeath, HitStopSelection.ForEnemyEvents(EnemySoundEvent.Died, false, d));
            Assert.AreEqual(d.bossDeath, HitStopSelection.ForEnemyEvents(EnemySoundEvent.Died, true, d));
        }

        [Test]
        public void EnemyEvents_HurtAndArmorBreak_TakesLonger()
        {
            HitStopDurations d = HitStopDurations.Default;
            Assert.AreEqual(d.enemyHurt, HitStopSelection.ForEnemyEvents(EnemySoundEvent.Hurt, false, d));
            Assert.AreEqual(d.enemyArmorBreak,
                HitStopSelection.ForEnemyEvents(EnemySoundEvent.Hurt | EnemySoundEvent.ArmorBroken, false, d));
        }

        [Test]
        public void EnemyEvents_WetOnly_NoHitStop()
        {
            Assert.AreEqual(0f, HitStopSelection.ForEnemyEvents(EnemySoundEvent.WetStarted, false, HitStopDurations.Default));
        }

        [Test]
        public void Durations_ZeroOrNegative_NoHitStop()
        {
            var d = new HitStopDurations { parry = 0f, enemyHurt = -0.1f };
            Assert.AreEqual(0f, HitStopSelection.ForPlayerOutcome(HitOutcome.Parried, d));
            Assert.AreEqual(0f, HitStopSelection.ForEnemyEvents(EnemySoundEvent.Hurt, false, d));
        }
    }
}
