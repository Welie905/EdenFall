using System;
using System.IO;
using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>顯示模式選項（存進 settings.json 的整數值，順序不可更動）。</summary>
    public enum DisplayModeOption
    {
        /// <summary>全螢幕無邊框（FullScreenWindow，預設）。</summary>
        Borderless = 0,
        /// <summary>獨佔全螢幕（ExclusiveFullScreen）。</summary>
        Exclusive = 1,
        /// <summary>視窗化（Windowed）。</summary>
        Windowed = 2,
    }

    /// <summary>
    /// 系統設定（獨立存於 settings.json，嚴禁寫入 SaveData）。
    /// v1 只有音量；v2（Phase 3）追加顯示、畫質、VSync／FPS、震動。舊檔缺欄位時保留下列初始值。
    /// </summary>
    [Serializable]
    public class SettingsData
    {
        /// <summary>目前設定格式版本。</summary>
        public const int CurrentVersion = 2;

        /// <summary>可選的 FPS 上限（0 = 無上限）；設定頁下拉選單依此順序。</summary>
        public static readonly int[] FpsCapOptions = { 60, 120, 0 };

        /// <summary>畫質檔數（對應 QualitySettings 的 Low / Medium / High）。</summary>
        public const int QualityLevelCount = 3;

        /// <summary>設定格式版本。</summary>
        public int settingsVersion = CurrentVersion;
        /// <summary>主音量 0～1。</summary>
        public float masterVolume = 1f;
        /// <summary>BGM 音量 0～1。</summary>
        public float bgmVolume = 0.8f;
        /// <summary>SFX 音量 0～1。</summary>
        public float sfxVolume = 0.8f;

        /// <summary>顯示模式（<see cref="DisplayModeOption"/> 的整數值）。</summary>
        public int displayMode = (int)DisplayModeOption.Borderless;
        /// <summary>解析度寬；0 代表螢幕原生解析度。</summary>
        public int resolutionWidth;
        /// <summary>解析度高；0 代表螢幕原生解析度。</summary>
        public int resolutionHeight;
        /// <summary>垂直同步。</summary>
        public bool vSync = true;
        /// <summary>FPS 上限（只在關閉 VSync 時生效；0 = 無上限）。</summary>
        public int fpsCap = 60;
        /// <summary>畫質等級 0=Low、1=Medium、2=High。</summary>
        public int qualityLevel = 1;
        /// <summary>戰鬥鏡頭震動。</summary>
        public bool screenShake = true;

        /// <summary>顯示模式（列舉形式）。</summary>
        public DisplayModeOption DisplayMode
        {
            get => (DisplayModeOption)displayMode;
            set => displayMode = (int)value;
        }

        /// <summary>是否使用螢幕原生解析度。</summary>
        public bool UsesNativeResolution => resolutionWidth <= 0 || resolutionHeight <= 0;

        /// <summary>將所有數值夾在合法範圍內。</summary>
        public void Sanitize()
        {
            settingsVersion = CurrentVersion;
            masterVolume = Clamp01OrDefault(masterVolume, 1f);
            bgmVolume = Clamp01OrDefault(bgmVolume, 0.8f);
            sfxVolume = Clamp01OrDefault(sfxVolume, 0.8f);
            if (!Enum.IsDefined(typeof(DisplayModeOption), displayMode)) displayMode = (int)DisplayModeOption.Borderless;
            if (resolutionWidth <= 0 || resolutionHeight <= 0)
            {
                resolutionWidth = 0;
                resolutionHeight = 0;
            }
            if (Array.IndexOf(FpsCapOptions, fpsCap) < 0) fpsCap = 60;
            qualityLevel = Mathf.Clamp(qualityLevel, 0, QualityLevelCount - 1);
        }

        /// <summary>複製一份（設定頁的草稿用）。</summary>
        public SettingsData Clone()
        {
            return (SettingsData)MemberwiseClone();
        }

        /// <summary>所有設定值是否相同（判斷設定頁是否有未儲存變更）。</summary>
        public bool ContentEquals(SettingsData other)
        {
            if (other == null) return false;
            return Mathf.Approximately(masterVolume, other.masterVolume)
                && Mathf.Approximately(bgmVolume, other.bgmVolume)
                && Mathf.Approximately(sfxVolume, other.sfxVolume)
                && DisplayEquals(other)
                && vSync == other.vSync
                && fpsCap == other.fpsCap
                && qualityLevel == other.qualityLevel
                && screenShake == other.screenShake;
        }

        /// <summary>顯示模式與解析度是否相同（變更這兩項才需要 15 秒確認）。</summary>
        public bool DisplayEquals(SettingsData other)
        {
            return other != null
                && displayMode == other.displayMode
                && resolutionWidth == other.resolutionWidth
                && resolutionHeight == other.resolutionHeight;
        }

        /// <summary>把 <paramref name="source"/> 的顯示模式與解析度複製過來。</summary>
        public void CopyDisplayFrom(SettingsData source)
        {
            if (source == null) return;
            displayMode = source.displayMode;
            resolutionWidth = source.resolutionWidth;
            resolutionHeight = source.resolutionHeight;
        }

        /// <summary>取得指定頻道音量。</summary>
        public float GetVolume(AudioChannel channel)
        {
            switch (channel)
            {
                case AudioChannel.Bgm: return bgmVolume;
                case AudioChannel.Sfx: return sfxVolume;
                default: return masterVolume;
            }
        }

        /// <summary>設定指定頻道音量（夾在 0～1）。</summary>
        public void SetVolume(AudioChannel channel, float value)
        {
            float clamped = Mathf.Clamp01(value);
            switch (channel)
            {
                case AudioChannel.Bgm: bgmVolume = clamped; break;
                case AudioChannel.Sfx: sfxVolume = clamped; break;
                default: masterVolume = clamped; break;
            }
        }

        private static float Clamp01OrDefault(float value, float fallback)
        {
            return float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp01(value);
        }
    }

    /// <summary>
    /// settings.json 的純檔案層：讀不到或損毀時回傳預設值，寫入採原子寫入。
    /// </summary>
    public sealed class SettingsStore
    {
        /// <summary>設定檔名。</summary>
        public const string FileName = "settings.json";

        /// <summary>設定檔完整路徑。</summary>
        public string FilePath { get; }

        /// <summary>以所在目錄建立。</summary>
        public SettingsStore(string directory)
        {
            FilePath = Path.Combine(directory, FileName);
        }

        /// <summary>讀取設定；檔案不存在或損毀時回傳預設值（損毀會輸出警告）。</summary>
        public SettingsData Load()
        {
            var data = new SettingsData();
            if (!File.Exists(FilePath)) return data;
            try
            {
                string json = File.ReadAllText(FilePath);
                if (!string.IsNullOrWhiteSpace(json)) JsonUtility.FromJsonOverwrite(json, data);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SettingsStore] settings.json 無法讀取，改用預設值：{e.Message}");
                data = new SettingsData();
            }
            data.Sanitize();
            return data;
        }

        /// <summary>原子寫入設定。</summary>
        public void Save(SettingsData data)
        {
            data.Sanitize();
            AtomicFile.WriteAllText(FilePath, JsonUtility.ToJson(data, true));
        }
    }
}
