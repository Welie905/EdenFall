namespace EdenFall.Core
{
    /// <summary>
    /// 全域 7 態主狀態（規格見 docs/00_ARCHITECTURE.md §5）。
    /// </summary>
    public enum GameState
    {
        /// <summary>標題畫面。</summary>
        Title,
        /// <summary>3D 探索自由活動。</summary>
        Exploration,
        /// <summary>對話進行中，鎖探索與存檔。</summary>
        Dialogue,
        /// <summary>傳送、進出戰、讀檔等過場中，停用所有輸入。</summary>
        Transitioning,
        /// <summary>2D 戰鬥中。</summary>
        Combat,
        /// <summary>ESC 暫停（記錄 PreviousState）。</summary>
        Paused,
        /// <summary>Boss 勝利後的通關結算畫面。</summary>
        Ending,
    }

    /// <summary>
    /// InputReader 依狀態啟用的輸入模式；<see cref="Disabled"/> 代表停用所有 Action Map。
    /// </summary>
    public enum InputMode
    {
        /// <summary>停用所有 Map。</summary>
        Disabled,
        /// <summary>啟用 UI Map。</summary>
        UI,
        /// <summary>啟用 Exploration Map。</summary>
        Exploration,
        /// <summary>啟用 Combat Map。</summary>
        Combat,
    }
}
