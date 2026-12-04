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

    /// <summary>一句台詞。</summary>
    [Serializable]
    public class DialogueLine
    {
        [Tooltip("說話者。")]
        public SpeakerData speaker = new SpeakerData();

        [Tooltip("台詞內容。")]
        [TextArea(2, 5)]
        public string text = string.Empty;
    }

    /// <summary>對話資料指令類型（對話正常結束時依序執行）。</summary>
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
    /// Placeholder（Phase 2）與 DialogueModule（Phase 4）共用此格式；日後分支結構以新增欄位擴充，不改既有欄位意義。
    /// </summary>
    [CreateAssetMenu(fileName = "Dialogue_", menuName = "EdenFall/Dialogue Data")]
    public sealed class DialogueData : ScriptableObject
    {
        [SerializeField, Tooltip("依序播放的台詞。")]
        private List<DialogueLine> lines = new List<DialogueLine>();

        [SerializeField, Tooltip("對話播完時依序執行的資料指令（給／收道具、設旗標）。")]
        private List<DialogueCommand> commandsOnComplete = new List<DialogueCommand>();

        [SerializeField, Tooltip("對話播完時回報的結果代碼（例：StartLeaderBattle）；由訂閱端決定後續，空字串代表無。")]
        private string resultCode = string.Empty;

        /// <summary>台詞（唯讀）。</summary>
        public IReadOnlyList<DialogueLine> Lines => lines;

        /// <summary>結束時的資料指令（唯讀）。</summary>
        public IReadOnlyList<DialogueCommand> CommandsOnComplete => commandsOnComplete;

        /// <summary>結果代碼。</summary>
        public string ResultCode => resultCode;
    }
}
