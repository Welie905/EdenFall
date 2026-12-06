using System;
using System.Collections.Generic;
using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>
    /// 系統設定服務（Bootstrap 常駐）：讀寫 <c>persistentDataPath/settings.json</c>，並套用到 AudioManager、
    /// QualitySettings（畫質、VSync）、<c>Application.targetFrameRate</c>（FPS 上限）與 Screen（顯示模式、解析度）。
    /// 不實作 IResettableSystem——開新局與讀檔都不會重置設定。
    /// <para>
    /// 「已儲存」（<see cref="Current"/>）與「目前套用中」（<see cref="Applied"/>）分開：設定頁先以
    /// <see cref="ApplyPreview"/>／<see cref="ApplyDisplay"/> 即時預覽，按儲存才 <see cref="Commit"/> 寫檔，
    /// 放棄則 <see cref="RevertToSaved"/>。
    /// </para>
    /// </summary>
    public sealed class SettingsManager : MonoBehaviour
    {
        private SettingsStore _store;
        private SettingsData _data;
        private SettingsData _applied;
        private AudioManager _audio;

        /// <summary>任一設定值儲存或變更後觸發（預覽不觸發）。</summary>
        public event Action SettingsChanged;

        /// <summary>已儲存的設定（唯讀用途；修改請呼叫 Set／Commit 系列方法）。</summary>
        public SettingsData Current => _data;

        /// <summary>目前實際套用中的設定（含設定頁的預覽值）。</summary>
        public SettingsData Applied => _applied;

        /// <summary>戰鬥鏡頭震動是否開啟（讀套用中的值，設定頁切換立即生效）。</summary>
        public bool ScreenShakeEnabled => _applied == null || _applied.screenShake;

        /// <summary>設定檔完整路徑（Debug 顯示用）。</summary>
        public string FilePath => _store != null ? _store.FilePath : string.Empty;

        private void Awake()
        {
            _store = new SettingsStore(Application.persistentDataPath);
            _data = _store.Load();
            _applied = _data.Clone();
            CoreServices.Register(this);
        }

        private void Start()
        {
            // AudioMixer.SetFloat 在 Awake 無效，必須在 Start 之後套用。
            CoreServices.TryGet(out _audio);
            ApplyPreview(_data);
            ApplyDisplay(_data);
        }

        private void OnDestroy()
        {
            CoreServices.Unregister(this);
        }

        // ------------------------------------------------------------------ 音量（Phase 1 介面，DebugHotkeys 使用）

        /// <summary>取得音量（0～1）。</summary>
        public float GetVolume(AudioChannel channel) => _data.GetVolume(channel);

        /// <summary>設定音量並立即套用；<paramref name="save"/> 為 true 時寫入 settings.json。</summary>
        public void SetVolume(AudioChannel channel, float linear, bool save = true)
        {
            _data.SetVolume(channel, linear);
            _applied.SetVolume(channel, linear);
            if (_audio != null) _audio.SetVolume(channel, _data.GetVolume(channel));
            if (save) Save();
            SettingsChanged?.Invoke();
        }

        // ------------------------------------------------------------------ 預覽／儲存／還原

        /// <summary>
        /// 即時套用音量、畫質、VSync、FPS 上限與震動（不含顯示模式與解析度，也不寫檔）。
        /// </summary>
        public void ApplyPreview(SettingsData preview)
        {
            if (preview == null) return;
            SettingsData previous = _applied;
            _applied = preview.Clone();
            _applied.CopyDisplayFrom(previous);
            ApplyAudio(_applied);
            // 拖動音量滑桿會每幀呼叫本方法；畫面設定沒變時不重設，也不洗日誌。
            if (!_graphicsApplied || !GraphicsEquals(previous, _applied)) ApplyGraphics(_applied);
        }

        private bool _graphicsApplied;

        private static bool GraphicsEquals(SettingsData a, SettingsData b)
        {
            return a.qualityLevel == b.qualityLevel && a.vSync == b.vSync && a.fpsCap == b.fpsCap && a.screenShake == b.screenShake;
        }

        /// <summary>套用顯示模式與解析度（不寫檔；設定頁負責 15 秒確認）。</summary>
        public void ApplyDisplay(SettingsData display)
        {
            if (display == null) return;
            _applied.CopyDisplayFrom(display);
            Vector2Int native = NativeResolution;
            Vector2Int size = DisplaySettingsMath.ResolveResolution(display.resolutionWidth, display.resolutionHeight, GetResolutionOptions(), native);
            FullScreenMode mode = DisplaySettingsMath.ToFullScreenMode(display.DisplayMode);
            Screen.SetResolution(size.x, size.y, mode);
            Log($"套用顯示：{size.x}×{size.y} {mode}（設定值 {(display.UsesNativeResolution ? "原生" : $"{display.resolutionWidth}×{display.resolutionHeight}")}）");
        }

        /// <summary>把草稿存為正式設定：全部套用並寫入 settings.json。</summary>
        public void Commit(SettingsData draft)
        {
            if (draft == null) return;
            bool displayChanged = !draft.DisplayEquals(_applied);
            _data = draft.Clone();
            _data.Sanitize();
            ApplyPreview(_data);
            if (displayChanged) ApplyDisplay(_data);
            Save();
            Log($"已儲存 settings.json\n{JsonUtility.ToJson(_data, true)}");
            SettingsChanged?.Invoke();
        }

        /// <summary>放棄預覽，回到已儲存的設定（顯示設定有差異時一併還原）。</summary>
        public void RevertToSaved()
        {
            bool displayChanged = !_data.DisplayEquals(_applied);
            ApplyPreview(_data);
            if (displayChanged) ApplyDisplay(_data);
            Log("放棄未儲存的變更，回到已儲存設定");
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
            Commit(new SettingsData());
        }

        // ------------------------------------------------------------------ 查詢

        /// <summary>螢幕原生解析度。</summary>
        public Vector2Int NativeResolution
        {
            get
            {
                Display main = Display.main;
                if (main != null && main.systemWidth > 0 && main.systemHeight > 0) return new Vector2Int(main.systemWidth, main.systemHeight);
                Resolution current = Screen.currentResolution;
                return new Vector2Int(current.width, current.height);
            }
        }

        /// <summary>設定頁可選的解析度（16:9，由小到大，含原生）。</summary>
        public List<Vector2Int> GetResolutionOptions()
        {
            Resolution[] supported = Screen.resolutions;
            var sizes = new List<Vector2Int>(supported.Length);
            foreach (Resolution r in supported) sizes.Add(new Vector2Int(r.width, r.height));
            return DisplaySettingsMath.FilterResolutions(sizes, NativeResolution);
        }

        // ------------------------------------------------------------------ 套用

        private void ApplyAudio(SettingsData data)
        {
            if (_audio == null) return;
            _audio.SetVolume(AudioChannel.Master, data.masterVolume);
            _audio.SetVolume(AudioChannel.Bgm, data.bgmVolume);
            _audio.SetVolume(AudioChannel.Sfx, data.sfxVolume);
        }

        private void ApplyGraphics(SettingsData data)
        {
            // 切換畫質會把 vSyncCount 重設成該檔的值，所以畫質要先套、VSync 後套。
            int level = Mathf.Clamp(data.qualityLevel, 0, QualitySettings.names.Length - 1);
            if (QualitySettings.GetQualityLevel() != level) QualitySettings.SetQualityLevel(level, true);
            QualitySettings.vSyncCount = DisplaySettingsMath.VSyncCount(data.vSync);
            Application.targetFrameRate = DisplaySettingsMath.TargetFrameRate(data.vSync, data.fpsCap);
            _graphicsApplied = true;
            Log($"套用畫面：畫質 {QualitySettings.names[level]}、VSync {(data.vSync ? "開" : "關")}、targetFrameRate {Application.targetFrameRate}、震動 {(data.screenShake ? "開" : "關")}");
        }

        private static void Log(string message)
        {
#if UNITY_EDITOR || DEBUG
            Debug.Log($"[Settings] {message}");
#endif
        }

#if UNITY_EDITOR || DEBUG
        [ContextMenu("Debug/主音量設為 30%")]
        private void DebugSetMasterLow() => SetVolume(AudioChannel.Master, 0.3f);

        [ContextMenu("Debug/恢復預設設定")]
        private void DebugRestoreDefaults() => RestoreDefaults();

        [ContextMenu("Debug/輸出 settings.json 路徑與內容")]
        private void DebugLogSettings() => Debug.Log($"[SettingsManager] {_store.FilePath}\n{JsonUtility.ToJson(_data, true)}");
#endif
    }
}
