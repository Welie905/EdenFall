using System;

namespace EdenFall.Core
{
    /// <summary>
    /// 全域狀態機的純邏輯核心：持有目前狀態與暫停前狀態，依 <see cref="GameStateRules"/> 拒絕非法轉換。
    /// 不碰 timeScale 與輸入，由 <see cref="GameStateManager"/> 包裝；可直接 EditMode 測試。
    /// </summary>
    public sealed class GameStateMachine
    {
        /// <summary>目前狀態。</summary>
        public GameState Current { get; private set; }

        /// <summary>進入 Paused 之前的狀態（只會是 Exploration 或 Combat）；非暫停時保留上一次的值。</summary>
        public GameState PausedFrom { get; private set; }

        /// <summary>狀態成功切換後觸發（舊狀態, 新狀態）。</summary>
        public event Action<GameState, GameState> StateChanged;

        /// <summary>以指定初始狀態建立（Bootstrap 啟動時為 Transitioning）。</summary>
        public GameStateMachine(GameState initial)
        {
            Current = initial;
            PausedFrom = GameState.Exploration;
        }

        /// <summary>嘗試切換至 <paramref name="next"/>；非法時回傳 false 且不改變狀態。</summary>
        public bool TryChange(GameState next)
        {
            if (!GameStateRules.IsTransitionAllowed(Current, next, PausedFrom)) return false;

            GameState previous = Current;
            if (next == GameState.Paused) PausedFrom = previous;
            Current = next;
            StateChanged?.Invoke(previous, next);
            return true;
        }

        /// <summary>從 Paused 恢復到暫停前的狀態。</summary>
        public bool TryResume()
        {
            return Current == GameState.Paused && TryChange(PausedFrom);
        }
    }
}
