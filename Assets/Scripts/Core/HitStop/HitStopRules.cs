namespace EdenFall.Core
{
    /// <summary>
    /// 頓幀的純邏輯（請求合併、倒數、狀態切換時是否還原 timeScale），與 Unity 物件分離，供 EditMode 測試。
    /// </summary>
    public static class HitStopRules
    {
        /// <summary>
        /// 合併新的頓幀請求：時長不疊加，取「剩餘時間」與「新時長」較長者；時間倍率取較低者（頓得較重）。
        /// 新時長不大於 0 時維持原狀。倍率限制在 0～1。
        /// </summary>
        public static void Merge(float remaining, float currentScale, float duration, float scale,
            out float mergedRemaining, out float mergedScale)
        {
            float clampedScale = Clamp01(scale);
            if (duration <= 0f)
            {
                mergedRemaining = remaining;
                mergedScale = currentScale;
                return;
            }
            if (remaining <= 0f)
            {
                mergedRemaining = duration;
                mergedScale = clampedScale;
                return;
            }
            mergedRemaining = duration > remaining ? duration : remaining;
            mergedScale = clampedScale < currentScale ? clampedScale : currentScale;
        }

        /// <summary>以真實時間（unscaled）倒數，最低為 0；負的時間差視為 0。</summary>
        public static float Tick(float remaining, float unscaledDeltaTime)
        {
            float next = remaining - (unscaledDeltaTime > 0f ? unscaledDeltaTime : 0f);
            return next > 0f ? next : 0f;
        }

        /// <summary>
        /// 頓幀中遇到全域狀態切換時，是否要由頓幀把 timeScale 還原為 1：
        /// 切到 <see cref="GameState.Paused"/> 時不還原（<see cref="GameStateManager"/> 已設為 0），其他狀態一律還原。
        /// </summary>
        public static bool ShouldRestoreOnStateChange(GameState to) => to != GameState.Paused;

        private static float Clamp01(float value)
        {
            if (value < 0f) return 0f;
            return value > 1f ? 1f : value;
        }
    }
}
