using System.Text;
using EdenFall.Core;

namespace EdenFall.UI
{
    /// <summary>
    /// Debug 面板的純邏輯（供 EditMode 測試）：敵人狀態行、跳關目標循環。
    /// </summary>
    internal static class DebugPanelFormatter
    {
        /// <summary>攻擊權持有標記。</summary>
        public const string TokenMark = "◆";

        /// <summary>
        /// 敵人一行：「◆ 名稱  HP a/b  Def d  破甲  淋濕 x.xs  階段」。
        /// <paramref name="hasToken"/> 為 true 時行首加 <see cref="TokenMark"/>，否則以全形空白對齊。
        /// </summary>
        public static string EnemyLine(in EnemyHudEntry entry, bool hasToken)
        {
            EnemyHudStatus s = entry.Status;
            var sb = new StringBuilder();
            sb.Append(hasToken ? TokenMark : "　").Append(' ');
            sb.Append(s.DisplayName).Append("  HP ").Append(s.Hp).Append('/').Append(s.MaxHp);
            if (s.EffectiveDefense >= 0) sb.Append("  Def ").Append(s.EffectiveDefense);
            if (s.ArmorBroken) sb.Append("  破甲");
            if (entry.WetRemaining > 0f) sb.Append("  淋濕 ").Append(entry.WetRemaining.ToString("0.0")).Append('s');
            switch (entry.BossPhase)
            {
                case BossHudPhase.One: sb.Append("  第一階段"); break;
                case BossHudPhase.Roar: sb.Append("  咆哮中"); break;
                case BossHudPhase.Two: sb.Append("  第二階段"); break;
            }
            return sb.ToString();
        }

        /// <summary>在 0～<paramref name="count"/>-1 之間循環移動索引（count ≤ 0 時回傳 0）。</summary>
        public static int Cycle(int index, int delta, int count)
        {
            if (count <= 0) return 0;
            int next = (index + delta) % count;
            return next < 0 ? next + count : next;
        }
    }
}
