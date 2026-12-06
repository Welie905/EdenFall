using System;
using System.Collections.Generic;
using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Dialogue
{
    /// <summary>
    /// 對話框畫面的抽象基底：<see cref="DialogueModule"/> 只透過這組方法操作畫面，
    /// 日後更換對話框外觀（例：雙立繪、氣泡框）時另寫一個子類別替換即可，播放邏輯不必修改。
    /// </summary>
    public abstract class DialogueViewBase : MonoBehaviour
    {
        /// <summary>顯示或隱藏整個對話框。</summary>
        public abstract void SetVisible(bool visible);

        /// <summary>顯示一句台詞（含說話者與立繪），並開始逐字顯示。</summary>
        public abstract void ShowLine(DialogueLine line);

        /// <summary>台詞是否仍在逐字顯示中。</summary>
        public abstract bool IsRevealing { get; }

        /// <summary>立即顯示整句台詞。</summary>
        public abstract void CompleteReveal();

        /// <summary>顯示選項；玩家選擇後以選項索引呼叫 <paramref name="onChosen"/>。</summary>
        public abstract void ShowChoices(IReadOnlyList<DialogueChoiceOption> options, Action<int> onChosen);

        /// <summary>收起選項。</summary>
        public abstract void HideChoices();
    }
}
