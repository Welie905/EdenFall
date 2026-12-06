using System;

namespace EdenFall.UI
{
    /// <summary>
    /// 顯示設定變更後的確認倒數（純 C#，供 EditMode 測試）：開始後若在期限內沒有確認，
    /// <see cref="Tick"/> 回傳 true 一次，呼叫端據此還原。用不受暫停影響的真實時間推進。
    /// </summary>
    public sealed class ResolutionConfirmTimer
    {
        private float _remaining;

        /// <summary>是否倒數中。</summary>
        public bool IsRunning { get; private set; }

        /// <summary>剩餘秒數。</summary>
        public float Remaining => IsRunning ? _remaining : 0f;

        /// <summary>剩餘整秒（無條件進位，給倒數文字用）。</summary>
        public int RemainingWholeSeconds => (int)Math.Ceiling(Remaining);

        /// <summary>開始（或重新開始）倒數。</summary>
        public void Start(float seconds)
        {
            _remaining = Math.Max(0f, seconds);
            IsRunning = true;
        }

        /// <summary>推進倒數；剛好到期的那一次回傳 true 並停止。</summary>
        public bool Tick(float deltaTime)
        {
            if (!IsRunning) return false;
            _remaining -= Math.Max(0f, deltaTime);
            if (_remaining > 0f) return false;
            _remaining = 0f;
            IsRunning = false;
            return true;
        }

        /// <summary>停止倒數（玩家已確認或已手動還原）。</summary>
        public void Stop()
        {
            IsRunning = false;
            _remaining = 0f;
        }
    }

    /// <summary>設定頁的顯示文字格式化（純函式）。</summary>
    public static class SettingsMenuText
    {
        /// <summary>0～1 音量轉為百分比文字，例如 0.8 → "80%"。</summary>
        public static string Percent(float value01)
        {
            int percent = (int)Math.Round(Math.Max(0f, Math.Min(1f, value01)) * 100f, MidpointRounding.AwayFromZero);
            return percent + "%";
        }

        /// <summary>FPS 上限選項文字（0 = 無上限）。</summary>
        public static string FpsCap(int fpsCap, string unlimitedText)
        {
            return fpsCap <= 0 ? unlimitedText : fpsCap.ToString();
        }

        /// <summary>解析度選項文字；<paramref name="isNative"/> 時加上原生標記。</summary>
        public static string Resolution(int width, int height, bool isNative, string nativeSuffix)
        {
            string text = width + " × " + height;
            return isNative ? text + nativeSuffix : text;
        }

        /// <summary>套用倒數訊息：{0} 會被替換成剩餘秒數。</summary>
        public static string Countdown(string format, int seconds)
        {
            return string.IsNullOrEmpty(format) ? seconds.ToString() : string.Format(format, seconds);
        }
    }
}
