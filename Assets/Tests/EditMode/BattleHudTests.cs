using EdenFall.Core;
using EdenFall.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace EdenFall.Tests.EditMode
{
    /// <summary>
    /// 戰鬥 HUD 與結算畫面的純邏輯：敵方狀態快照、欄位分配（Boss 專用欄位、死亡釋放、滿欄）、
    /// 淋濕本地倒數、Boss 階段（先到或後到）、狀態列文字、遊玩時間格式與擊敗對象名稱。
    /// </summary>
    public class BattleHudTests
    {
        private static EnemyHudStatus Status(int id, int hp = 50, EnemyTier tier = EnemyTier.Normal, bool armorBroken = false, bool wet = false, float wetLeft = 0f)
            => new EnemyHudStatus(id, $"敵{id}", tier, hp, 60, armorBroken, wet, wetLeft);

        // ---- 快照 ----

        [Test]
        public void Status_DryClearsWetRemaining_AndReportsAliveAndBoss()
        {
            var dry = new EnemyHudStatus(1, null, EnemyTier.Boss, 0, 300, false, false, 5f);
            Assert.AreEqual(0f, dry.WetRemaining, "乾燥時剩餘秒數一律為 0");
            Assert.AreEqual(string.Empty, dry.DisplayName);
            Assert.IsFalse(dry.IsAlive);
            Assert.IsTrue(dry.IsBoss);
        }

        // ---- 欄位分配 ----

        [Test]
        public void Roster_AssignsSlotsInOrder_AndKeepsSameSlotForSameEnemy()
        {
            var roster = new EnemyHudRoster(3, false);
            Assert.AreEqual(0, roster.Apply(Status(11)));
            Assert.AreEqual(1, roster.Apply(Status(12)));
            Assert.AreEqual(0, roster.Apply(Status(11, hp: 30)), "同一隻敵人更新時沿用原欄位");
            Assert.IsTrue(roster.TryGetEntry(0, out EnemyHudEntry entry));
            Assert.AreEqual(30, entry.Status.Hp);
            Assert.IsFalse(roster.TryGetEntry(2, out _));
        }

        [Test]
        public void Roster_FullSlots_ReturnsNoSlot()
        {
            var roster = new EnemyHudRoster(1, false);
            Assert.AreEqual(0, roster.Apply(Status(1)));
            Assert.AreEqual(EnemyHudRoster.NoSlot, roster.Apply(Status(2)));
        }

        [Test]
        public void Roster_DeathReleasesSlot_ForNextEnemy()
        {
            var roster = new EnemyHudRoster(1, false);
            roster.Apply(Status(1));
            Assert.AreEqual(0, roster.Apply(Status(1, hp: 0)), "死亡回傳原欄位讓畫面隱藏");
            Assert.IsFalse(roster.TryGetEntry(0, out _));
            Assert.AreEqual(0, roster.Apply(Status(2)));
            Assert.AreEqual(EnemyHudRoster.NoSlot, roster.Apply(Status(99, hp: 0)), "沒出現過的敵人死亡不影響任何欄位");
        }

        [Test]
        public void Roster_BossUsesDedicatedSlot_OrNormalSlotWithoutOne()
        {
            var withBossSlot = new EnemyHudRoster(3, true);
            Assert.AreEqual(4, withBossSlot.SlotCount);
            Assert.AreEqual(3, withBossSlot.BossSlotIndex);
            Assert.AreEqual(3, withBossSlot.Apply(Status(7, tier: EnemyTier.Boss)));
            Assert.AreEqual(0, withBossSlot.Apply(Status(8)), "一般敵人不佔 Boss 欄位");

            var noBossSlot = new EnemyHudRoster(3, false);
            Assert.AreEqual(EnemyHudRoster.NoSlot, noBossSlot.BossSlotIndex);
            Assert.AreEqual(0, noBossSlot.Apply(Status(7, tier: EnemyTier.Boss)));
        }

        [Test]
        public void Roster_Clear_EmptiesAllSlots()
        {
            var roster = new EnemyHudRoster(2, true);
            roster.Apply(Status(1));
            roster.Apply(Status(2, tier: EnemyTier.Boss));
            roster.Clear();
            for (int i = 0; i < roster.SlotCount; i++) Assert.IsFalse(roster.TryGetEntry(i, out _));
        }

        // ---- 淋濕倒數 ----

        [Test]
        public void Roster_Tick_CountsDownWetUntilZero()
        {
            var roster = new EnemyHudRoster(1, false);
            roster.Apply(Status(1, wet: true, wetLeft: 8f));
            Assert.IsTrue(roster.Tick(3f));
            roster.TryGetEntry(0, out EnemyHudEntry entry);
            Assert.AreEqual(5f, entry.WetRemaining, 1e-4f);

            Assert.IsTrue(roster.Tick(10f));
            roster.TryGetEntry(0, out entry);
            Assert.AreEqual(0f, entry.WetRemaining, "不會倒數成負值");
            Assert.IsFalse(roster.Tick(1f), "倒數結束後不再要求刷新");
        }

        [Test]
        public void Roster_WetReapplied_ResetsCountdown_AndDryEventClearsIt()
        {
            var roster = new EnemyHudRoster(1, false);
            roster.Apply(Status(1, wet: true, wetLeft: 8f));
            roster.Tick(6f);
            roster.Apply(Status(1, wet: true, wetLeft: 8f));
            roster.TryGetEntry(0, out EnemyHudEntry entry);
            Assert.AreEqual(8f, entry.WetRemaining, 1e-4f, "重觸發重置倒數（docs/02 §5.1）");

            roster.Apply(Status(1, wet: false));
            roster.TryGetEntry(0, out entry);
            Assert.AreEqual(0f, entry.WetRemaining, "變乾事件以 Combat 端為準校正");
        }

        // ---- Boss 階段 ----

        [Test]
        public void Roster_BossPhase_DefaultsToOne_AndFollowsEvents()
        {
            var roster = new EnemyHudRoster(0, true);
            int slot = roster.Apply(Status(5, tier: EnemyTier.Boss));
            roster.TryGetEntry(slot, out EnemyHudEntry entry);
            Assert.AreEqual(BossHudPhase.One, entry.BossPhase);

            Assert.AreEqual(slot, roster.SetBossPhase(5, BossHudPhase.Roar));
            roster.Apply(Status(5, hp: 140, tier: EnemyTier.Boss));
            roster.TryGetEntry(slot, out entry);
            Assert.AreEqual(BossHudPhase.Roar, entry.BossPhase, "後續 HP 更新不覆蓋已知階段");
        }

        [Test]
        public void Roster_BossPhaseBeforeStatus_IsRemembered()
        {
            var roster = new EnemyHudRoster(1, false);
            Assert.AreEqual(EnemyHudRoster.NoSlot, roster.SetBossPhase(5, BossHudPhase.Two));
            int slot = roster.Apply(Status(5, tier: EnemyTier.Boss));
            roster.TryGetEntry(slot, out EnemyHudEntry entry);
            Assert.AreEqual(BossHudPhase.Two, entry.BossPhase);
        }

        [Test]
        public void Roster_NormalEnemy_HasNoBossPhase()
        {
            var roster = new EnemyHudRoster(1, false);
            roster.Apply(Status(1));
            roster.TryGetEntry(0, out EnemyHudEntry entry);
            Assert.AreEqual(BossHudPhase.None, entry.BossPhase);
        }

        // ---- 狀態列文字 ----

        [Test]
        public void Labels_ComposeDefaultText()
        {
            var labels = new EnemyHudLabels();
            Assert.AreEqual(string.Empty, labels.Compose(new EnemyHudEntry { Status = Status(1) }));
            Assert.AreEqual("破甲", labels.Compose(new EnemyHudEntry { Status = Status(1, armorBroken: true) }));
            Assert.AreEqual("破甲｜淋濕 2.5s", labels.Compose(new EnemyHudEntry { Status = Status(1, armorBroken: true), WetRemaining = 2.5f }));
            Assert.AreEqual("第二階段｜淋濕 8.0s", labels.Compose(new EnemyHudEntry { Status = Status(1, tier: EnemyTier.Boss), BossPhase = BossHudPhase.Two, WetRemaining = 8f }));
            Assert.AreEqual("咆哮！", labels.Compose(new EnemyHudEntry { Status = Status(1, tier: EnemyTier.Boss), BossPhase = BossHudPhase.Roar }));
        }

        // ---- 結算畫面 ----

        [TestCase(0f, "00:00")]
        [TestCase(-5f, "00:00")]
        [TestCase(59.9f, "00:59")]
        [TestCase(754f, "12:34")]
        [TestCase(3725f, "1:02:05")]
        public void Ending_FormatPlayTime(float seconds, string expected)
        {
            Assert.AreEqual(expected, EndingSummaryFormatter.FormatPlayTime(seconds));
        }

        [Test]
        public void Ending_DefeatedName_PrefersBoss_ThenFirst_ThenFallback()
        {
            Assert.AreEqual("後備", EndingSummaryFormatter.DefeatedName(null, "後備"));
            Assert.AreEqual("後備", EndingSummaryFormatter.DefeatedName(new BattleContext(), "後備"));

            var minion = ScriptableObject.CreateInstance<EnemyData>();
            minion.name = "小怪";
            var boss = ScriptableObject.CreateInstance<EnemyData>();
            boss.name = "汽水怪";
            var profile = ScriptableObject.CreateInstance<BattleEncounterProfile>();
            try
            {
                var bossSo = new SerializedObject(boss);
                bossSo.FindProperty("tier").enumValueIndex = (int)EnemyTier.Boss;
                bossSo.ApplyModifiedPropertiesWithoutUndo();

                SetEnemies(profile, minion, boss);
                Assert.AreEqual("汽水怪", EndingSummaryFormatter.DefeatedName(new BattleContext().WithProfile(profile), "後備"));

                SetEnemies(profile, minion);
                Assert.AreEqual("小怪", EndingSummaryFormatter.DefeatedName(new BattleContext().WithProfile(profile), "後備"));
            }
            finally
            {
                Object.DestroyImmediate(minion);
                Object.DestroyImmediate(boss);
                Object.DestroyImmediate(profile);
            }
        }

        private static void SetEnemies(BattleEncounterProfile profile, params EnemyData[] enemies)
        {
            var so = new SerializedObject(profile);
            SerializedProperty list = so.FindProperty("enemies");
            list.arraySize = enemies.Length;
            for (int i = 0; i < enemies.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = enemies[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
