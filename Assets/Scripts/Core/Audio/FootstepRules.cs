namespace EdenFall.Core
{
    /// <summary>
    /// 腳步與落地音效的純邏輯（依移動距離累計步距、依下落速度判定落地），與 Unity 物件分離，供 EditMode 測試。
    /// </summary>
    public static class FootstepRules
    {
        /// <summary>
        /// 累計移動距離：累計值達到 <paramref name="strideLength"/> 時 <paramref name="step"/> 為 true，並扣掉步距（一次最多一步）。
        /// 步距不大於 0 或距離不大於 0 時不出步。回傳新的累計值。
        /// </summary>
        public static float Advance(float accumulated, float distance, float strideLength, out bool step)
        {
            step = false;
            if (strideLength <= 0f || distance <= 0f) return accumulated;

            accumulated += distance;
            if (accumulated < strideLength) return accumulated;

            step = true;
            accumulated -= strideLength;
            // 單幀移動超過一個步距（例如卡頓）時不連發，剩餘量限制在一步以內。
            return accumulated >= strideLength ? accumulated % strideLength : accumulated;
        }

        /// <summary>重新起步時的初始累計值：步距 × 比例（0～1），讓第一步比完整步距更快出現。</summary>
        public static float StartValue(float strideLength, float firstStepFraction)
        {
            if (strideLength <= 0f) return 0f;
            float fraction = firstStepFraction < 0f ? 0f : firstStepFraction > 1f ? 1f : firstStepFraction;
            return strideLength * fraction;
        }

        /// <summary>落地時的最大下落速度（正值，公尺／秒）達到門檻才播落地音，避免小台階也出聲。</summary>
        public static bool ShouldPlayLanding(float peakFallSpeed, float threshold)
        {
            return peakFallSpeed > 0f && peakFallSpeed >= threshold;
        }
    }
}
