using System.Collections.Generic;
using EdenFall.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace EdenFall.Tests.EditMode
{
    /// <summary>
    /// Phase 2 Core 純邏輯：WorldStateRegistry 裝備重算、狀態條件、補品規則、編隊上限。
    /// </summary>
    public class Phase2CoreTests
    {
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object obj in _created)
            {
                if (obj != null) Object.DestroyImmediate(obj);
            }
            _created.Clear();
        }

        // ---- WorldStateRegistry 裝備重算 ----

        [Test]
        public void Equipment_RecalculatedFromRegistry_NotStored()
        {
            var go = new GameObject("Registry");
            _created.Add(go);
            WorldStateRegistry registry = go.AddComponent<WorldStateRegistry>();
            var bonuses = new List<EquipmentBonus>
            {
                new EquipmentBonus { persistentId = "atk", attackBonus = 3 },
                new EquipmentBonus { persistentId = "def", defenseBonus = 3 },
            };

            EquipmentBonusCalculator.Sum(bonuses, registry.IsRegistered, out int atk, out int def);
            Assert.AreEqual(0, atk);
            Assert.AreEqual(0, def);

            registry.Register("atk");
            EquipmentBonusCalculator.Sum(bonuses, registry.IsRegistered, out atk, out def);
            Assert.AreEqual(3, atk);
            Assert.AreEqual(0, def);

            // 讀檔取代：只依存檔登記內容重算。
            registry.ApplySaveData(new SaveData { worldStateIds = new List<string> { "atk", "def" } });
            EquipmentBonusCalculator.Sum(bonuses, registry.IsRegistered, out atk, out def);
            Assert.AreEqual(3, atk);
            Assert.AreEqual(3, def);

            // 開新局：加成歸零。
            registry.ResetSession();
            EquipmentBonusCalculator.Sum(bonuses, registry.IsRegistered, out atk, out def);
            Assert.AreEqual(0, atk);
            Assert.AreEqual(0, def);
        }

        [Test]
        public void Equipment_FullSet_GivesAtk18Def6()
        {
            var bonuses = new List<EquipmentBonus>
            {
                new EquipmentBonus { persistentId = "atk", attackBonus = 3 },
                new EquipmentBonus { persistentId = "def", defenseBonus = 3 },
            };
            EquipmentBonusCalculator.Sum(bonuses, _ => true, out int atk, out int def);
            Assert.AreEqual(18, 15 + atk);
            Assert.AreEqual(6, 3 + def);
        }

        // ---- 狀態條件（SC004 守衛／組長戰重觸發） ----

        [Test]
        public void Conditions_RetriggerLeaderBattle_AfterVisaHandedOver()
        {
            var conditions = new List<StateCondition>
            {
                new StateCondition { type = StateConditionType.LacksKeyItem, key = KeyItemIds.ExitVisa },
                new StateCondition { type = StateConditionType.FlagNotSet, key = StoryFlagKeys.RebelLeaderDefeated },
            };
            var items = new HashSet<string>();
            var flags = new HashSet<string>();

            Assert.IsTrue(StateConditionEvaluator.AllMet(conditions, items.Contains, flags.Contains), "已交證、未戰勝 → 可重觸發");
            items.Add(KeyItemIds.ExitVisa);
            Assert.IsFalse(StateConditionEvaluator.AllMet(conditions, items.Contains, flags.Contains), "仍持有簽證 → 不觸發");
            items.Clear();
            flags.Add(StoryFlagKeys.RebelLeaderDefeated);
            Assert.IsFalse(StateConditionEvaluator.AllMet(conditions, items.Contains, flags.Contains), "已戰勝 → 不再觸發");
        }

        [Test]
        public void Conditions_EmptyList_IsMet()
        {
            Assert.IsTrue(StateConditionEvaluator.AllMet(new List<StateCondition>(), _ => false, _ => false));
        }

        // ---- 補品規則 ----

        [TestCase(60, 100, 2, PotionUseResult.Ok)]
        [TestCase(100, 100, 2, PotionUseResult.HpFull)]
        [TestCase(60, 100, 0, PotionUseResult.NoPotion)]
        public void Potion_Rules(int hp, int max, int potions, PotionUseResult expected)
        {
            Assert.AreEqual(expected, PotionRules.Check(hp, max, potions));
        }

        // ---- 編隊上限 ----

        [Test]
        public void BattleContext_WithProfile_CapsAtThreeAndSkipsNull()
        {
            var profile = ScriptableObject.CreateInstance<BattleEncounterProfile>();
            _created.Add(profile);
            var enemy = ScriptableObject.CreateInstance<EnemyData>();
            _created.Add(enemy);

            var so = new SerializedObject(profile);
            SerializedProperty list = so.FindProperty("enemies");
            list.arraySize = 5;
            for (int i = 0; i < 5; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = i == 1 ? null : enemy;
            so.ApplyModifiedPropertiesWithoutUndo();

            BattleContext context = new BattleContext().WithProfile(profile);
            Assert.AreEqual(BattleEncounterProfile.MaxEnemies, context.Enemies.Count);
            Assert.AreSame(profile, context.Profile);
        }
    }
}
