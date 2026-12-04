using System;
using System.IO;
using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>
    /// 系統設定（獨立存於 settings.json，嚴禁寫入 SaveData）。Phase 1 只有音量；
    /// Phase 3 追加顯示、畫質、FPS、震動欄位時沿用此類別，舊檔缺欄位會保留初始值。
    /// </summary>
    [Serializable]
    public class SettingsData
    {
        /// <summary>目前設定格式版本。</summary>
        public const int CurrentVersion = 1;

        /// <summary>設定格式版本。</summary>
        public int settingsVersion = CurrentVersion;
        /// <summary>主音量 0～1。</summary>
        public float masterVolume = 1f;
        /// <summary>BGM 音量 0～1。</summary>
        public float bgmVolume = 0.8f;
        /// <summary>SFX 音量 0～1。</summary>
        public float sfxVolume = 0.8f;

        /// <summary>將所有數值夾在合法範圍內。</summary>
        public void Sanitize()
        {
            settingsVersion = CurrentVersion;
            masterVolume = Clamp01OrDefault(masterVolume, 1f);
            bgmVolume = Clamp01OrDefault(bgmVolume, 0.8f);
            sfxVolume = Clamp01OrDefault(sfxVolume, 0.8f);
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
