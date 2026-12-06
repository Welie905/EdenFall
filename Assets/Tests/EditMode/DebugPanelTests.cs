using EdenFall.Core;
using EdenFall.UI;
using NUnit.Framework;
using UnityEngine;

namespace EdenFall.Tests.EditMode
{
    /// <summary>
    /// Debug 面板純邏輯：敵人狀態行（攻擊權標記、有效護甲、破甲、淋濕、Boss 階段）與跳關目標循環。
    /// </summary>
    public class DebugPanelTests
    {
        private static EnemyHudEntry Entry(EnemyTier tier = EnemyTier.Normal, bool broken = false, int def = 4, float wet = 0f, BossHudPhase phase = BossHudPhase.None)
            => new EnemyHudEntry
            {
                Status = new EnemyHudStatus(1, "小怪", tier, 30, 60, broken, wet > 0f, wet, def),
                WetRemaining = wet,
                BossPhase = phase,
            };

        [Test]
        public void EnemyLine_Plain_HasNoTokenMark()
        {
            Assert.AreEqual("　 小怪  HP 30/60  Def 4", DebugPanelFormatter.EnemyLine(Entry(), false));
        }

        [Test]
        public void EnemyLine_AllTags_InOrder()
        {
            string line = DebugPanelFormatter.EnemyLine(Entry(EnemyTier.Boss, true, 0, 3.4f, BossHudPhase.Two), true);
            Assert.AreEqual("◆ 小怪  HP 30/60  Def 0  破甲  淋濕 3.4s  第二階段", line);
        }

        [Test]
        public void EnemyLine_UnknownDefense_IsOmitted()
        {
            var entry = new EnemyHudEntry { Status = new EnemyHudStatus(1, "小怪", EnemyTier.Normal, 30, 60, false, false, 0f) };
            Assert.AreEqual(-1, entry.Status.EffectiveDefense);
            Assert.AreEqual("　 小怪  HP 30/60", DebugPanelFormatter.EnemyLine(entry, false));
        }

        [Test]
        public void PlayerStats_DebugInvincible_BlocksDamageOnlyWhileOn()
        {
            var go = new GameObject("PlayerStatsTest");
            try
            {
                var stats = go.AddComponent<PlayerStats>();
                stats.SetHp(50);
                stats.DebugInvincible = true;
                stats.TakeDamage(10);
                Assert.AreEqual(50, stats.Hp, "無敵中不扣血");
                stats.DebugInvincible = false;
                stats.TakeDamage(10);
                Assert.AreEqual(40, stats.Hp);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [TestCase(0, 1, 7, 1)]
        [TestCase(6, 1, 7, 0)]
        [TestCase(0, -1, 7, 6)]
        [TestCase(3, -10, 7, 0)]
        [TestCase(2, 1, 0, 0)]
        public void Cycle_WrapsWithinRange(int index, int delta, int count, int expected)
        {
            Assert.AreEqual(expected, DebugPanelFormatter.Cycle(index, delta, count));
        }
    }
}
