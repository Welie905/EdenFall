using EdenFall.Combat;
using EdenFall.Core;
using NUnit.Framework;

namespace EdenFall.Tests.EditMode
{
    /// <summary>
    /// CombatDamageCalculator：docs/02 §4 的所有檢算值（含破甲、繞背、淋濕、敵人打玩家與普通格擋取整）。
    /// </summary>
    public class CombatDamageCalculatorTests
    {
        private const float BlockMultiplier = 0.5f;

        // ---- 玩家打敵人（§4.3 檢算表） ----

        [TestCase(15, 2, false, 13, TestName = "普通小怪_初始玩家每刀13")]
        [TestCase(18, 2, false, 16, TestName = "普通小怪_攻擊裝後每刀16")]
        [TestCase(15, 10, false, 5, TestName = "精英_初始正面未破甲5")]
        [TestCase(18, 10, false, 8, TestName = "精英_滿裝正面8")]
        [TestCase(15, 8, false, 7, TestName = "組長_初始正面每刀7")]
        [TestCase(15, 8, true, 14, TestName = "組長_初始正面蓄力14")]
        [TestCase(15, 12, false, 3, TestName = "Boss_未淋濕每刀3")]
        [TestCase(18, 12, false, 6, TestName = "Boss_攻擊裝未淋濕每刀6")]
        public void PlayerAttack_MatchesBalanceTable(int atk, int def, bool heavy, int expected)
        {
            int effective = CombatDamageCalculator.EffectiveDefense(def, false, false);
            Assert.AreEqual(expected, CombatDamageCalculator.PlayerAttackDamage(atk, effective, heavy));
        }

        [TestCase(15, 10, false, 15, TestName = "精英_破甲後15")]
        [TestCase(18, 10, false, 18, TestName = "精英_滿裝破甲後18")]
        [TestCase(15, 8, false, 15, TestName = "組長_破甲後每刀15")]
        [TestCase(15, 8, true, 30, TestName = "組長_破甲後蓄力30")]
        public void PlayerAttack_ArmorBroken_DefenseIsZero(int atk, int def, bool heavy, int expected)
        {
            int effective = CombatDamageCalculator.EffectiveDefense(def, true, false);
            Assert.AreEqual(0, effective);
            Assert.AreEqual(expected, CombatDamageCalculator.PlayerAttackDamage(atk, effective, heavy));
        }

        [TestCase(15, false, 9, TestName = "Boss淋濕_初始每刀9")]
        [TestCase(15, true, 18, TestName = "Boss淋濕_初始蓄力18")]
        [TestCase(18, false, 12, TestName = "Boss淋濕_攻擊裝每刀12")]
        [TestCase(18, true, 24, TestName = "Boss淋濕_攻擊裝蓄力24")]
        public void PlayerAttack_WetBoss_DefenseHalved(int atk, bool heavy, int expected)
        {
            int effective = CombatDamageCalculator.EffectiveDefense(12, false, true);
            Assert.AreEqual(6, effective);
            Assert.AreEqual(expected, CombatDamageCalculator.PlayerAttackDamage(atk, effective, heavy));
        }

        [Test]
        public void PlayerAttack_MinimumIsOne_HeavyDoublesAfterArmor()
        {
            Assert.AreEqual(1, CombatDamageCalculator.PlayerAttackDamage(5, 20, false));
            Assert.AreEqual(2, CombatDamageCalculator.PlayerAttackDamage(5, 20, true));
        }

        // ---- 敵人打玩家（§4.1 檢算） ----

        [TestCase(12, 3, 9, TestName = "小怪打初始玩家9")]
        [TestCase(12, 6, 6, TestName = "小怪打滿裝玩家6")]
        [TestCase(18, 3, 15, TestName = "精英打初始玩家15")]
        [TestCase(18, 6, 12, TestName = "精英打滿裝玩家12")]
        [TestCase(22, 3, 19, TestName = "Boss打初始玩家19")]
        [TestCase(22, 6, 16, TestName = "Boss打滿裝玩家16")]
        [TestCase(14, 3, 11, TestName = "組長打初始玩家11")]
        public void EnemyAttack_Unguarded(int enemyAtk, int playerDef, int expected)
        {
            Assert.AreEqual(expected, CombatDamageCalculator.EnemyAttackDamage(enemyAtk, playerDef, GuardResult.None, BlockMultiplier));
        }

        [TestCase(12, 3, 5, TestName = "普通格擋_9乘0.5四捨五入為5")]
        [TestCase(12, 6, 3, TestName = "普通格擋_6乘0.5為3")]
        [TestCase(18, 3, 8, TestName = "普通格擋_15乘0.5四捨五入為8")]
        [TestCase(14, 3, 6, TestName = "普通格擋_11乘0.5四捨五入為6")]
        [TestCase(4, 3, 1, TestName = "普通格擋_至少1")]
        public void EnemyAttack_NormalBlock_RoundsHalfUpAtLeastOne(int enemyAtk, int playerDef, int expected)
        {
            Assert.AreEqual(expected, CombatDamageCalculator.EnemyAttackDamage(enemyAtk, playerDef, GuardResult.NormalBlock, BlockMultiplier));
        }

        [Test]
        public void EnemyAttack_PerfectBlock_IsZero()
        {
            Assert.AreEqual(0, CombatDamageCalculator.EnemyAttackDamage(22, 3, GuardResult.PerfectBlock, BlockMultiplier));
        }

        // ---- 繞背與破甲（§4.2） ----

        [TestCase(-1f, 0f, 1, true, TestName = "目標朝右_攻擊者在左_為背後")]
        [TestCase(1f, 0f, 1, false, TestName = "目標朝右_攻擊者在右_為正面")]
        [TestCase(1f, 0f, -1, true, TestName = "目標朝左_攻擊者在右_為背後")]
        [TestCase(-1f, 0f, -1, false, TestName = "目標朝左_攻擊者在左_為正面")]
        public void IsBehind_ComparesOffsetWithFacing(float attackerX, float targetX, int facing, bool expected)
        {
            Assert.AreEqual(expected, CombatDamageCalculator.IsBehind(attackerX, targetX, facing));
        }

        [Test]
        public void HeavyHit_Normal_BreaksFromEitherSide()
        {
            HeavyHitResolution front = CombatDamageCalculator.ResolveHeavyHit(EnemyTier.Normal, false, false, false, 2f);
            HeavyHitResolution back = CombatDamageCalculator.ResolveHeavyHit(EnemyTier.Normal, true, false, false, 2f);
            Assert.IsTrue(front.BreaksArmor);
            Assert.AreEqual(2f, front.StunDuration);
            Assert.IsTrue(back.BreaksArmor);
        }

        [Test]
        public void HeavyHit_EliteShieldFront_Blocked_BackBreaks()
        {
            HeavyHitResolution front = CombatDamageCalculator.ResolveHeavyHit(EnemyTier.Elite, false, true, false, 1f);
            Assert.IsTrue(front.BlockedByShield);
            Assert.IsFalse(front.BreaksArmor);
            Assert.AreEqual(0f, front.StunDuration);

            HeavyHitResolution back = CombatDamageCalculator.ResolveHeavyHit(EnemyTier.Elite, true, true, false, 1f);
            Assert.IsTrue(back.BreaksArmor);
            Assert.AreEqual(1f, back.StunDuration);
        }

        [Test]
        public void HeavyHit_Boss_ImmuneToBreakAndStun()
        {
            HeavyHitResolution back = CombatDamageCalculator.ResolveHeavyHit(EnemyTier.Boss, true, false, false, 2f);
            Assert.IsFalse(back.BreaksArmor);
            Assert.AreEqual(0f, back.StunDuration);
        }

        [Test]
        public void HeavyHit_AlreadyBroken_NoFurtherStun()
        {
            HeavyHitResolution again = CombatDamageCalculator.ResolveHeavyHit(EnemyTier.Normal, false, false, true, 2f);
            Assert.IsFalse(again.BreaksArmor);
            Assert.AreEqual(0f, again.StunDuration);
        }
    }
}
