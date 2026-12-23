using System;
using System.Collections.Generic;
using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>一個任務步驟：文字與完成條件。</summary>
    [Serializable]
    public class ObjectiveStep
    {
        [Tooltip("步驟識別碼（小地圖圖示用它指定「這是目前目標」）。")]
        public string id = string.Empty;

        [Tooltip("任務清單顯示的文字。")]
        public string text = string.Empty;

        [Tooltip("全部成立即完成；空清單代表不以條件判定。")]
        public List<StateCondition> completeWhen = new List<StateCondition>();

        [Tooltip("人在這些場景時視為完成（例：抵達工廠）；離開後會恢復為未完成。")]
        public List<string> completeInScenes = new List<string>();
    }

    /// <summary>主線任務步驟（依序）。文字與條件都在此資產調整，不必改程式。</summary>
    [CreateAssetMenu(fileName = "Objectives_", menuName = "EdenFall/Objective Data")]
    public sealed class ObjectiveData : ScriptableObject
    {
        [SerializeField, Tooltip("由上而下，第一個未完成的步驟就是目前目標。")]
        private List<ObjectiveStep> steps = new List<ObjectiveStep>();

        /// <summary>任務步驟（唯讀）。</summary>
        public IReadOnlyList<ObjectiveStep> Steps => steps;
    }

    /// <summary>任務推導（純邏輯）：進度一律由道具、旗標與所在場景即時推導，不另存狀態。</summary>
    public static class ObjectiveRules
    {
        /// <summary>第一個未完成的步驟；全部完成時回傳 null。</summary>
        public static ObjectiveStep Current(IEnumerable<ObjectiveStep> steps, Func<string, bool> hasKeyItem, Func<string, bool> isFlagSet, string sceneName)
        {
            foreach (ObjectiveStep step in steps)
            {
                bool done = step.completeInScenes.Contains(sceneName)
                    || (step.completeWhen.Count > 0 && StateConditionEvaluator.AllMet(step.completeWhen, hasKeyItem, isFlagSet));
                if (!done) return step;
            }
            return null;
        }
    }
}