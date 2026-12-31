using System;
using EdenFall.Combat;
using NUnit.Framework;

namespace EdenFall.Tests.EditMode
{
    /// <summary>困難模式戰鬥大腦的共用零件（架勢、閱讀玩家、選招、出招流程）與組長招式表。</summary>
    public class HardEliteTests
    {
        private const float Dt = 0.02f;

        [Test]
        public void Posture_BreaksWhenFull_AndRecoversAfterQuietTime()
        {
            var posture = new PostureMeter(100f, 1f, 10f);
            Assert.IsFalse(posture.Add(60f));
            posture.Tick(0.5f);
            Assert.AreEqual(0.6f, posture.Normalized, 1e-4f, "剛被打不回復");
            posture.Tick(1f);
            Assert.AreEqual(0.5f, posture.Normalized, 1e-4f, "安靜後每秒回復 10");
            Assert.IsTrue(posture.Add(50f), "滿了崩潰");
            Assert.AreEqual(0f, posture.Normalized, "崩潰後歸零");
        }

        [Test]
        public void Reader_NeedsReactionTime_AndReactsOncePerAction()
        {
            var reader = new PlayerReader(0.2f, 0.8f, 6f);
            Run(reader, PlayerCombatState.Healing, 0.1f);
            Assert.AreEqual(PlayerIntent.None, reader.Perceived, "還沒反應過來");
            Run(reader, PlayerCombatState.Healing, 0.2f);
            Assert.AreEqual(PlayerIntent.Healing, reader.Perceived);
            Run(reader, PlayerCombatState.Healing, 0.4f);
            Assert.AreEqual(1, reader.Serial, "同一次喝藥只算一次");
            Run(reader, PlayerCombatState.Healing, 1.5f);
            Assert.AreEqual(2, reader.Serial, "一直持續的動作會再反應");
        }

        [Test]
        public void Reader_TreatsMashingAsOneIntent_ButBlockingNeedsLonger()
        {
            var reader = new PlayerReader(0.2f, 0.8f, 6f);
            for (int i = 0; i < 4; i++)
            {
                Run(reader, PlayerCombatState.AttackStartup, 0.1f);
                Run(reader, PlayerCombatState.IdleMove, 0.04f);
            }
            Assert.AreEqual(PlayerIntent.Attacking, reader.Perceived, "兩刀之間的空檔不該讓敵人忘記你在連砍");

            Run(reader, PlayerCombatState.Blocking, 0.5f);
            Assert.AreEqual(PlayerIntent.None, reader.Perceived, "正常格擋不算龜縮");
            Run(reader, PlayerCombatState.Blocking, 0.4f);
            Assert.AreEqual(PlayerIntent.Turtling, reader.Perceived);
            Assert.Greater(reader.GuardHabit, 0.7f);
        }

        [Test]
        public void Picker_AvoidsRepeating_AndReturnsMinusOneWhenNothingFits()
        {
            var picker = new MovePicker(() => 0.5f);
            Assert.AreEqual(-1, picker.Pick(new[] { 0f, 0f }));
            picker.Note(0);
            Assert.AreEqual(1, picker.Pick(new[] { 1f, 1f }), "剛用過的招被降權");
        }

        [Test]
        public void Runner_FlashesBeforeEveryStrike_AndCutsShortAfterHit()
        {
            DuelMove twin = EliteDuelRules.CreateMoves()[(int)EliteDuelMove.Twin];
            Assert.AreEqual("Flash,Strike,NextStrike,Flash,Strike,Recover,Finished", Play(twin, false));
            Assert.AreEqual("Flash,Strike,Recover,Finished", Play(twin, true), "打中後不再接下一下");
        }

        [Test]
        public void Runner_HoldsFlashWhilePlayerDodges_ThenStrikesAfterFullWarning()
        {
            var runner = new DuelMoveRunner();
            runner.Begin(EliteDuelRules.CreateMoves()[(int)EliteDuelMove.Slash]);
            for (int i = 0; i < 100; i++) Assert.AreEqual(DuelSignal.None, runner.Tick(Dt, true), "玩家還在閃，先不出手");
            Assert.AreEqual(DuelSignal.Flash, runner.Tick(Dt));
            float warning = Dt; // 含出手那一幀
            while (runner.Tick(Dt) != DuelSignal.Strike) warning += Dt;
            Assert.GreaterOrEqual(warning, DuelMoveRunner.FlashLead - 2f * Dt, "落地後仍有完整預警");
        }

        [Test]
        public void Runner_FeintNeverStrikes()
        {
            Assert.AreEqual("Recover,Finished", Play(EliteDuelRules.CreateMoves()[(int)EliteDuelMove.Feint], false));
        }

        [Test]
        public void Moves_AreAllDefined_Readable_AndHaveOpenings()
        {
            float hitstun = new PlayerCombatTuning().hitstunDuration;
            DuelMove[] moves = EliteDuelRules.CreateMoves();
            foreach (EliteDuelMove id in Enum.GetValues(typeof(EliteDuelMove)))
            {
                DuelMove move = moves[(int)id];
                Assert.IsNotNull(move, id.ToString());
                for (int i = 0; i < move.strikes.Length; i++)
                {
                    Assert.Greater(move.strikes[i].startup, DuelMoveRunner.FlashLead, $"{id} 要有完整閃光");
                    if (i > 0) Assert.Greater(move.strikes[i].startup, hitstun, $"{id} 第 {i + 1} 下要來得及反應");
                }
                if (!move.feint) Assert.GreaterOrEqual(move.recovery, 0.6f, $"{id} 要有破綻");
            }
        }

        [Test]
        public void Rules_PunishEachHabit_AndLockEnragedMoves()
        {
            var calm = new EliteDuelContext { Distance = 1.5f, HasShield = true, EvadeReady = true, CounterReady = true };
            Assert.AreEqual(EliteReaction.Lunge, EliteDuelRules.React(PlayerIntent.Healing, calm, 0f));
            Assert.AreEqual(EliteReaction.GuardCrush, EliteDuelRules.React(PlayerIntent.Turtling, calm, 0f));
            Assert.AreEqual(EliteReaction.EvadeBehind, EliteDuelRules.React(PlayerIntent.Charging, calm, 0f));
            Assert.AreEqual(EliteReaction.Counter, EliteDuelRules.React(PlayerIntent.Attacking, calm, 0f));
            Assert.AreEqual(EliteReaction.None, EliteDuelRules.React(PlayerIntent.Attacking, calm, 0.99f), "保留失誤空間");

            Assert.AreEqual(0f, EliteDuelRules.Weight(EliteDuelMove.Flurry, calm));
            EliteDuelContext angry = calm;
            angry.Enraged = true;
            Assert.Greater(EliteDuelRules.Weight(EliteDuelMove.Flurry, angry), 0f);
            EliteDuelContext dodgy = calm;
            dodgy.DodgeHabit = 3f;
            Assert.Greater(EliteDuelRules.Weight(EliteDuelMove.DelayedSlash, dodgy), EliteDuelRules.Weight(EliteDuelMove.DelayedSlash, calm));
        }

        [Test]
        public void Player_CanParryAgainInCounterWindow_OnlyWhenAllowed()
        {
            foreach (bool allowed in new[] { false, true })
            {
                var brain = new PlayerCombatBrain(new PlayerCombatTuning(), () => false) { AllowChainParry = allowed };
                brain.Begin(false);
                brain.PressBlock();
                Assert.AreEqual(HitOutcome.Parried, brain.ReceiveHit(false));
                brain.ReleaseBlock();
                brain.PressBlock();
                Assert.AreEqual(allowed ? HitOutcome.Parried : HitOutcome.Hit, brain.ReceiveHit(false));
            }
        }

        private static void Run(PlayerReader reader, PlayerCombatState state, float seconds)
        {
            for (float t = 0f; t < seconds - 1e-4f; t += Dt) reader.Tick(Dt, state);
        }

        private static string Play(DuelMove move, bool hitsPlayer)
        {
            var runner = new DuelMoveRunner();
            runner.Begin(move);
            var signals = new System.Collections.Generic.List<string>();
            for (int i = 0; i < 500 && runner.Move != null; i++)
            {
                DuelSignal signal = runner.Tick(Dt);
                if (signal == DuelSignal.None) continue;
                signals.Add(signal.ToString());
                if (signal == DuelSignal.Strike && hitsPlayer) runner.CutShort();
            }
            return string.Join(",", signals);
        }
    }
}
