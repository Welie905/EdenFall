namespace EdenFall.Core
{
    /// <summary>
    /// 音效播放的純邏輯（選音檔、音高、節流、搶聲道），與 Unity 物件分離，供 EditMode 測試。
    /// </summary>
    internal static class SoundCueRules
    {
        /// <summary>
        /// 選出要播的音檔索引：0 個回傳 -1；1 個回傳 0；多個時排除上一次的索引，避免連續重複。
        /// </summary>
        public static int PickClipIndex(int clipCount, int lastIndex, float random01)
        {
            if (clipCount <= 0) return -1;
            if (clipCount == 1) return 0;

            bool excludeLast = lastIndex >= 0 && lastIndex < clipCount;
            int candidates = excludeLast ? clipCount - 1 : clipCount;
            int index = ScaleToIndex(random01, candidates);
            if (excludeLast && index >= lastIndex) index++;
            return index;
        }

        /// <summary>在 [min, max] 之間依 random01 取音高；min 大於 max 時自動對調。</summary>
        public static float PickPitch(float min, float max, float random01)
        {
            if (min > max)
            {
                float temp = min;
                min = max;
                max = temp;
            }
            return min + (max - min) * Clamp01(random01);
        }

        /// <summary>距離上次播放未滿 <paramref name="minInterval"/> 秒時回傳 true（本次略過）。</summary>
        public static bool IsThrottled(float now, float lastPlayTime, float minInterval)
        {
            return minInterval > 0f && now - lastPlayTime < minInterval;
        }

        /// <summary>選聲道：優先第一個空閒的；全忙時搶最早開始播放的那個。</summary>
        public static int PickVoice(bool[] busy, float[] startTimes)
        {
            int oldest = 0;
            for (int i = 0; i < busy.Length; i++)
            {
                if (!busy[i]) return i;
                if (startTimes[i] < startTimes[oldest]) oldest = i;
            }
            return oldest;
        }

        private static int ScaleToIndex(float random01, int count)
        {
            int index = (int)(Clamp01(random01) * count);
            return index >= count ? count - 1 : index;
        }

        private static float Clamp01(float value)
        {
            if (value < 0f) return 0f;
            return value > 1f ? 1f : value;
        }
    }
}
