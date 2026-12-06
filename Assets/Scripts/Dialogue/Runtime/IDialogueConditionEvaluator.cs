using System;
using System.Collections.Generic;
using EdenFall.Core;

namespace EdenFall.Dialogue
{
    /// <summary>
    /// 對話條件判定介面：讓 <see cref="DialogueRunner"/> 不直接依賴 Core 單例，可在測試中替換，
    /// 日後新增對話專用條件（例：本次對話選過某選項）時只需換實作。
    /// </summary>
    public interface IDialogueConditionEvaluator
    {
        /// <summary>清單內全部成立才回傳 true；空清單或 null 視為成立。</summary>
        bool AllMet(IReadOnlyList<StateCondition> conditions);
    }

    /// <summary>以 Core 的 InventoryManager／StoryFlags 判定條件（執行期預設實作）。</summary>
    public sealed class CoreStateConditionEvaluator : IDialogueConditionEvaluator
    {
        /// <inheritdoc />
        public bool AllMet(IReadOnlyList<StateCondition> conditions)
        {
            // 空清單一定成立；Core 的版本在單例缺席時回傳 false，這裡先排除空清單以免無條件句子被誤跳過。
            if (conditions == null || conditions.Count == 0) return true;
            return StateConditionEvaluator.AllMet(conditions);
        }
    }

    /// <summary>以委派判定單一條件（測試與工具用）。</summary>
    public sealed class DelegateConditionEvaluator : IDialogueConditionEvaluator
    {
        private readonly Func<StateCondition, bool> _isMet;

        /// <summary>建立判定器；<paramref name="isMet"/> 為 null 時所有條件視為成立。</summary>
        public DelegateConditionEvaluator(Func<StateCondition, bool> isMet)
        {
            _isMet = isMet;
        }

        /// <inheritdoc />
        public bool AllMet(IReadOnlyList<StateCondition> conditions)
        {
            if (conditions == null || _isMet == null) return true;
            foreach (StateCondition condition in conditions)
            {
                if (condition != null && !_isMet(condition)) return false;
            }
            return true;
        }
    }
}
