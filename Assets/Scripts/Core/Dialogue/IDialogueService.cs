using System;

namespace EdenFall.Core
{
    /// <summary>
    /// 對話結束結果（對話模組只回報結果，不發起戰鬥；由發起端或 ScriptedEncounter 決定後續）。
    /// </summary>
    public readonly struct DialogueResult
    {
        /// <summary>播放的對話資料。</summary>
        public DialogueData Source { get; }

        /// <summary>發起對話的物件（例：NPC 的互動元件）；可為 null。</summary>
        public UnityEngine.Object Initiator { get; }

        /// <summary>是否正常播完（被強制中止時為 false，且不執行資料指令）。</summary>
        public bool Completed { get; }

        /// <summary>結果代碼（預設取自 <see cref="DialogueData.ResultCode"/>，分支選項可覆寫；未播完時為空字串）。</summary>
        public string ResultCode { get; }

        /// <summary>建立結果。</summary>
        public DialogueResult(DialogueData source, UnityEngine.Object initiator, bool completed)
        {
            Source = source;
            Initiator = initiator;
            Completed = completed;
            ResultCode = completed && source != null ? source.ResultCode ?? string.Empty : string.Empty;
        }

        /// <summary>建立結果並指定結果代碼（分支對話：選項或跳轉後的對話可能改變結果代碼；未播完時一律為空字串）。</summary>
        public DialogueResult(DialogueData source, UnityEngine.Object initiator, bool completed, string resultCode)
        {
            Source = source;
            Initiator = initiator;
            Completed = completed;
            ResultCode = completed ? resultCode ?? string.Empty : string.Empty;
        }
    }

    /// <summary>
    /// 對話服務介面（跨模組溝通管道之一）。Phase 2 由 PlaceholderDialogueService 實作，Phase 4 換成 DialogueModule，
    /// 呼叫端不需修改。實作負責：開始時切 <see cref="GameState.Dialogue"/>、播完時執行 <see cref="DialogueData"/> 的資料指令、
    /// 發布 <see cref="DialogueEnded"/>，若狀態仍是 Dialogue 再切回 Exploration（訂閱端可能已在事件內切去開戰）。
    /// </summary>
    public interface IDialogueService
    {
        /// <summary>是否有對話進行中。</summary>
        bool IsRunning { get; }

        /// <summary>對話開始時觸發。</summary>
        event Action<DialogueData> DialogueStarted;

        /// <summary>對話結束時觸發。</summary>
        event Action<DialogueResult> DialogueEnded;

        /// <summary>開始對話；只在 Exploration 狀態且沒有其他對話時接受，否則回傳 false。</summary>
        bool StartDialogue(DialogueData data, UnityEngine.Object initiator = null);
    }
}
