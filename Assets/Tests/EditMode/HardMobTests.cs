using EdenFall.Combat;
using NUnit.Framework;

namespace EdenFall.Tests.EditMode
{
    /// <summary>
    /// 困難模式小怪：雙軌群戰調度（EnemyTurnScheduler）、三種小怪的招式表可讀性、反應與包夾。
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

        // ---- 近戰小怪 ----

        [Test]
        public void Moves_AreAllDefined_Readable_AndHaveOpenings()
        {
            float hitstun = new PlayerCombatTuning().hitstunDuration;
            foreach (DuelMove[] table in new[] { HardMeleeRules.CreateGruntMoves(), HardMeleeRules.CreateRatMoves(), HardRangedRules.CreateMoves() })
            {
                foreach (DuelMove move in table)
                {
                    Assert.IsNotNull(move);
                    for (int i = 0; i < move.strikes.Length; i++)
                    {
                        Assert.Greater(move.strikes[i].startup, i > 0 ? hitstun : DuelMoveRunner.FlashLead + 0.2f, $"{move.name} 第 {i + 1} 下要來得及反應");
                    }
                    if (!move.feint) Assert.GreaterOrEqual(move.recovery, 0.6f, $"{move.name} 要有破綻");
                }
            }
        }

        [Test]
        public void Melee_AdaptsToHabits_AndRatsNeverUseRed()
        {
            var fresh = new MobDuelContext { Distance = 1.5f, EvadeReady = true };
            MobDuelContext turtle = fresh;
            turtle.GuardHabit = 3f;
            Assert.Greater(HardMeleeRules.Weight(MobDuelMove.Shove, false, turtle), HardMeleeRules.Weight(MobDuelMove.Shove, false, fresh));
            Assert.AreEqual(0f, HardMeleeRules.Weight(MobDuelMove.Shove, true, turtle), "老鼠是練習戰，沒有紅光招");
            Assert.AreEqual(MobReaction.Shove, HardMeleeRules.React(PlayerIntent.Turtling, false, turtle, 0f));
            Assert.AreEqual(MobReaction.None, HardMeleeRules.React(PlayerIntent.Turtling, true, turtle, 0f));
        }

        [Test]
        public void Melee_ReactsToPlayer_ButLeavesRoomForMistakes()
        {
            var c = new MobDuelContext { Distance = 1.5f, EvadeReady = true };
            Assert.AreEqual(MobReaction.EvadeBack, HardMeleeRules.React(PlayerIntent.Attacking, false, c, 0f));
            Assert.AreEqual(MobReaction.EvadeBehind, HardMeleeRules.React(PlayerIntent.Charging, false, c, 0f));
            Assert.AreEqual(MobReaction.Twin, HardMeleeRules.React(PlayerIntent.Healing, false, c, 0f));
            c.Distance = 4f;
            Assert.AreEqual(MobReaction.Rush, HardMeleeRules.React(PlayerIntent.Attacking, false, c, 0f), "玩家在打隊友時從旁邊衝上來");
            Assert.AreEqual(MobReaction.Rush, HardMeleeRules.React(PlayerIntent.Healing, false, c, 0f));
            foreach (PlayerIntent intent in System.Enum.GetValues(typeof(PlayerIntent)))
            {
                Assert.AreEqual(MobReaction.None, HardMeleeRules.React(intent, false, c, 0.99f), $"{intent} 要保留失誤空間");
            }
        }

        [Test]
        public void Melee_FlanksOnlyWhenAllyHoldsThisSide()
        {
            Assert.AreEqual(-1f, HardMeleeRules.ComputeDesiredWaitSide(2f, true));
            Assert.AreEqual(1f, HardMeleeRules.ComputeDesiredWaitSide(2f, false));
        }

        // ---- 遠程小怪 ----

        [Test]
        public void Ranged_AssistOnlyFiresSingleShots()
        {
            var c = new MobDuelContext { Distance = 5f, Assisting = true };
            DuelMove[] moves = HardRangedRules.CreateMoves();
            foreach (RangedDuelMove id in System.Enum.GetValues(typeof(RangedDuelMove)))
            {
                if (HardRangedRules.Weight(id, c) > 0f) Assert.AreEqual(1, moves[(int)id].strikes.Length, $"{id}：掩護時只能單發");
            }
            c.Assisting = false;
            Assert.Greater(HardRangedRules.Weight(RangedDuelMove.Burst, c), 0f);
        }

        [Test]
        public void Ranged_EvadesWhenPressed_AndAimsUpAtJumpers()
        {
            var c = new MobDuelContext { Distance = 1.5f, EvadeReady = true };
            Assert.AreEqual(RangedReaction.EvadeBack, HardRangedRules.React(PlayerIntent.Attacking, c, 0f));
            Assert.AreEqual(RangedReaction.Shot, HardRangedRules.React(PlayerIntent.Healing, c, 0f));
            Assert.AreEqual(RangedReaction.None, HardRangedRules.React(PlayerIntent.Healing, c, 0.99f));
            Assert.AreEqual(0f, HardRangedRules.ComputeShotAngleDeg(0f, 0.85f, 14f));
            Assert.AreEqual(14f, HardRangedRules.ComputeShotAngleDeg(1.2f, 0.85f, 14f));
        }
    }
}
