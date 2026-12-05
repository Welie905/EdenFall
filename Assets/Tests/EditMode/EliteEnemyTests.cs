using EdenFall.Combat;
using EdenFall.Core;
using NUnit.Framework;

namespace EdenFall.Tests.EditMode
{
    /// <summary>
    /// 精英純邏輯（docs/02 §4.2、§4.3）：轉身延遲、舉盾／收盾空檔、繞背判定與破甲、招式選擇、組長傷害檢算。
    /// </summary>
    public class EliteEnemyTests
    {
        private const float Dt = 0.1f;

        // ---- 轉身延遲 ----

        [Test]
        public void Turn_TargetInFront_NeverTurns()
        {
            var t = new EliteTurnTracker(1f, 0.1f, 1);
            for (int i = 0; i < 30; i++) Assert.IsFalse(t.Tick(Dt, 2f));
            Assert.AreEqual(1, t.Facing);
            Assert.IsFalse(t.IsTurning);
        }

        [Test]
        public void Turn_TargetBehind_TurnsOnlyAfterDelay()
        {
            var t = new EliteTurnTracker(1f, 0.1f, 1);
            for (int i = 0; i < 9; i++)
            {
                Assert.IsFalse(t.Tick(Dt, -2f), $"第 {i + 1} 幀不應轉身");
                Assert.AreEqual(1, t.Facing);
                Assert.IsTrue(t.IsTurning);
            }
            Assert.IsTrue(t.Tick(Dt, -2f), "滿 1.0 秒時轉身");
            Assert.AreEqual(-1, t.Facing);
            Assert.IsFalse(t.IsTurning);
        }

        [Test]
        public void Turn_TargetReturnsToFront_ResetsTimer()
        {
            var t = new EliteTurnTracker(1f, 0.1f, 1);
            for (int i = 0; i < 8; i++) t.Tick(Dt, -2f);
            t.Tick(Dt, 2f); // 回到正面
            Assert.IsFalse(t.IsTurning);
            for (int i = 0; i < 9; i++) Assert.IsFalse(t.Tick(Dt, -2f), "重新計時，未滿 1.0 秒不轉身");
            Assert.IsTrue(t.Tick(Dt, -2f));
        }

        [Test]
        public void Turn_InsideDeadZone_KeepsFacing()
        {
            var t = new EliteTurnTracker(0.2f, 0.3f, -1);
            for (int i = 0; i < 10; i++) Assert.IsFalse(t.Tick(Dt, 0.25f));
            Assert.AreEqual(-1, t.Facing);
        }

        [Test]
        public void Turn_ZeroDelay_TurnsImmediately()
        {
            var t = new EliteTurnTracker(0f, 0.1f, 1);
            Assert.IsTrue(t.Tick(Dt, -1f));
            Assert.AreEqual(-1, t.Facing);
        }

        [Test]
        public void Turn_SnapTo_OverridesAndClearsPending()
        {
            var t = new EliteTurnTracker(1f, 0.1f, 1);
            t.Tick(0.5f, -2f);
            t.SnapTo(-1);
            Assert.AreEqual(-1, t.Facing);
            Assert.IsFalse(t.IsTurning);
            Assert.AreEqual(0f, t.TurnProgress01);
        }

        // ---- 舉盾 ----

        [Test]
        public void Shield_RaisedByDefault()
        {
            Assert.IsTrue(new EliteShieldLogic(0.4f).Raised);
        }

        [Test]
        public void Shield_LoweredDuringAttack_RaisedAfterDelay()
        {
            var s = new EliteShieldLogic(0.4f);
            s.BeginAttack();
            s.Tick(1f, false);
            Assert.IsFalse(s.Raised, "出招中收盾");
            s.EndAttack();
            s.Tick(0.3f, false);
            Assert.IsFalse(s.Raised, "收盾空檔內");
            s.Tick(0.1f, false);
            Assert.IsTrue(s.Raised, "滿 0.4 秒重新舉盾");
        }

        [Test]
        public void Shield_LoweredWhileStunned_RaisedAfterDelay()
        {
            var s = new EliteShieldLogic(0.4f);
            s.Tick(Dt, true);
            Assert.IsFalse(s.Raised);
            s.Tick(0.3f, false);
            Assert.IsFalse(s.Raised);
            s.Tick(0.1f, false);
            Assert.IsTrue(s.Raised);
        }

        [Test]
        public void Shield_Broken_NeverRaisedAgain()
        {
            var s = new EliteShieldLogic(0.4f);
            s.Break();
            for (int i = 0; i < 20; i++) s.Tick(Dt, false);
            Assert.IsFalse(s.Raised);
        }

        [Test]
        public void Shield_EndAttackWithoutBegin_DoesNotDropShield()
        {
            var s = new EliteShieldLogic(0.4f);
            s.EndAttack();
            Assert.IsTrue(s.Raised);
        }

        // ---- 繞背判定＋破甲（轉身延遲 → 命中幀判定 → ResolveHeavyHit） ----

        [Test]
        public void Backstab_DuringTurnDelay_BreaksArmorAndStuns1s()
        {
            // 精英在 x=0 面朝右，玩家閃到左邊（背後）蓄力；轉身延遲 1.0 秒內命中。
            var turn = new EliteTurnTracker(1f, 0.1f, 1);
            var shield = new EliteShieldLogic(0.4f);
            float playerX = -1f;
            for (int i = 0; i < 8; i++) { turn.Tick(Dt, playerX); shield.Tick(Dt, false); }

            Assert.AreEqual(1, turn.Facing, "尚未轉身");
            bool behind = CombatDamageCalculator.IsBehind(playerX, 0f, turn.Facing);
            HeavyHitResolution r = CombatDamageCalculator.ResolveHeavyHit(EnemyTier.Elite, behind, shield.Raised, false, 1f);
            Assert.IsTrue(behind);
            Assert.IsTrue(r.BreaksArmor);
            Assert.IsFalse(r.BlockedByShield);
            Assert.AreEqual(1f, r.StunDuration);
        }

        [Test]
        public void Backstab_AfterTurnCompleted_IsFrontAndBlocked()
        {
            var turn = new EliteTurnTracker(1f, 0.1f, 1);
            var shield = new EliteShieldLogic(0.4f);
            float playerX = -1f;
            for (int i = 0; i < 11; i++) { turn.Tick(Dt, playerX); shield.Tick(Dt, false); }

            Assert.AreEqual(-1, turn.Facing, "已轉身");
            bool behind = CombatDamageCalculator.IsBehind(playerX, 0f, turn.Facing);
            HeavyHitResolution r = CombatDamageCalculator.ResolveHeavyHit(EnemyTier.Elite, behind, shield.Raised, false, 1f);
            Assert.IsFalse(behind);
            Assert.IsTrue(r.BlockedByShield);
            Assert.IsFalse(r.BreaksArmor);
            Assert.AreEqual(0f, r.StunDuration);
        }

        [Test]
        public void FrontHeavy_ShieldRaised_BlockedNoStun()
        {
            var shield = new EliteShieldLogic(0.4f);
            bool behind = CombatDamageCalculator.IsBehind(1f, 0f, 1);
            HeavyHitResolution r = CombatDamageCalculator.ResolveHeavyHit(EnemyTier.Elite, behind, shield.Raised, false, 1f);
            Assert.IsTrue(r.BlockedByShield);
            Assert.IsFalse(r.BreaksArmor);
        }

        [Test]
        public void FrontHeavy_DuringShieldGap_BreaksArmor()
        {
            var shield = new EliteShieldLogic(0.4f);
            shield.BeginAttack();
            shield.EndAttack();
            shield.Tick(0.2f, false);
            HeavyHitResolution r = CombatDamageCalculator.ResolveHeavyHit(EnemyTier.Elite, false, shield.Raised, false, 1f);
            Assert.IsTrue(r.BreaksArmor, "收盾空檔正面蓄力也能破甲");
            Assert.AreEqual(1f, r.StunDuration);
        }

        // ---- 招式選擇 ----

        [TestCase(1.0f, true, 0, EliteMove.Slash, TestName = "近距離_斬擊")]
        [TestCase(2.5f, true, 0, EliteMove.Approach, TestName = "中距離未達衝刺距離_靠近")]
        [TestCase(4.0f, true, 0, EliteMove.RedDash, TestName = "遠距離冷卻好_紅光衝刺")]
        [TestCase(4.0f, false, 0, EliteMove.Approach, TestName = "遠距離冷卻中_靠近")]
        [TestCase(9.0f, true, 0, EliteMove.Approach, TestName = "超出衝刺範圍_靠近")]
        [TestCase(1.0f, true, 2, EliteMove.RedDash, TestName = "斬擊次數滿_近距離也衝刺")]
        [TestCase(1.0f, false, 2, EliteMove.Slash, TestName = "斬擊次數滿但冷卻中_斬擊")]
        public void MoveSelector_Chooses(float distance, bool dashReady, int slashesSinceDash, EliteMove expected)
        {
            EliteMove move = EliteMoveSelector.Choose(distance, 1.5f, 3.5f, 7f, dashReady, slashesSinceDash, 2);
            Assert.AreEqual(expected, move);
        }

        // ---- 反叛幫組長傷害檢算（docs/02 §4.3：HP 100 / Atk 14 / Def 8） ----

        [Test]
        public void RebelLeader_DamageTable()
        {
            const int leaderDef = 8;
            int front = CombatDamageCalculator.EffectiveDefense(leaderDef, false, false);
            int broken = CombatDamageCalculator.EffectiveDefense(leaderDef, true, false);
            Assert.AreEqual(7, CombatDamageCalculator.PlayerAttackDamage(15, front, false), "初始玩家正面每刀 7");
            Assert.AreEqual(14, CombatDamageCalculator.PlayerAttackDamage(15, front, true), "初始玩家正面蓄力 14");
            Assert.AreEqual(15, CombatDamageCalculator.PlayerAttackDamage(15, broken, false), "破甲後每刀 15");
            Assert.AreEqual(30, CombatDamageCalculator.PlayerAttackDamage(15, broken, true), "破甲後蓄力 30");

            int leaderHit = CombatDamageCalculator.MoveAttack(14, 1f);
            Assert.AreEqual(11, CombatDamageCalculator.EnemyAttackDamage(leaderHit, 3, GuardResult.None, 0.5f), "組長打初始玩家 11");
        }
    }
}
