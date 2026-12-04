using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>三組可調音量（對應 AudioMixer 暴露參數）。</summary>
    public enum AudioChannel
    {
        /// <summary>主音量。</summary>
        Master,
        /// <summary>背景音樂。</summary>
        Bgm,
        /// <summary>音效。</summary>
        Sfx,
    }

    /// <summary>音量換算（純函式，供測試）。</summary>
    public static class VolumeMath
    {
        /// <summary>最小線性音量，避免 Log10(0)。</summary>
        public const float MinLinear = 0.0001f;

        /// <summary>0～1 線性音量轉為 AudioMixer dB 值（0 → -80 dB，1 → 0 dB）。</summary>
        public static float LinearToDecibels(float linear)
        {
            return Mathf.Log10(Mathf.Max(MinLinear, Mathf.Clamp01(linear))) * 20f;
        }
    }
}
