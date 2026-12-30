using System.IO;
using EdenFall.Combat;
using EdenFall.Core;
using NUnit.Framework;
using UnityEngine;

namespace EdenFall.Tests.EditMode
{
    /// <summary>
    /// 節點 1 驗證：核心難度規則、存檔相容性、雙向切換與困難模式敵人傷害檢算。
    /// </summary>
    public class DifficultySystemTests
    {
        private string _tempDir;
        private SaveFileStore _store;

        [SetUp]
        public void SetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "EdenFallDifficultyTests_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            _store = new SaveFileStore(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true);
        }

        [Test]
        public void DifficultyRules_MultiplierAndLabels()
        {
            Assert.AreEqual(1.0f, DifficultyRules.EnemyAttackMultiplier(GameDifficulty.Normal));
            Assert.AreEqual(1.3f, DifficultyRules.EnemyAttackMultiplier(GameDifficulty.Hard));
            Assert.AreEqual(GameDifficulty.Hard, DifficultyRules.Toggle(GameDifficulty.Normal));
            Assert.AreEqual(GameDifficulty.Normal, DifficultyRules.Toggle(GameDifficulty.Hard));
            Assert.AreEqual("一般模式", DifficultyRules.DisplayName(GameDifficulty.Normal));
            Assert.AreEqual("困難模式", DifficultyRules.DisplayName(GameDifficulty.Hard));
            Assert.AreEqual("[一般]", DifficultyRules.ShortTag(GameDifficulty.Normal));
            Assert.AreEqual("[困難]", DifficultyRules.ShortTag(GameDifficulty.Hard));
        }

        [TestCase(0, GameDifficulty.Normal)]
        [TestCase(1, GameDifficulty.Hard)]
        [TestCase(-1, GameDifficulty.Normal)]
        [TestCase(99, GameDifficulty.Normal)]
        public void DifficultyRules_Normalize_ClampsInvalidValuesToNormal(int raw, GameDifficulty expected)
        {
            Assert.AreEqual(expected, DifficultyRules.Normalize(raw));
        }

        [Test]
        public void SaveData_LegacyJsonWithoutDifficulty_DefaultsToNormal()
        {
            SaveReadResult result = SaveFileStore.Parse("{\"saveVersion\":1,\"saveRevision\":3,\"sceneName\":\"SC001_Home\"}");
            Assert.AreEqual(SaveReadStatus.Ok, result.Status);
            Assert.AreEqual(0, result.Data.difficulty);
            Assert.AreEqual(GameDifficulty.Normal, DifficultyRules.Normalize(result.Data.difficulty));
        }

        [Test]
        public void SaveData_HardDifficulty_RoundTripsThroughStore()
        {
            var data = new SaveData
            {
                saveRevision = 2,
                sceneName = "SC004_Checkpoint",
                difficulty = (int)GameDifficulty.Hard,
            };
            _store.Write(SaveSlot.Manual, data);

            SaveReadResult loaded = _store.Read(SaveSlot.Manual);
            Assert.AreEqual(SaveReadStatus.Ok, loaded.Status);
            Assert.AreEqual((int)GameDifficulty.Hard, loaded.Data.difficulty);
            Assert.AreEqual(GameDifficulty.Hard, DifficultyRules.Normalize(loaded.Data.difficulty));
        }

        [Test]
        public void DifficultyManager_SupportsBidirectionalToggleAndNewGameSelection()
        {
            var go = new GameObject("DifficultyManagerTest");
            try
            {
                DifficultyManager manager = go.AddComponent<DifficultyManager>();
                Assert.AreEqual(GameDifficulty.Normal, manager.Current);

                // 自由雙向切換（一般 ↔ 困難）
                Assert.AreEqual(GameDifficulty.Hard, manager.ToggleDifficulty());
                Assert.IsTrue(manager.IsHard);
                Assert.AreEqual(GameDifficulty.Normal, manager.ToggleDifficulty());
                Assert.IsFalse(manager.IsHard);

                // 開新局指定困難模式
                manager.SetNextNewGameDifficulty(GameDifficulty.Hard);
                manager.ResetSession();
                Assert.AreEqual(GameDifficulty.Hard, manager.Current);

                // 存檔擷取與讀檔還原
                var save = new SaveData();
                manager.CaptureSaveData(save);
                Assert.AreEqual((int)GameDifficulty.Hard, save.difficulty);

                manager.SetDifficulty(GameDifficulty.Normal);
                Assert.AreEqual(GameDifficulty.Normal, manager.Current);

                manager.ApplySaveData(save);
                Assert.AreEqual(GameDifficulty.Hard, manager.Current);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // ---- 困難模式敵人傷害檢算（Atk × 1.30，玩家數值不變） ----

        [TestCase(8, 1.0f, 3, 7, TestName = "困難_老鼠打初始玩家7")]
        [TestCase(12, 1.0f, 3, 13, TestName = "困難_小怪打初始玩家13")]
        [TestCase(12, 1.0f, 6, 10, TestName = "困難_小怪打滿裝玩家10")]
        [TestCase(14, 1.0f, 3, 15, TestName = "困難_組長斬擊打初始玩家15")]
        [TestCase(14, 1.25f, 3, 20, TestName = "困難_組長紅光衝刺打初始玩家20")]
        [TestCase(18, 1.0f, 3, 20, TestName = "困難_精英斬擊打初始玩家20")]
        [TestCase(18, 1.25f, 6, 23, TestName = "困難_精英紅光衝刺打滿裝玩家23")]
        [TestCase(22, 1.0f, 3, 26, TestName = "困難_Boss拍擊打初始玩家26")]
        [TestCase(22, 0.8f, 3, 20, TestName = "困難_Boss噴吐打初始玩家20")]
        [TestCase(22, 1.2f, 3, 31, TestName = "困難_Boss氣泡爆裂打初始玩家31")]
        [TestCase(22, 1.3f, 3, 34, TestName = "困難_Boss衝撞打初始玩家34")]
        [TestCase(22, 1.3f, 6, 31, TestName = "困難_Boss衝撞打滿裝玩家31")]
        public void HardMode_EnemyMoveDamage_MatchesBalanceSpec(int baseAtk, float moveMult, int playerDef, int expectedDamage)
        {
            int hardMoveAtk = CombatDamageCalculator.MoveAttack(baseAtk, moveMult, GameDifficulty.Hard);
            int damage = CombatDamageCalculator.EnemyAttackDamage(hardMoveAtk, playerDef, GuardResult.None, 0.5f);
            Assert.AreEqual(expectedDamage, damage);
        }

        [Test]
        public void NormalMode_MoveAttackOverload_MatchesLegacyFormula()
        {
            Assert.AreEqual(
                CombatDamageCalculator.MoveAttack(22, 1.3f),
                CombatDamageCalculator.MoveAttack(22, 1.3f, GameDifficulty.Normal));
        }
    }
}
