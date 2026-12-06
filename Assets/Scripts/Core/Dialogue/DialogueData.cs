using System;
using System.Collections.Generic;
using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>
    /// 說話者資料（立繪槽）：名稱與立繪；立繪為空時由對話實作顯示內建佔位底圖。
    /// </summary>
    [Serializable]
    public class SpeakerData
    {
        [Tooltip("說話者顯示名稱；留空則不顯示名稱列。")]
        public string displayName = string.Empty;

        [Tooltip("立繪；留空時使用對話框內建的佔位底圖。")]
        public Sprite portrait;
    }

    /// <summary>
    /// 跳轉目標（Phase 4 分支擴充）：可跳到同一份或另一份 <see cref="DialogueData"/> 的指定標籤。
    /// 兩欄皆空代表「不跳轉，照順序往下」。
    /// </summary>
    [Serializable]
    public class DialogueJump
    {
        [Tooltip("改播另一份對話資料；留空代表留在目前這份。")]
        public DialogueData targetDialogue;

        [Tooltip("目標句子的標籤（DialogueLine.id）；留空代表從目標對話的第一句開始；填 END 代表結束對話。")]
        public string targetLabel = string.Empty;

        /// <summary>是否有設定跳轉（任一欄有值）。</summary>
        public bool IsSet => targetDialogue != null || !string.IsNullOrEmpty(targetLabel);
    }

    /// <summary>選項不符合條件時的顯示方式。</summary>
    public enum DialogueChoiceUnavailableMode
    {
        /// <summary>不顯示。</summary>
        Hide,
        /// <summary>顯示但反灰不可選。</summary>
        ShowDisabled,
    }

    /// <summary>
    /// 玩家選項（Phase 4 分支擴充）：選擇後排入資料指令、可覆寫結果代碼，並跳到指定句子。
    /// </summary>
    [Serializable]
    public class DialogueChoice
    {
        [Tooltip("選項識別碼（記錄與除錯用，可空）。")]
        public string id = string.Empty;

        [Tooltip("選項文字。")]
        public string text = string.Empty;

        [Tooltip("全部成立才可選；空清單代表永遠可選。")]
        public List<StateCondition> conditions = new List<StateCondition>();

        [Tooltip("條件不成立時隱藏，或顯示為反灰。")]
        public DialogueChoiceUnavailableMode whenUnavailable = DialogueChoiceUnavailableMode.Hide;

        [Tooltip("選擇後排入的資料指令（對話正常結束時才執行）。")]
        public List<DialogueCommand> commands = new List<DialogueCommand>();

        [Tooltip("選擇後覆寫的結果代碼；留空代表不覆寫。")]
        public string resultCode = string.Empty;

        [Tooltip("選擇後跳到哪裡；未設定則接著播此句的下一句。")]
        public DialogueJump next = new DialogueJump();
    }

    /// <summary>一句台詞。Phase 2 只用 speaker／text；其餘欄位為 Phase 4 分支擴充，預設值不改變原本的線性播放。</summary>
    [Serializable]
    public class DialogueLine
    {
        [Tooltip("說話者。")]
        public SpeakerData speaker = new SpeakerData();

        [Tooltip("台詞內容。")]
        [TextArea(2, 5)]
        public string text = string.Empty;

        [Tooltip("句子標籤，供跳轉指定（同一份對話內不可重複，可空）。")]
        public string id = string.Empty;

        [Tooltip("全部成立才播此句，否則跳過；空清單代表一定播放。")]
        public List<StateCondition> conditions = new List<StateCondition>();

        [Tooltip("播到此句時排入的資料指令（對話正常結束時才執行）。")]
        public List<DialogueCommand> commands = new List<DialogueCommand>();

        [Tooltip("此句播完後讓玩家選擇；空清單代表沒有選項。")]
        public List<DialogueChoice> choices = new List<DialogueChoice>();

        [Tooltip("此句播完後（沒有選項時）跳到哪裡；未設定則照順序播下一句。")]
        public DialogueJump next = new DialogueJump();
    }

    /// <summary>對話資料指令類型（對話正常結束時依序執行）。新類型只能加在最後，避免既有資產的數值錯位。</summary>
    public enum DialogueCommandType
    {
        /// <summary>給予關鍵道具（argument = KeyItemIds）。</summary>
        GiveKeyItem,
        /// <summary>收回關鍵道具（argument = KeyItemIds）。</summary>
        TakeKeyItem,
        /// <summary>設定劇情旗標（argument = StoryFlagKeys）。</summary>
        SetStoryFlag,
    }

    /// <summary>對話資料指令：由對話實作呼叫 Core 單例執行，內容資料不綁定任何實作。</summary>
    [Serializable]
    public class DialogueCommand
    {
        [Tooltip("指令類型。")]
        public DialogueCommandType type;

        [Tooltip("指令參數（道具 ID 或旗標鍵）。")]
        public string argument = string.Empty;
    }

    /// <summary>
    /// 對話內容資料（docs/01_WORLD_AND_FLOW.md §6）：台詞、說話者、結束時的資料指令與結果代碼。
    /// Placeholder（Phase 2）與 DialogueModule（Phase 4）共用此格式；分支結構以新增欄位擴充（選項、條件、跳轉），
    /// 不改既有欄位意義，只填台詞的舊資產照原樣線性播放。
    /// </summary>
    [CreateAssetMenu(fileName = "Dialogue_", menuName = "EdenFall/Dialogue Data")]
    public sealed class DialogueData : ScriptableObject
    {
        /// <summary>跳轉到此標籤代表結束對話。</summary>
        public const string EndLabel = "END";

        [SerializeField, Tooltip("依序播放的台詞。")]
        private List<DialogueLine> lines = new List<DialogueLine>();

        [SerializeField, Tooltip("對話播完時依序執行的資料指令（給／收道具、設旗標）。")]
        private List<DialogueCommand> commandsOnComplete = new List<DialogueCommand>();

        [SerializeField, Tooltip("對話播完時回報的結果代碼（例：StartLeaderBattle）；由訂閱端決定後續，空字串代表無。選項可覆寫。")]
        private string resultCode = string.Empty;

        /// <summary>台詞（唯讀）。</summary>
        public IReadOnlyList<DialogueLine> Lines => lines;

        /// <summary>結束時的資料指令（唯讀）。</summary>
        public IReadOnlyList<DialogueCommand> CommandsOnComplete => commandsOnComplete;

        /// <summary>結果代碼。</summary>
        public string ResultCode => resultCode;

        /// <summary>依標籤找句子索引；找不到回傳 -1。</summary>
        public int IndexOfLabel(string label)
        {
            if (string.IsNullOrEmpty(label)) return -1;
            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i] != null && lines[i].id == label) return i;
            }
            return -1;
        }
    }
}
