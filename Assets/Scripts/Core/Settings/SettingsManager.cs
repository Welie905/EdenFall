using System;
using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>
    /// 系統設定服務（Bootstrap 常駐）：讀寫 <c>persistentDataPath/settings.json</c> 並套用到 AudioManager。
    /// 不實作 IResettableSystem——開新局與讀檔都不會重置設定。
    /// </summary>
    public sealed class SettingsManager : MonoBehaviour
    {
        private SettingsStore _store;
        private SettingsData _data;
        private AudioManager _audio;

        /// <summary>任一設定值變更後觸發。</summary>
        public event Action SettingsChanged;

        /// <summary>目前設定（唯讀用途；修改請呼叫 Set 系列方法）。</summary>
        public SettingsData Current => _data;

        private void Awake()
        {
            _store = new SettingsStore(Application.persistentDataPath);
            _data = _store.Load();
            CoreServices.Register(this);
        }

        private void Start()
        {
            // AudioMixer.SetFloat 在 Awake 無效，必須在 Start 之後套用。
            CoreServices.TryGet(out _audio);
            ApplyAudio();
        }

        private void OnDestroy()
        {
            CoreServices.Unregister(this);
        }

        /// <summary>取得音量（0～1）。</summary>
        public float GetVolume(AudioChannel channel) => _data.GetVolume(channel);

        /// <summary>設定音量並立即套用；<paramref name="save"/> 為 true 時寫入 settings.json。</summary>
        public void SetVolume(AudioChannel channel, float linear, bool save = true)
        {
            _data.SetVolume(channel, linear);
            if (_audio != null) _audio.SetVolume(channel, _data.GetVolume(channel));
            if (save) Save();
            SettingsChanged?.Invoke();
        }

        /// <summary>將目前設定寫入 settings.json。</summary>
        public void Save()
        {
            try
            {
                _store.Save(_data);
            }
            catch (Exception e)
            {
                Debug.LogError($"[SettingsManager] 寫入 settings.json 失敗：{e.Message}");
            }
        }

        /// <summary>恢復預設值並儲存。</summary>
        public void RestoreDefaults()
        {
            _data = new SettingsData();
            ApplyAudio();
            Save();
            SettingsChanged?.Invoke();
        }

        private void ApplyAudio()
        {
            if (_audio == null) return;
            _audio.SetVolume(AudioChannel.Master, _data.masterVolume);
            _audio.SetVolume(AudioChannel.Bgm, _data.bgmVolume);
            _audio.SetVolume(AudioChannel.Sfx, _data.sfxVolume);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [ContextMenu("Debug/主音量設為 30%")]
        private void DebugSetMasterLow() => SetVolume(AudioChannel.Master, 0.3f);

        [ContextMenu("Debug/恢復預設設定")]
        private void DebugRestoreDefaults() => RestoreDefaults();

        [ContextMenu("Debug/輸出 settings.json 路徑與內容")]
        private void DebugLogSettings() => Debug.Log($"[SettingsManager] {_store.FilePath}\n{JsonUtility.ToJson(_data, true)}");
#endif
    }
}
