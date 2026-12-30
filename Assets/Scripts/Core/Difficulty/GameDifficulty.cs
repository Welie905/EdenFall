using System;

namespace EdenFall.Core
{
    /// <summary>遊戲難度等級。</summary>
    public enum GameDifficulty
    {
        /// <summary>一般模式：原版節奏、無限補給點。</summary>
        Normal = 0,
        /// <summary>困難模式：敵人高階狀態機、傷害提升、補給點一次性（戰敗重生還原）。</summary>
        Hard = 1,
    }

    /// <summary>
    /// 難度數值與顯示純邏輯（不依賴 Unity 物件，供 EditMode 測試）：
    /// 集中管理困難模式傷害倍率、存檔欄位防呆與 UI 顯示字串，避免散落硬編碼。
    /// </summary>
    public static class DifficultyRules
    {
        /// <summary>一般模式敵人基礎攻擊倍率。</summary>
        public const float NormalEnemyAttackMultiplier = 1.0f;

        /// <summary>困難模式敵人基礎攻擊倍率（套用在敵人 Atk 上，實際扣血約 +35%～42%）。</summary>
        public const float HardEnemyAttackMultiplier = 1.3f;

        /// <summary>取得對應難度的敵人攻擊倍率。</summary>
        public static float EnemyAttackMultiplier(GameDifficulty difficulty)
        {
            return difficulty == GameDifficulty.Hard ? HardEnemyAttackMultiplier : NormalEnemyAttackMultiplier;
        }

        /// <summary>將存檔內的整數值安全轉回合法難度（舊存檔缺欄位為 0 → 一般；未知值退回一般）。</summary>
        public static GameDifficulty Normalize(int rawValue)
        {
            return rawValue == (int)GameDifficulty.Hard ? GameDifficulty.Hard : GameDifficulty.Normal;
        }

        /// <summary>在一般與困難之間雙向切換。</summary>
        public static GameDifficulty Toggle(GameDifficulty current)
        {
            return current == GameDifficulty.Hard ? GameDifficulty.Normal : GameDifficulty.Hard;
        }

        /// <summary>完整顯示名稱（供介面標題、暫停選單、結算畫面使用）。</summary>
        public static string DisplayName(GameDifficulty difficulty)
        {
            return difficulty == GameDifficulty.Hard ? "困難模式" : "一般模式";
        }

        /// <summary>簡短標籤（供存檔卡片使用）。</summary>
        public static string ShortTag(GameDifficulty difficulty)
        {
            return difficulty == GameDifficulty.Hard ? "[困難]" : "[一般]";
        }
    }
}
