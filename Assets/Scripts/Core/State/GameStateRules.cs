namespace EdenFall.Core
{
    /// <summary>
    /// 全域狀態機的純規則表（合法轉換、各狀態的輸入模式、可否暫停／手動存檔）。
    /// 不依賴 Unity 物件，供 EditMode 測試直接驗證（docs/00_ARCHITECTURE.md §5、§5.1）。
    /// </summary>
    public static class GameStateRules
    {
        /// <summary>
        /// 判斷 <paramref name="from"/> → <paramref name="to"/> 是否合法。
        /// <paramref name="pausedFrom"/> 僅在 <paramref name="from"/> 為 <see cref="GameState.Paused"/> 時使用，代表進入暫停前的狀態。
        /// </summary>
        public static bool IsTransitionAllowed(GameState from, GameState to, GameState pausedFrom)
        {
            if (from == to) return false;

            switch (from)
            {
                case GameState.Title:
                    return to == GameState.Transitioning;
                case GameState.Exploration:
                    return to == GameState.Dialogue || to == GameState.Transitioning || to == GameState.Paused;
                case GameState.Dialogue:
                    return to == GameState.Exploration || to == GameState.Transitioning;
                case GameState.Transitioning:
                    return to == GameState.Exploration || to == GameState.Combat || to == GameState.Title || to == GameState.Ending;
                case GameState.Combat:
                    return to == GameState.Paused || to == GameState.Transitioning;
                case GameState.Paused:
                    return to == GameState.Transitioning || (IsPausable(pausedFrom) && to == pausedFrom);
                case GameState.Ending:
                    return to == GameState.Transitioning;
                default:
                    return false;
            }
        }

        /// <summary>該狀態是否允許按 ESC 進入暫停（只有 Exploration 與 Combat）。</summary>
        public static bool IsPausable(GameState state)
        {
            return state == GameState.Exploration || state == GameState.Combat;
        }

        /// <summary>
        /// 該狀態下可否手動存檔：只有「從 Exploration 進入的 Paused」可以。
        /// </summary>
        public static bool CanManualSave(GameState state, GameState pausedFrom)
        {
            return state == GameState.Paused && pausedFrom == GameState.Exploration;
        }

        /// <summary>該狀態應啟用的輸入模式。</summary>
        public static InputMode InputModeFor(GameState state)
        {
            switch (state)
            {
                case GameState.Exploration:
                    return InputMode.Exploration;
                case GameState.Combat:
                    return InputMode.Combat;
                case GameState.Transitioning:
                    return InputMode.Disabled;
                case GameState.Title:
                case GameState.Dialogue:
                case GameState.Paused:
                case GameState.Ending:
                default:
                    return InputMode.UI;
            }
        }
    }
}
