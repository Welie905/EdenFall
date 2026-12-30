using EdenFall.Core;
using EdenFall.UI;
using NUnit.Framework;

namespace EdenFall.Tests.EditMode
{
    /// <summary>
    /// 節點 3 驗證：存檔難度標籤、暫停雙向切換顯示文字、結算畫面難度呈現。
    /// </summary>
    public class DifficultyUiTests
    {
        [Test]
        public void LoadSaveFormatter_PrefixesDifficultyTag()
        {
            var hardSave = new SaveData
            {
                sceneDisplayName = "汽水工廠",
                displayTimestamp = "2026/12/30 15:30",
                playerHp = 82,
                difficulty = (int)GameDifficulty.Hard,
            };
            string hardText = LoadSaveFormatter.FormatCard(hardSave, "{0}\n{1}\nHP {2}");
            Assert.AreEqual("[困難] 汽水工廠\n2026/12/30 15:30\nHP 82", hardText);

            var legacySave = new SaveData
            {
                sceneDisplayName = "主角家",
                displayTimestamp = "2026/12/20 10:00",
                playerHp = 100,
                difficulty = 0,
            };
            string normalText = LoadSaveFormatter.FormatCard(legacySave, "{0}\n{1}\nHP {2}");
            Assert.AreEqual("[一般] 主角家\n2026/12/20 10:00\nHP 100", normalText);
        }

        [Test]
        public void PauseDifficultyFormatter_ShowsCurrentModeAndSwitchHint()
        {
            Assert.AreEqual("難度：一般模式（點擊切換）",
                PauseDifficultyFormatter.FormatButton(GameDifficulty.Normal, "難度：{0}（點擊切換）"));
            Assert.AreEqual("難度：困難模式（點擊切換）",
                PauseDifficultyFormatter.FormatButton(GameDifficulty.Hard, "難度：{0}（點擊切換）"));
        }

        [Test]
        public void EndingSummaryFormatter_DisplaysDifficultyInTitleAndBody()
        {
            Assert.AreEqual("通關！（困難模式）", EndingSummaryFormatter.FormatTitle("通關！", GameDifficulty.Hard));
            Assert.AreEqual("通關！（一般模式）", EndingSummaryFormatter.FormatTitle("通關！", GameDifficulty.Normal));
            string body = EndingSummaryFormatter.PrependDifficulty("成功擊敗了汽水怪！", GameDifficulty.Hard);
            StringAssert.StartsWith("難度　困難模式\n成功擊敗了汽水怪！", body);
        }
    }
}
