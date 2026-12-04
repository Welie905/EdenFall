namespace EdenFall.Core
{
    /// <summary>
    /// Session 重置契約（docs/00_ARCHITECTURE.md §6.2）：Bootstrap 常駐系統實作此介面，
    /// 由 <c>GameBootstrap</c> 在「開始新遊戲」「讀檔取代」「存檔」時統一呼叫。
    /// </summary>
    public interface IResettableSystem
    {
        /// <summary>開始新遊戲：恢復初始值並清空上一輪記憶體狀態。</summary>
        void ResetSession();

        /// <summary>讀檔取代：以存檔內容覆蓋自身狀態。</summary>
        void ApplySaveData(SaveData data);

        /// <summary>存檔：把自身負責的欄位寫入 <paramref name="data"/>。</summary>
        void CaptureSaveData(SaveData data);
    }
}
