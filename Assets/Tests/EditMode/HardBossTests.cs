using System;
using EdenFall.Combat;
using NUnit.Framework;

namespace EdenFall.Tests.EditMode
{
    /// <summary>困難模式汽水怪 Boss：招式表可讀性、階段解鎖、反應與過壓門檻。</summary>
    public class HardBossTests
    {
        [Test]
        public void Moves_AreAllDefined_Readable_AndHaveOpenings()
        {
            float hitstun = new PlayerCombatTuning().hitstunDuration;
            DuelMove[] moves = BossDuelRules.CreateMoves();
            foreach (BossDuelMove id in Enum.GetValues(typeof(BossDuelMove)))
            {
                DuelMove move = moves[(int)id];
                Assert.IsNotNull(move, id.ToString());
                for (int i = 0; i < move.strikes.Length; i++)
                {
                    DuelStrike strike = move.strikes[i];
                    Assert.Greater(strike.startup, i > 0 ? hitstun : DuelMoveRunner.FlashLead, $"{id} 第 {i + 1} 下要來得及反應");
                    bool red = strike.kind == DuelStrikeKind.Dash || strike.kind == DuelStrikeKind.Ground;
                    Assert.AreEqual(red, strike.unblockable, $"{id}：衝撞與震波一定是紅光，其他都能格擋");
                    if (strike.kind == DuelStrikeKind.Projectile) Assert.IsNotEmpty(strike.angles, $"{id} 要有發射角度");
                }
                if (!move.feint) Assert.GreaterOrEqual(move.recovery, 0.6f, $"{id} 要有破綻");
            }
        }

        [Test]
        public void DoubleQuake_LeavesTimeToLandAndJumpAgain()
        {
            // 跳高 2.5m、重力 9.81：滯空約 1.43 秒。
            const float airTime = 1.43f;
            DuelStrike[] quakes = BossDuelRules.CreateMoves()[(int)BossDuelMove.DoubleQuake].strikes;
            float gap = quakes[0].active + quakes[1].startup;
            Assert.Greater(gap + quakes[0].startup, airTime + 0.3f, "看到第一次預警就跳，落地後還來得及再跳");
        }

        [Test]
        public void Weights_UnlockByPhase_AndPreferLeavingReadyValve()
        {
            var one = new BossDuelContext { Distance = 4f };
            Assert.AreEqual(0f, BossDuelRules.Weight(BossDuelMove.Flurry, one));
            Assert.AreEqual(0f, BossDuelRules.Weight(BossDuelMove.BubbleBurst, one));
            BossDuelContext two = one;
            two.PhaseTwo = true;
            Assert.Greater(BossDuelRules.Weight(BossDuelMove.Flurry, two), 0f);
            Assert.AreEqual(0f, BossDuelRules.Weight(BossDuelMove.DoubleQuake, two), "殘血才有連續震波");
            two.Overpressured = true;
            Assert.Greater(BossDuelRules.Weight(BossDuelMove.DoubleQuake, two), 0f);

            BossDuelContext valve = one;
            valve.NearReadyValve = true;
            Assert.Greater(BossDuelRules.Weight(BossDuelMove.Charge, valve), BossDuelRules.Weight(BossDuelMove.Charge, one));
            Assert.AreEqual(BossDuelRules.Weight(BossDuelMove.Slam, one), BossDuelRules.Weight(BossDuelMove.Slam, valve));
        }

        [Test]
        public void React_PunishesHabits_AndFearsWaterOnlyWhenWet()
        {
            var c = new BossDuelContext { Distance = 2f, EvadeReady = true };
            Assert.AreEqual(BossReaction.HopSlam, BossDuelRules.React(PlayerIntent.Healing, c, 0f));
            Assert.AreEqual(BossReaction.Charge, BossDuelRules.React(PlayerIntent.Turtling, c, 0f));
            Assert.AreEqual(BossReaction.EvadeBehind, BossDuelRules.React(PlayerIntent.Charging, c, 0f));
            Assert.AreEqual(BossReaction.BackSwipe, BossDuelRules.React(PlayerIntent.Attacking, c, 0.4f), "乾燥時不怕，直接反打");
            c.Wet = true;
            Assert.AreEqual(BossReaction.EvadeBack, BossDuelRules.React(PlayerIntent.Attacking, c, 0.4f), "淋濕時會滑開");
            Assert.AreEqual(BossReaction.None, BossDuelRules.React(PlayerIntent.Attacking, c, 0.99f), "保留失誤空間");
        }

        [Test]
        public void Overpressure_TriggersAt25PercentHp()
        {
            Assert.IsFalse(HardBossRules.IsOverpressureHp(false, 75, 300));
            Assert.IsFalse(HardBossRules.IsOverpressureHp(true, 76, 300));
            Assert.IsTrue(HardBossRules.IsOverpressureHp(true, 75, 300));
            Assert.IsFalse(HardBossRules.IsOverpressureHp(true, 0, 300));
        }
    }
}
