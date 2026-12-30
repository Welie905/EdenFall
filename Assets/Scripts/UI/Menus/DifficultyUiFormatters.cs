using EdenFall.Core;

namespace EdenFall.UI
{
    /// <summary>
    /// 存檔卡片與暫停選單難度文字格式化（純 C#，供 EditMode 測試）。
    /// </summary>
    public static class LoadSaveFormatter
    {
        /// <summary>於存檔卡片區域名稱前加上難度標籤（例：[困難] 邊緣區）。</summary>
        public static string FormatCard(SaveData data, string cardFormat)
        {
            if (data == null) return string.Empty;
            GameDifficulty difficulty = DifficultyRules.Normalize(data.difficulty);
            string labeledScene = $"{DifficultyRules.ShortTag(difficulty)} {data.sceneDisplayName}";
            return string.Format(cardFormat, labeledScene, data.displayTimestamp, data.playerHp);
        }
    }

    /// <summary>暫停選單難度切換按鈕的文字格式化（純 C#，供 EditMode 測試）。</summary>
    public static class PauseDifficultyFormatter
    {
        /// <summary>格式化暫停選單難度切換按鈕文字。</summary>
        public static string FormatButton(GameDifficulty current, string format)
        {
            string pattern = string.IsNullOrEmpty(format) ? "難度：{0}（點擊切換）" : format;
            return string.Format(pattern, DifficultyRules.DisplayName(current));
        }
    }
}
