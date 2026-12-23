using System.Collections.Generic;
using System.Linq;
using EdenFall.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace EdenFall.Tests.EditMode
{
    /// <summary>任務目標推導、小地圖座標換算，以及兩份資料資產彼此對得上。</summary>
    public class ExplorationGuidanceTests
    {
        private const string ObjectivePath = "Assets/Data/World/Objectives_Main.asset";
        private const string MinimapPath = "Assets/Data/World/Minimap_Main.asset";

        private static string CurrentId(string scene, string[] items, params string[] flags)
        {
            ObjectiveData data = AssetDatabase.LoadAssetAtPath<ObjectiveData>(ObjectivePath);
            Assert.IsNotNull(data, $"缺少 {ObjectivePath}");
            ObjectiveStep step = ObjectiveRules.Current(data.Steps, items.Contains, flags.Contains, scene);
            return step != null ? step.id : null;
        }

        [Test]
        public void Current_FollowsStoryProgress()
        {
            string[] none = { };
            Assert.AreEqual("GetVisa", CurrentId("SC001_Home", new[] { KeyItemIds.VisaApplication }));
            Assert.AreEqual("HandOverVisa", CurrentId("SC003_Guild", new[] { KeyItemIds.ExitVisa }));
            // 已交證但組長戰敗：仍要指回組長。
            Assert.AreEqual("BeatLeader", CurrentId("SC004_Checkpoint", none));
            Assert.AreEqual("GoFactory", CurrentId("SC005_Wasteland", none, StoryFlagKeys.RebelLeaderDefeated));
            Assert.AreEqual("BeatBoss", CurrentId("SC006_SodaFactory", none, StoryFlagKeys.RebelLeaderDefeated));
            Assert.AreEqual("GoFactory", CurrentId("SC005_Wasteland", none, StoryFlagKeys.RebelLeaderDefeated), "退回荒野時要再指向工廠");
            Assert.IsNull(CurrentId("SC007_BossChamber", none, StoryFlagKeys.RebelLeaderDefeated, StoryFlagKeys.SodaBossDefeated));
        }

        [Test]
        public void Current_StepWithoutAnyCompletionRule_NeverCompletes()
        {
            var steps = new List<ObjectiveStep> { new ObjectiveStep { id = "A" }, new ObjectiveStep { id = "B" } };
            Assert.AreEqual("A", ObjectiveRules.Current(steps, _ => true, _ => true, "Any").id);
        }

        [Test]
        public void WorldToMap_EastIsRightNorthIsUp()
        {
            Assert.AreEqual(new Vector2(20f, -40f), MinimapData.WorldToMap(new Vector2(12f, 1f), new Vector2(10f, 5f), 10f));
        }

        /// <summary>每張地圖都有底圖，且目標進行中會經過的地圖都恰好有一個指引，避免玩家走到一半失去方向。</summary>
        [Test]
        public void MinimapData_GuidesEveryObjectiveInEveryReachableScene()
        {
            MinimapData map = AssetDatabase.LoadAssetAtPath<MinimapData>(MinimapPath);
            Assert.IsNotNull(map, $"缺少 {MinimapPath}");
            string[] early = { "SC001_Home", "SC002_AntiqueYard", "SC003_Guild", "SC004_Checkpoint" };
            var reachable = new Dictionary<string, string[]>
            {
                { "GetVisa", early },
                { "HandOverVisa", early },
                { "BeatLeader", early },
                { "GoFactory", early.Append("SC005_Wasteland").ToArray() },
                { "BeatBoss", new[] { "SC006_SodaFactory", "SC007_BossChamber" } },
            };
            ObjectiveData objectives = AssetDatabase.LoadAssetAtPath<ObjectiveData>(ObjectivePath);
            CollectionAssert.AreEquivalent(reachable.Keys, objectives.Steps.Select(s => s.id));

            foreach (KeyValuePair<string, string[]> pair in reachable)
            foreach (string sceneName in pair.Value)
            {
                MinimapScene scene = map.Find(sceneName);
                Assert.IsNotNull(scene, $"小地圖缺少 {sceneName}");
                Assert.IsTrue(scene.image != null, $"{sceneName} 沒有底圖");
                Assert.AreEqual(1, scene.icons.Count(i => i.objectiveIds.Contains(pair.Key)), $"{sceneName} 對目標 {pair.Key} 的指引數量");
            }
        }

        [Test]
        public void RatEncounter_IsWeakerThanGruntAndWired()
        {
            var rat = AssetDatabase.LoadAssetAtPath<EnemyData>("Assets/Data/Enemies/Enemy_Rat.asset");
            var grunt = AssetDatabase.LoadAssetAtPath<EnemyData>("Assets/Data/Enemies/Enemy_Grunt.asset");
            var encounter = AssetDatabase.LoadAssetAtPath<BattleEncounterProfile>("Assets/Data/Encounters/Encounter_JunkRats.asset");
            Assert.IsNotNull(rat);
            Assert.IsNotNull(encounter);
            Assert.Less(rat.MaxHp, grunt.MaxHp);
            Assert.Less(rat.Attack, grunt.Attack);
            Assert.IsTrue(rat.BattlePrefab != null);
            Assert.AreEqual(2, encounter.Enemies.Count);
            Assert.IsTrue(encounter.Enemies.All(e => e == rat));

            var dialogue = AssetDatabase.LoadAssetAtPath<DialogueData>("Assets/Data/Dialogue/DLG_SC002_JunkRats_Search.asset");
            Assert.IsNotNull(dialogue);
            Assert.AreEqual(1, dialogue.Lines.SelectMany(l => l.choices).Count(c => c.resultCode == "StartRatBattle"), "只有「翻找」會開戰");
            Assert.AreNotEqual("StartRatBattle", dialogue.ResultCode, "選擇離開時不可開戰");
        }
    }
}
