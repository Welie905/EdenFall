using EdenFall.Combat;
using NUnit.Framework;

namespace EdenFall.Tests.EditMode
{
    /// <summary>
    /// Phase 3 敵人相關純邏輯：招式倍率攻擊力（docs/02 §4.3）與 EnemyTurnScheduler 攻擊權調度（§5.2）。
    /// </summary>
    public class Phase3EnemyTests
    {
        // ---- 招式倍率（Boss 招式表與遠程小怪） ----

        [TestCase(22, 1.0f, 3, 19, TestName = "Boss拍擊_初始玩家19")]
        [TestCase(22, 1.0f, 6, 16, TestName = "Boss拍擊_滿裝16")]
        [TestCase(22, 0.8f, 3, 15, TestName = "Boss噴吐_初始玩家15")]
        [TestCase(22, 0.8f, 6, 12, TestName = "Boss噴吐_滿裝12")]
        [TestCase(22, 1.3f, 3, 26, TestName = "Boss衝撞_初始玩家26")]
        [TestCase(22, 1.3f, 6, 23, TestName = "Boss衝撞_滿裝23")]
        [TestCase(22, 1.2f, 3, 23, TestName = "Boss氣泡爆裂_初始玩家23")]
        [TestCase(22, 1.2f, 6, 20, TestName = "Boss氣泡爆裂_滿裝20")]
        [TestCase(12, 1.0f, 3, 9, TestName = "遠程小怪_初始玩家9")]
        [TestCase(12, 1.0f, 6, 6, TestName = "遠程小怪_滿裝6")]
        public void MoveDamage_MatchesBossTable(int atk, float multiplier, int playerDef, int expected)
        {
            int moveAttack = CombatDamageCalculator.MoveAttack(atk, multiplier);
            Assert.AreEqual(expected, CombatDamageCalculator.EnemyAttackDamage(moveAttack, playerDef, GuardResult.None, 0.5f));
        }

        [TestCase(12, 2, 10, TestName = "反彈遠程小怪投射物_打同類10")]
        [TestCase(18, 12, 6, TestName = "反彈Boss噴吐_未淋濕6")]
        [TestCase(18, 6, 12, TestName = "反彈Boss噴吐_淋濕12")]
        public void ReflectedProjectile_UsesProjectileAttack(int projectileAttack, int enemyEffectiveDef, int expected)
        {
            Assert.AreEqual(expected, CombatDamageCalculator.PlayerAttackDamage(projectileAttack, enemyEffectiveDef, false));
        }

        // ---- EnemyTurnScheduler ----

        private sealed class FakeTaker : IEnemyTurnTaker
        {
            public bool CanHoldToken { get; set; } = true;
        }

        private static EnemyTurnScheduler NewScheduler(float gap = 0f)
        {
            return new EnemyTurnScheduler(2.5f, 4f, gap);
        }

        [Test]
        public void OnlyOneHolderAtATime()
        {
            var s = NewScheduler();
            var a = new FakeTaker();
            var b = new FakeTaker();
            var c = new FakeTaker();
            s.Register(a); s.Register(b); s.Register(c);

            Assert.IsTrue(s.RequestToken(a));
            Assert.IsFalse(s.RequestToken(b));
            Assert.IsFalse(s.RequestToken(c));
            Assert.AreSame(a, s.Holder);
            Assert.AreEqual(2, s.QueueCount);
        }

        [Test]
        public void ReleaseGrantsNextInRequestOrder()
        {
            var s = NewScheduler();
            var a = new FakeTaker();
            var b = new FakeTaker();
            var c = new FakeTaker();
            s.Register(a); s.Register(b); s.Register(c);
            s.RequestToken(a); s.RequestToken(c); s.RequestToken(b);

            s.ReleaseToken(a);
            s.Tick(0f);
            Assert.AreSame(c, s.Holder);
            s.ReleaseToken(c);
            s.Tick(0f);
            Assert.AreSame(b, s.Holder);
        }

        [Test]
        public void HandoffGapDelaysNextGrant()
        {
            var s = NewScheduler(0.3f);
            var a = new FakeTaker();
            var b = new FakeTaker();
            s.Register(a); s.Register(b);
            s.RequestToken(a); s.RequestToken(b);

            s.ReleaseToken(a);
            s.Tick(0.2f);
            Assert.IsNull(s.Holder);
            s.Tick(0.2f);
            Assert.AreSame(b, s.Holder);
        }

        [Test]
        public void TimeoutWithoutAttack_RevokesAndPassesOn()
        {
            var s = NewScheduler();
            var a = new FakeTaker();
            var b = new FakeTaker();
            s.Register(a); s.Register(b);
            s.RequestToken(a); s.RequestToken(b);
            IEnemyTurnTaker revoked = null;
            s.TokenRevoked += t => revoked = t;

            s.Tick(2.4f);
            Assert.AreSame(a, s.Holder);
            s.Tick(0.2f);
            Assert.AreSame(a, revoked);
            Assert.AreSame(b, s.Holder);
        }

        [Test]
        public void AttackStarted_StopsShortTimeout()
        {
            var s = NewScheduler();
            var a = new FakeTaker();
            var b = new FakeTaker();
            s.Register(a); s.Register(b);
            s.RequestToken(a); s.RequestToken(b);

            s.Tick(2.0f);
            s.NotifyAttackStarted(a);
            s.Tick(2.0f);
            Assert.AreSame(a, s.Holder, "出招中不受 2.5s 逾時影響");
            s.Tick(2.1f);
            Assert.AreSame(b, s.Holder, "超過出招保底秒數仍會回收");
        }

        [Test]
        public void IncapacitatedHolder_IsRevokedImmediately()
        {
            var s = NewScheduler();
            var a = new FakeTaker();
            var b = new FakeTaker();
            s.Register(a); s.Register(b);
            s.RequestToken(a); s.RequestToken(b);

            a.CanHoldToken = false; // 被打進硬直
            s.Tick(0.01f);
            Assert.AreSame(b, s.Holder);
        }

        [Test]
        public void IncapacitatedQueuedTaker_IsSkippedButKeepsPlace()
        {
            var s = NewScheduler();
            var a = new FakeTaker();
            var b = new FakeTaker { CanHoldToken = false };
            var c = new FakeTaker();
            s.Register(a); s.Register(b); s.Register(c);
            s.RequestToken(a); s.RequestToken(b); s.RequestToken(c);

            s.ReleaseToken(a);
            s.Tick(0f);
            Assert.AreSame(c, s.Holder);
            b.CanHoldToken = true;
            s.ReleaseToken(c);
            s.Tick(0f);
            Assert.AreSame(b, s.Holder);
        }

        [Test]
        public void UnregisterHolder_PassesTokenOn()
        {
            var s = NewScheduler();
            var a = new FakeTaker();
            var b = new FakeTaker();
            s.Register(a); s.Register(b);
            s.RequestToken(a); s.RequestToken(b);

            s.Unregister(a); // 死亡
            s.Tick(0f);
            Assert.AreSame(b, s.Holder);
        }

        [Test]
        public void UnregisteredTaker_CannotRequest()
        {
            var s = NewScheduler();
            var a = new FakeTaker();
            Assert.IsFalse(s.RequestToken(a));
            Assert.IsNull(s.Holder);
        }
    }
}
