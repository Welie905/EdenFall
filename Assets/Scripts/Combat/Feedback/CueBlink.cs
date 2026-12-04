namespace EdenFall.Combat
{
    /// <summary>
    /// 佔位提示的閃爍純邏輯（供 EditMode 測試）：進度越高閃得越快，進度滿時停止閃爍、常亮。
    /// </summary>
    public static class CueBlink
    {
        /// <summary>依進度（0～1）在最低與最高頻率之間內插的閃爍頻率（Hz）。</summary>
        public static float Frequency(float progress01, float minHz, float maxHz)
        {
            float t = progress01 < 0f ? 0f : (progress01 > 1f ? 1f : progress01);
            return minHz + (maxHz - minHz) * t;
        }

        /// <summary>把閃爍相位往前推進 <paramref name="deltaTime"/> 秒，回傳新相位（保持在 0～1）。</summary>
        public static float Advance(float phase, float deltaTime, float progress01, float minHz, float maxHz)
        {
            float next = phase + deltaTime * Frequency(progress01, minHz, maxHz);
            return next - (float)System.Math.Floor(next);
        }

        /// <summary>目前是否顯示：進度滿時常亮；否則相位前半段亮、後半段暗。</summary>
        public static bool IsVisible(float phase, float progress01)
        {
            return progress01 >= 1f || phase < 0.5f;
        }
    }
}
