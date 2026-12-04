using System;
using System.Collections.Generic;
using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>狀態條件類型：查詢「關鍵道具」或「劇情旗標」的唯一歸屬。</summary>
    public enum StateConditionType
    {
        /// <summary>持有關鍵道具。</summary>
        HasKeyItem,
        /// <summary>未持有關鍵道具。</summary>
        LacksKeyItem,
        /// <summary>旗標已成立。</summary>
        FlagSet,
        /// <summary>旗標未成立。</summary>
        FlagNotSet,
    }

    /// <summary>一個狀態條件（NPC 對話選擇、FlagGatedObject、ScriptedEncounter 共用）。</summary>
    [Serializable]
    public class StateCondition
    {
        [Tooltip("條件類型。")]
        public StateConditionType type;

        [Tooltip("道具 ID（KeyItemIds）或旗標鍵（StoryFlagKeys）。")]
        public string key = string.Empty;
    }

    /// <summary>
    /// 條件判定（純函式，供 EditMode 測試）：清單內全部成立才算成立，空清單視為成立。
    /// </summary>
    public static class StateConditionEvaluator
    {
        /// <summary>以查詢函式判定條件清單。</summary>
        public static bool AllMet(IEnumerable<StateCondition> conditions, Func<string, bool> hasKeyItem, Func<string, bool> isFlagSet)
        {
            if (conditions == null) return true;
            foreach (StateCondition condition in conditions)
            {
                if (condition == null) continue;
                if (!IsMet(condition, hasKeyItem, isFlagSet)) return false;
            }
            return true;
        }

        /// <summary>以 Core 單例判定條件清單；單例不存在時視為不成立。</summary>
        public static bool AllMet(IEnumerable<StateCondition> conditions)
        {
            if (!CoreServices.TryGet(out InventoryManager inventory) || !CoreServices.TryGet(out StoryFlags flags)) return false;
            return AllMet(conditions, inventory.HasKeyItem, flags.IsSet);
        }

        private static bool IsMet(StateCondition condition, Func<string, bool> hasKeyItem, Func<string, bool> isFlagSet)
        {
            switch (condition.type)
            {
                case StateConditionType.HasKeyItem: return hasKeyItem != null && hasKeyItem(condition.key);
                case StateConditionType.LacksKeyItem: return hasKeyItem == null || !hasKeyItem(condition.key);
                case StateConditionType.FlagSet: return isFlagSet != null && isFlagSet(condition.key);
                case StateConditionType.FlagNotSet: return isFlagSet == null || !isFlagSet(condition.key);
                default: return false;
            }
        }
    }
}
