using EdenFall.Combat;
using EdenFall.Core;
using NUnit.Framework;

namespace EdenFall.Tests.EditMode
{
    /// <summary>
    /// 水閥門與汽水怪 Boss 的純邏輯（docs/02 §4.3、§5.1）：淋濕計時、閥門冷卻、雙閥門無法永控、
    /// Boss 轉階段、招式選擇與 Boss 傷害檢算。
    /// </summary>
    public class BossValveTests
    {
        private const float WetDuration = 8f;
        private const float ValveCooldownSeconds = 20f; // 2026-12-05 由 15 調為 20（15 時雙閥門可永控）

        // ---- 淋濕 ----

        [Test]
        public void Wet_Apply_SetsDurationAndMultipliers()
        {
            var wet = new WetStatus(0.75f, 0.75f);
            Assert.IsFalse(wet.IsWet);
            Assert.AreEqual(1f, wet.MoveSpeedMultiplier);
            Assert.AreEqual(1f, wet.StartupTimeScale);

            Assert.IsTrue(wet.Apply(WetDuration));
            Assert.IsTrue(wet.IsWet);
            Assert.AreEqual(WetDuration, wet.Remaining, 1e-4f);
            Assert.AreEqual(0.75f, wet.MoveSpeedMultiplier, 1e-4f, "移速降低 25%");
            Assert.AreEqual(0.6f / 0.75f, 0.6f * wet.StartupTimeScale, 1e-4f, "前搖動畫速率 ×0.75 → 0.6s 前搖變 0.8s");
        }

        [Test]
        public void Wet_Retrigger_ResetsWithoutStacking()
        {
            var wet = new WetStatus(0.75f, 0.75f);
            wet.Apply(WetDuration);
            wet.Tick(5f);
            Assert.AreEqual(3f, wet.Remaining, 1e-4f);
            Assert.IsFalse(wet.Apply(WetDuration), "重觸發不是「開始淋濕」");
            Assert.AreEqual(WetDuration, wet.Remaining, 1e-4f, "重置為 8s，不是 3 + 8");
        }

        [Test]
        public void Wet_TickToZero_DriesOnceAndRestoresMultipliers()
        {
            var wet = new WetStatus(0.75f, 0.75f);
            wet.Apply(WetDuration);
            int driedCount = 0;
            for (int i = 0; i < 100; i++)
            {
                if (wet.Tick(0.1f)) driedCount++;
            }
            Assert.AreEqual(1, driedCount);
            Assert.IsFalse(wet.IsWet);
            Assert.AreEqual(1f, wet.MoveSpeedMultiplier);
            Assert.AreEqual(1f, wet.StartupTimeScale);
        }

        [Test]
        public void Wet_Clear_RemovesImmediately()
        {
            var wet = new WetStatus(0.75f, 0.75f);
            Assert.IsFalse(wet.Clear(), "乾燥時清除回傳 false");
            wet.Apply(WetDuration);
            Assert.IsTrue(wet.Clear());
            Assert.IsFalse(wet.IsWet);
        }

        // ---- 閥門冷卻 ----

        [Test]
        public void Valve_TriggerThenCooldown()
        {
            var valve = new ValveCooldown(ValveCooldownSeconds);
            Assert.IsTrue(valve.IsReady);
            Assert.IsTrue(valve.TryTrigger());
            Assert.IsFalse(valve.TryTrigger(), "冷卻中再打無效");
            Assert.IsFalse(valve.Tick(19.9f));
            Assert.IsFalse(valve.IsReady);
            Assert.IsTrue(valve.Tick(0.2f), "冷卻完畢的那次 Tick 回傳 true");
            Assert.IsTrue(valve.IsReady);
            Assert.IsTrue(valve.TryTrigger());
        }

        [Test]
        public void Coverage_TwoValves_Cooldown20_CannotPermaWet()
        {
            Assert.IsFalse(ValveCoverage.AllowsPermanentWet(2, ValveCooldownSeconds, WetDuration));
            Assert.AreEqual(0.8f, ValveCoverage.MaxWetFraction(2, ValveCooldownSeconds, WetDuration), 1e-4f);
        }

        [Test]
        public void Coverage_TwoValves_Cooldown15_WouldPermaWet()
        {
            // 原 docs 數值（15s / 8s）的漏洞：完美輪流每 15s 可製造 16s 淋濕。
            Assert.IsTrue(ValveCoverage.AllowsPermanentWet(2, 15f, WetDuration));
        }

        [TestCase(false, TestName = "雙閥門_等乾了才敲_仍有乾燥窗口")]
        [TestCase(true, TestName = "雙閥門_一冷卻完就敲_仍有乾燥窗口")]
        public void Simulation_TwoValvesAlternating_HasDryWetRhythm(bool hitWheneverReady)
        {
            var valves = new[] { new ValveCooldown(ValveCooldownSeconds), new ValveCooldown(ValveCooldownSeconds) };
            var wet = new WetStatus(0.75f, 0.75f);
            const float dt = 0.05f;
            const int steps = 2400; // 120 秒
            int drySteps = 0;
            int dryToWet = 0;
            bool wasWet = false;

            for (int i = 0; i < steps; i++)
            {
                bool wantSplash = hitWheneverReady || !wet.IsWet;
                if (wantSplash)
                {
                    foreach (ValveCooldown valve in valves)
                    {
                        if (valve.TryTrigger())
                        {
                            wet.Apply(WetDuration);
                            break;
                        }
                    }
                }
                if (wet.IsWet && !wasWet) dryToWet++;
                wasWet = wet.IsWet;
                if (!wet.IsWet) drySteps++;

                wet.Tick(dt);
                foreach (ValveCooldown valve in valves) valve.Tick(dt);
            }

            float dryFraction = (float)drySteps / steps;
            Assert.GreaterOrEqual(dryFraction, 0.15f, $"乾燥比例 {dryFraction:P0} 太低，接近永控");
            Assert.GreaterOrEqual(dryToWet, 4, "120 秒內應有多次乾→濕交替");
        }

        // ---- Boss 階段 ----

        [Test]
        public void Phase_AboveThreshold_StaysPhaseOne()
        {
            var tracker = new BossPhaseTracker(150, 1.5f, 0.8f);
            Assert.IsFalse(tracker.NotifyHp(300));
            Assert.IsFalse(tracker.NotifyHp(151));
            Assert.AreEqual(BossPhase.One, tracker.Phase);
            Assert.AreEqual(1f, tracker.IntervalMultiplier);
            Assert.IsFalse(tracker.IsPhaseTwoMoveset);
        }

        [Test]
        public void Phase_AtThreshold_RoarsThenPhaseTwo()
        {
            var tracker = new BossPhaseTracker(150, 1.5f, 0.8f);
            Assert.IsTrue(tracker.NotifyHp(150), "HP ≤ 150 轉階段");
            Assert.AreEqual(BossPhase.Roar, tracker.Phase);
            Assert.IsFalse(tracker.NotifyHp(120), "只轉一次");
            Assert.IsFalse(tracker.Tick(1.4f));
            Assert.AreEqual(BossPhase.Roar, tracker.Phase, "咆哮 1.5s 未滿");
            Assert.IsTrue(tracker.Tick(0.1f));
            Assert.AreEqual(BossPhase.Two, tracker.Phase);
            Assert.AreEqual(0.8f, tracker.IntervalMultiplier, 1e-4f, "第二階段出招間隔縮短 20%");
            Assert.IsTrue(tracker.IsPhaseTwoMoveset);
        }

        [Test]
        public void Phase_BigHitAcrossThreshold_Roars()
        {
            var tracker = new BossPhaseTracker(150, 1.5f, 0.8f);
            Assert.IsTrue(tracker.NotifyHp(100));
            Assert.AreEqual(BossPhase.Roar, tracker.Phase);
        }

        [Test]
        public void Phase_KilledOutright_DoesNotRoar()
        {
            var tracker = new BossPhaseTracker(150, 1.5f, 0.8f);
            Assert.IsFalse(tracker.NotifyHp(0));
            Assert.AreEqual(BossPhase.One, tracker.Phase);
        }

        // ---- 招式選擇 ----

        private static BossMoveContext Ctx(float distance, bool phaseTwo, bool spit = true, bool charge = true, bool bubble = true, int normalSinceRed = 0)
        {
            return new BossMoveContext
            {
                Distance = distance,
                PhaseTwo = phaseTwo,
                SlamRange = 1.8f,
                SpitMaxRange = 9f,
                ChargeMinRange = 3f,
                ChargeMaxRange = 9f,
                BubbleMaxRange = 8f,
                SpitReady = spit,
                ChargeReady = charge,
                BubbleReady = bubble,
                NormalMovesSinceRed = normalSinceRed,
                NormalMovesBeforeRed = 3,
            };
        }

        [Test]
        public void Move_Close_Slam()
        {
            Assert.AreEqual(BossMove.Slam, BossMoveSelector.Choose(Ctx(1.2f, false)));
            Assert.AreEqual(BossMove.Slam, BossMoveSelector.Choose(Ctx(1.2f, true)), "第二階段近身仍拍擊");
        }

        [Test]
        public void Move_MidRange_ChargeWhenReady_ElseSpit()
        {
            Assert.AreEqual(BossMove.Charge, BossMoveSelector.Choose(Ctx(5f, false)));
            Assert.AreEqual(BossMove.Spit, BossMoveSelector.Choose(Ctx(5f, false, charge: false)));
        }

        [Test]
        public void Move_TooFar_Approach()
        {
            Assert.AreEqual(BossMove.None, BossMoveSelector.Choose(Ctx(12f, false)));
            Assert.AreEqual(BossMove.None, BossMoveSelector.Choose(Ctx(5f, false, spit: false, charge: false)));
        }

        [Test]
        public void Move_PhaseOne_NeverBubbleBurst()
        {
            for (float d = 0.5f; d < 12f; d += 0.5f)
            {
                for (int n = 0; n <= 4; n++)
                {
                    Assert.AreNotEqual(BossMove.BubbleBurst, BossMoveSelector.Choose(Ctx(d, false, normalSinceRed: n)), $"距離 {d}、一般招 {n}");
                }
            }
        }

        [Test]
        public void Move_PhaseTwo_BubbleBurstAtMidRange()
        {
            Assert.AreEqual(BossMove.BubbleBurst, BossMoveSelector.Choose(Ctx(5f, true)));
            Assert.AreEqual(BossMove.Charge, BossMoveSelector.Choose(Ctx(5f, true, bubble: false)));
        }

        [Test]
        public void Move_NormalMovesQuota_ForcesRedEvenWhenClose()
        {
            Assert.AreEqual(BossMove.Charge, BossMoveSelector.Choose(Ctx(1.2f, false, normalSinceRed: 3)));
            Assert.AreEqual(BossMove.BubbleBurst, BossMoveSelector.Choose(Ctx(1.2f, true, normalSinceRed: 3)));
            Assert.AreEqual(BossMove.Slam, BossMoveSelector.Choose(Ctx(1.2f, true, charge: false, bubble: false, normalSinceRed: 3)), "紅光招都在冷卻就照常拍擊");
        }

        [Test]
        public void Move_RedClassification()
        {
            Assert.IsTrue(BossMoveSelector.IsRed(BossMove.Charge));
            Assert.IsTrue(BossMoveSelector.IsRed(BossMove.BubbleBurst));
            Assert.IsFalse(BossMoveSelector.IsRed(BossMove.Slam));
            Assert.IsFalse(BossMoveSelector.IsRed(BossMove.Spit));
        }

        // ---- Boss 傷害檢算（docs/02 §4.3；招式打玩家的檢算在 Phase3EnemyTests） ----

        [TestCase(false, 6, TestName = "反彈噴吐打Boss_未淋濕6")]
        [TestCase(true, 12, TestName = "反彈噴吐打Boss_淋濕12")]
        public void ReflectedSpit_HitsBoss(bool wet, int expected)
        {
            int spitAttack = CombatDamageCalculator.MoveAttack(22, 0.8f);
            Assert.AreEqual(18, spitAttack);
            int def = CombatDamageCalculator.EffectiveDefense(12, false, wet);
            Assert.AreEqual(expected, CombatDamageCalculator.PlayerAttackDamage(spitAttack, def, false));
        }

        [TestCase(3, 10, TestName = "Boss拍擊普通格擋_初始玩家10")]
        [TestCase(6, 8, TestName = "Boss拍擊普通格擋_滿裝8")]
        public void BossSlam_NormalBlock(int playerDef, int expected)
        {
            int attack = CombatDamageCalculator.MoveAttack(22, 1.0f);
            Assert.AreEqual(expected, CombatDamageCalculator.EnemyAttackDamage(attack, playerDef, GuardResult.NormalBlock, 0.5f));
        }

        [TestCase(15, TestName = "初始Atk15_乾燥刀數是淋濕的3倍")]
        [TestCase(18, TestName = "滿裝Atk18_乾燥刀數是淋濕的2倍")]
        public void Boss_WetMatters_EvenWithFullGear(int playerAttack)
        {
            const int bossHp = 300;
            int dry = CombatDamageCalculator.PlayerAttackDamage(playerAttack, CombatDamageCalculator.EffectiveDefense(12, false, false), false);
            int wet = CombatDamageCalculator.PlayerAttackDamage(playerAttack, CombatDamageCalculator.EffectiveDefense(12, false, true), false);
            int dryHits = (bossHp + dry - 1) / dry;
            int wetHits = (bossHp + wet - 1) / wet;
            Assert.GreaterOrEqual(dryHits, 50, "乾燥時明顯刮痧（≥ 50 刀）");
            Assert.GreaterOrEqual(dryHits, wetHits * 2, "淋濕至少讓擊殺刀數減半");
        }

        [Test]
        public void Boss_HeavyHitFromBehind_NoBreakNoStun()
        {
            HeavyHitResolution r = CombatDamageCalculator.ResolveHeavyHit(EnemyTier.Boss, true, false, false, 2f);
            Assert.IsFalse(r.BreaksArmor);
            Assert.AreEqual(0f, r.StunDuration);
            Assert.AreEqual(6, CombatDamageCalculator.EffectiveDefense(12, false, true), "只能靠淋濕使有效護甲減半");
        }
    }
}
