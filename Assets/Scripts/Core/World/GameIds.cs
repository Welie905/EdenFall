namespace EdenFall.Core
{
    /// <summary>
    /// 關鍵道具 ID（由 <see cref="InventoryManager"/> 管理，寫入 SaveData.keyItems）。
    /// </summary>
    public static class KeyItemIds
    {
        /// <summary>【簽證申請表】：開局持有，SC003 交出。</summary>
        public const string VisaApplication = "VisaApplication";
        /// <summary>【出境簽證】：SC003 取得，SC004 交出。</summary>
        public const string ExitVisa = "ExitVisa";
    }

    /// <summary>
    /// 劇情旗標鍵（由 <see cref="StoryFlags"/> 管理；只記不對應實體或道具的劇情事實）。
    /// </summary>
    public static class StoryFlagKeys
    {
        /// <summary>SC004 反叛幫組長已擊敗。</summary>
        public const string RebelLeaderDefeated = "RebelLeaderDefeated";
        /// <summary>SC007 汽水怪 Boss 已擊敗（僅記憶體，通關不寫存檔）。</summary>
        public const string SodaBossDefeated = "SodaBossDefeated";
        /// <summary>SC002 廢品堆的老鼠已擊敗。</summary>
        public const string JunkRatsDefeated = "JunkRatsDefeated";
        /// <summary>SC002 舊木箱調查點已看過。</summary>
        public const string InvestigatedOldCrate = "Investigated_SC002_OldCrate";
    }
}
