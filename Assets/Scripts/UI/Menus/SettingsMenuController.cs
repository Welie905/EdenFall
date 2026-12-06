using System;
using System.Collections;
using System.Collections.Generic;
using EdenFall.Core;
using TMPro;
using UnityEngine;

namespace EdenFall.UI
{
    /// <summary>
    /// 共用設定面板（常駐 Canvas，Title 與暫停選單共用，註冊至 CoreServices）：
    /// 音效（Master／BGM／SFX）、畫面（顯示模式、解析度、VSync、FPS 上限、畫質）、操作（按鍵一覽、螢幕震動）。
    /// <para>
    /// 所有調整先存在草稿並即時預覽（<see cref="SettingsManager.ApplyPreview"/>），按「儲存」才寫入 settings.json。
    /// 改顯示模式或解析度後彈出確認倒數，期限內沒按「保留」就自動還原（防黑屏）。
    /// 有未儲存變更時按返回會詢問是否儲存；「不儲存」會回到已儲存的設定。
    /// </para>
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class SettingsMenuController : MonoBehaviour
    {
        [Header("分頁")]
        [SerializeField, Tooltip("「音效」分頁按鈕。")]
        private UnityEngine.UI.Button audioTabButton;

        [SerializeField, Tooltip("「畫面」分頁按鈕。")]
        private UnityEngine.UI.Button displayTabButton;

        [SerializeField, Tooltip("「操作」分頁按鈕。")]
        private UnityEngine.UI.Button controlsTabButton;

        [SerializeField, Tooltip("音效分頁內容。")]
        private GameObject audioPage;

        [SerializeField, Tooltip("畫面分頁內容。")]
        private GameObject displayPage;

        [SerializeField, Tooltip("操作分頁內容。")]
        private GameObject controlsPage;

        [Header("音效")]
        [SerializeField, Tooltip("主音量滑桿（0～1）。")]
        private UnityEngine.UI.Slider masterSlider;

        [SerializeField, Tooltip("BGM 音量滑桿（0～1）。")]
        private UnityEngine.UI.Slider bgmSlider;

        [SerializeField, Tooltip("SFX 音量滑桿（0～1）。")]
        private UnityEngine.UI.Slider sfxSlider;

        [SerializeField, Tooltip("主音量百分比文字（可空）。")]
        private TMP_Text masterValueText;

        [SerializeField, Tooltip("BGM 音量百分比文字（可空）。")]
        private TMP_Text bgmValueText;

        [SerializeField, Tooltip("SFX 音量百分比文字（可空）。")]
        private TMP_Text sfxValueText;

        [Header("畫面")]
        [SerializeField, Tooltip("顯示模式下拉選單（選項由程式填入）。")]
        private TMP_Dropdown displayModeDropdown;

        [SerializeField, Tooltip("解析度下拉選單（選項由程式依螢幕支援的 16:9 解析度填入）。")]
        private TMP_Dropdown resolutionDropdown;

        [SerializeField, Tooltip("垂直同步開關。")]
        private UnityEngine.UI.Toggle vSyncToggle;

        [SerializeField, Tooltip("FPS 上限下拉選單（VSync 開啟時反灰）。")]
        private TMP_Dropdown fpsCapDropdown;

        [SerializeField, Tooltip("畫質下拉選單（低／中／高）。")]
        private TMP_Dropdown qualityDropdown;

        [Header("操作")]
        [SerializeField, Tooltip("螢幕震動開關。")]
        private UnityEngine.UI.Toggle screenShakeToggle;

        [SerializeField, Tooltip("按鍵一覽：切到「3D 探索」頁的按鈕。")]
        private UnityEngine.UI.Button explorationKeysButton;

        [SerializeField, Tooltip("按鍵一覽：切到「2D 戰鬥」頁的按鈕。")]
        private UnityEngine.UI.Button combatKeysButton;

        [SerializeField, Tooltip("按鍵一覽內容文字。")]
        private TMP_Text keyMapText;

        [SerializeField, TextArea(6, 12), Tooltip("3D 探索按鍵一覽（docs/01 §4）。")]
        private string explorationKeyMap =
            "WASD　移動\nSpace　跳躍\nF　互動／拾取\n左鍵（按住）　投擲瞄準，放開擲出\n右鍵　取消投擲\nQ　飲用補品\nESC　暫停選單";

        [SerializeField, TextArea(6, 12), Tooltip("2D 戰鬥按鍵一覽（docs/02 §1）。")]
        private string combatKeyMap =
            "A / D　移動\nSpace　跳躍\nShift　閃避\n左鍵　普攻（按住蓄力重擊）\n右鍵　格擋（按下 0.2 秒內為完美格擋）\nQ　飲用補品\nESC　暫停選單";

        [Header("底部按鈕")]
        [SerializeField, Tooltip("儲存按鈕。")]
        private UnityEngine.UI.Button saveButton;

        [SerializeField, Tooltip("恢復預設設定按鈕。")]
        private UnityEngine.UI.Button restoreDefaultsButton;

        [SerializeField, Tooltip("返回按鈕。")]
        private UnityEngine.UI.Button backButton;

        [Header("共用元件")]
        [SerializeField, Tooltip("二次確認彈窗（常駐）。")]
        private ConfirmDialog confirmDialog;

        [SerializeField, Tooltip("提示訊息（可空）。")]
        private ToastNotifier toast;

        [Header("文字與參數")]
        [SerializeField, Tooltip("顯示模式選項文字，順序對應：全螢幕無邊框、獨佔全螢幕、視窗化。")]
        private string[] displayModeNames = { "全螢幕無邊框", "獨佔全螢幕", "視窗化" };

        [SerializeField, Tooltip("畫質選項文字，順序對應 Low、Medium、High。")]
        private string[] qualityNames = { "低", "中", "高" };

        [SerializeField, Tooltip("FPS 無上限的選項文字。")]
        private string unlimitedFpsText = "無上限";

        [SerializeField, Tooltip("原生解析度選項後綴。")]
        private string nativeResolutionSuffix = "（原生）";

        [SerializeField, Tooltip("顯示設定變更後，未確認自動還原的秒數。")]
        private float displayConfirmSeconds = 15f;

        [SerializeField, Tooltip("顯示設定確認訊息，{0} = 剩餘秒數。")]
        private string displayConfirmFormat = "顯示設定已變更，要保留嗎？\n{0} 秒後自動還原。";

        [SerializeField, Tooltip("顯示確認：保留按鈕文字。")]
        private string keepDisplayText = "保留";

        [SerializeField, Tooltip("顯示確認：還原按鈕文字。")]
        private string revertDisplayText = "還原";

        [SerializeField, Tooltip("顯示設定已還原的提示。")]
        private string displayRevertedMessage = "已還原顯示設定";

        [SerializeField, Tooltip("有未儲存變更時按返回的詢問訊息。")]
        private string unsavedMessage = "有尚未儲存的變更，要儲存嗎？";

        [SerializeField, Tooltip("未儲存詢問：儲存按鈕文字。")]
        private string saveChoiceText = "儲存";

        [SerializeField, Tooltip("未儲存詢問：不儲存按鈕文字。")]
        private string discardChoiceText = "不儲存";

        [SerializeField, Tooltip("恢復預設前的確認訊息。")]
        private string restoreConfirmMessage = "要把所有設定恢復成預設值嗎？\n（按「儲存」後才會寫入）";

        [SerializeField, Tooltip("儲存成功提示。")]
        private string savedMessage = "設定已儲存";

        // 欄位本身不包 #if，避免正式版與開發版的序列化結構不同；只有更新邏輯限 Editor／Development Build。
        [Header("Debug（僅 Editor／Development Build 更新）")]
        [SerializeField, Tooltip("即時 FPS 顯示（可空，驗證 FPS 上限用；正式版不更新）。")]
        private TMP_Text debugFpsText;

        private CanvasGroup _group;
        private SettingsManager _settings;
        private SettingsData _draft;
        private SettingsData _displayBeforeChange;
        private readonly ResolutionConfirmTimer _displayTimer = new ResolutionConfirmTimer();
        private List<Vector2Int> _resolutionOptions = new List<Vector2Int>();
        private Vector2Int _nativeResolution;
        private Action _onClosed;

        /// <summary>面板是否開啟中。</summary>
        public bool IsOpen { get; private set; }

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            UIVisibility.SetVisible(_group, false);
            CoreServices.Register(this);

            if (audioTabButton != null) audioTabButton.onClick.AddListener(() => ShowTab(0));
            if (displayTabButton != null) displayTabButton.onClick.AddListener(() => ShowTab(1));
            if (controlsTabButton != null) controlsTabButton.onClick.AddListener(() => ShowTab(2));

            if (masterSlider != null) masterSlider.onValueChanged.AddListener(v => HandleVolume(AudioChannel.Master, v));
            if (bgmSlider != null) bgmSlider.onValueChanged.AddListener(v => HandleVolume(AudioChannel.Bgm, v));
            if (sfxSlider != null) sfxSlider.onValueChanged.AddListener(v => HandleVolume(AudioChannel.Sfx, v));

            if (displayModeDropdown != null) displayModeDropdown.onValueChanged.AddListener(HandleDisplayMode);
            if (resolutionDropdown != null) resolutionDropdown.onValueChanged.AddListener(HandleResolution);
            if (vSyncToggle != null) vSyncToggle.onValueChanged.AddListener(HandleVSync);
            if (fpsCapDropdown != null) fpsCapDropdown.onValueChanged.AddListener(HandleFpsCap);
            if (qualityDropdown != null) qualityDropdown.onValueChanged.AddListener(HandleQuality);
            if (screenShakeToggle != null) screenShakeToggle.onValueChanged.AddListener(HandleScreenShake);

            if (explorationKeysButton != null) explorationKeysButton.onClick.AddListener(() => ShowKeyMap(false));
            if (combatKeysButton != null) combatKeysButton.onClick.AddListener(() => ShowKeyMap(true));

            if (saveButton != null) saveButton.onClick.AddListener(HandleSave);
            if (restoreDefaultsButton != null) restoreDefaultsButton.onClick.AddListener(HandleRestoreDefaults);
            if (backButton != null) backButton.onClick.AddListener(RequestClose);

            FillStaticOptions();
        }

        private void OnDestroy()
        {
            CoreServices.Unregister(this);
        }

        private void Update()
        {
            if (IsOpen) UpdateDebugFps();
            if (!_displayTimer.IsRunning) return;
            // 確認彈窗被其他流程關掉（例如離開暫停）時，直接還原比較安全。
            if (confirmDialog != null && !confirmDialog.IsOpen)
            {
                RevertDisplay("確認視窗已關閉");
                return;
            }
            // 暫停中 timeScale = 0，選單倒數用真實時間。
            if (_displayTimer.Tick(Time.unscaledDeltaTime))
            {
                if (confirmDialog != null) confirmDialog.Close();
                RevertDisplay($"{displayConfirmSeconds:F0} 秒未確認，自動還原");
                return;
            }
            if (confirmDialog != null) confirmDialog.SetMessage(SettingsMenuText.Countdown(displayConfirmFormat, _displayTimer.RemainingWholeSeconds));
        }

        // ------------------------------------------------------------------ 開關

        /// <summary>開啟設定面板；關閉時呼叫 <paramref name="onClosed"/>（供呼叫端把焦點還給自己的按鈕）。</summary>
        public void Open(Action onClosed = null)
        {
            if (!CoreServices.TryGet(out _settings))
            {
                Debug.LogWarning("[SettingsMenu] 找不到 SettingsManager，無法開啟設定。");
                return;
            }
            _onClosed = onClosed;
            _draft = _settings.Current.Clone();
            FillResolutionOptions();
            RefreshControls();
            IsOpen = true;
            UIVisibility.SetVisible(_group, true);
            transform.SetAsLastSibling();
            ShowTab(0);
            ShowKeyMap(false);
        }

        /// <summary>返回（按鈕或 ESC）：有未儲存變更時先詢問。顯示確認倒數中不處理（由確認彈窗接手）。</summary>
        public void RequestClose()
        {
            if (!IsOpen || _displayTimer.IsRunning) return;
            if (IsDirty && confirmDialog != null)
            {
                confirmDialog.Show(unsavedMessage,
                    () => { CommitDraft(); CloseWithCallback(); },
                    () => { _settings.RevertToSaved(); CloseWithCallback(); },
                    saveChoiceText, discardChoiceText);
                return;
            }
            if (IsDirty) _settings.RevertToSaved();
            CloseWithCallback();
        }

        /// <summary>直接關閉、放棄未儲存變更，不呼叫回呼（離開暫停等情況清場用）。</summary>
        public void ForceClose()
        {
            if (!IsOpen) return;
            _displayTimer.Stop();
            if (_settings != null && IsDirty) _settings.RevertToSaved();
            Hide();
        }

        private bool IsDirty => _settings != null && _draft != null
            && (!_draft.ContentEquals(_settings.Current) || !_settings.Applied.DisplayEquals(_settings.Current));

        private void CloseWithCallback()
        {
            Action callback = _onClosed;
            Hide();
            callback?.Invoke();
        }

        private void Hide()
        {
            IsOpen = false;
            _onClosed = null;
            UIVisibility.SetVisible(_group, false);
        }

        // ------------------------------------------------------------------ 分頁

        private void ShowTab(int index)
        {
            if (audioPage != null) audioPage.SetActive(index == 0);
            if (displayPage != null) displayPage.SetActive(index == 1);
            if (controlsPage != null) controlsPage.SetActive(index == 2);
            switch (index)
            {
                case 1: UIVisibility.Select(displayModeDropdown); break;
                case 2: UIVisibility.Select(screenShakeToggle); break;
                default: UIVisibility.Select(masterSlider); break;
            }
        }

        private void ShowKeyMap(bool combat)
        {
            if (keyMapText != null) keyMapText.text = combat ? combatKeyMap : explorationKeyMap;
            if (explorationKeysButton != null) explorationKeysButton.interactable = combat;
            if (combatKeysButton != null) combatKeysButton.interactable = !combat;
        }

        // ------------------------------------------------------------------ 控制項 → 草稿

        private void HandleVolume(AudioChannel channel, float value)
        {
            if (!IsOpen) return;
            _draft.SetVolume(channel, value);
            Preview();
            RefreshVolumeLabels();
        }

        private void HandleVSync(bool on)
        {
            if (!IsOpen) return;
            _draft.vSync = on;
            Preview();
            RefreshFpsInteractable();
            MeasureFps();
        }

        private void HandleFpsCap(int index)
        {
            if (!IsOpen) return;
            _draft.fpsCap = DisplaySettingsMath.FpsCapAt(index);
            Preview();
            MeasureFps();
        }

        private void HandleQuality(int index)
        {
            if (!IsOpen) return;
            _draft.qualityLevel = Mathf.Clamp(index, 0, SettingsData.QualityLevelCount - 1);
            Preview();
            MeasureFps();
        }

        private void HandleScreenShake(bool on)
        {
            if (!IsOpen) return;
            _draft.screenShake = on;
            Preview();
        }

        private void HandleDisplayMode(int index)
        {
            if (!IsOpen) return;
            var changed = _draft.Clone();
            changed.DisplayMode = (DisplayModeOption)Mathf.Clamp(index, 0, 2);
            ChangeDisplay(changed);
        }

        private void HandleResolution(int index)
        {
            if (!IsOpen || index < 0 || index >= _resolutionOptions.Count) return;
            var changed = _draft.Clone();
            Vector2Int size = _resolutionOptions[index];
            bool native = size == _nativeResolution;
            changed.resolutionWidth = native ? 0 : size.x;
            changed.resolutionHeight = native ? 0 : size.y;
            ChangeDisplay(changed);
        }

        private void Preview()
        {
            _settings.ApplyPreview(_draft);
        }

        // ------------------------------------------------------------------ 顯示設定與 15 秒確認

        private void ChangeDisplay(SettingsData changed)
        {
            if (changed.DisplayEquals(_draft)) return;
            _displayBeforeChange = _draft.Clone();
            _draft.CopyDisplayFrom(changed);
            _settings.ApplyDisplay(_draft);
            if (confirmDialog == null) return;
            _displayTimer.Start(displayConfirmSeconds);
            Log($"顯示設定已變更，開始 {displayConfirmSeconds:F0} 秒確認倒數");
            confirmDialog.Show(SettingsMenuText.Countdown(displayConfirmFormat, _displayTimer.RemainingWholeSeconds),
                KeepDisplay, () => RevertDisplay("玩家選擇還原"), keepDisplayText, revertDisplayText);
        }

        private void KeepDisplay()
        {
            _displayTimer.Stop();
            _displayBeforeChange = null;
            Log("玩家保留新的顯示設定（按「儲存」後寫入 settings.json）");
            UIVisibility.Select(saveButton);
        }

        private void RevertDisplay(string reason)
        {
            _displayTimer.Stop();
            if (_displayBeforeChange != null)
            {
                _draft.CopyDisplayFrom(_displayBeforeChange);
                _settings.ApplyDisplay(_draft);
                _displayBeforeChange = null;
            }
            RefreshDisplayControls();
            Log($"還原顯示設定：{reason}");
            if (toast != null) toast.Show(displayRevertedMessage);
            UIVisibility.Select(displayModeDropdown);
        }

        // ------------------------------------------------------------------ 儲存／恢復預設

        private void HandleSave()
        {
            if (!IsOpen || _displayTimer.IsRunning) return;
            CommitDraft();
            if (toast != null) toast.Show(savedMessage);
        }

        private void CommitDraft()
        {
            _settings.Commit(_draft);
            _draft = _settings.Current.Clone();
        }

        private void HandleRestoreDefaults()
        {
            if (!IsOpen || _displayTimer.IsRunning) return;
            if (confirmDialog == null)
            {
                ApplyDefaultsToDraft();
                return;
            }
            confirmDialog.Show(restoreConfirmMessage, ApplyDefaultsToDraft, () => UIVisibility.Select(restoreDefaultsButton));
        }

        private void ApplyDefaultsToDraft()
        {
            var defaults = new SettingsData();
            var nonDisplay = defaults.Clone();
            nonDisplay.CopyDisplayFrom(_draft);
            _draft = nonDisplay;
            Preview();
            RefreshControls();
            MeasureFps();
            Log("草稿已恢復預設值（尚未儲存）");
            // 顯示設定也要回預設時，同樣走 15 秒確認。
            ChangeDisplay(defaults);
            if (!_displayTimer.IsRunning) UIVisibility.Select(saveButton);
        }

        // ------------------------------------------------------------------ 介面刷新

        private void FillStaticOptions()
        {
            FillDropdown(displayModeDropdown, displayModeNames);
            FillDropdown(qualityDropdown, qualityNames);
            int[] caps = SettingsData.FpsCapOptions;
            var fpsLabels = new string[caps.Length];
            for (int i = 0; i < caps.Length; i++) fpsLabels[i] = SettingsMenuText.FpsCap(caps[i], unlimitedFpsText);
            FillDropdown(fpsCapDropdown, fpsLabels);
        }

        private void FillResolutionOptions()
        {
            _nativeResolution = _settings.NativeResolution;
            _resolutionOptions = _settings.GetResolutionOptions();
            if (resolutionDropdown == null) return;
            var labels = new string[_resolutionOptions.Count];
            for (int i = 0; i < labels.Length; i++)
            {
                Vector2Int r = _resolutionOptions[i];
                labels[i] = SettingsMenuText.Resolution(r.x, r.y, r == _nativeResolution, nativeResolutionSuffix);
            }
            FillDropdown(resolutionDropdown, labels);
        }

        private static void FillDropdown(TMP_Dropdown dropdown, IList<string> labels)
        {
            if (dropdown == null) return;
            dropdown.ClearOptions();
            dropdown.AddOptions(new List<string>(labels));
        }

        private void RefreshControls()
        {
            if (masterSlider != null) masterSlider.SetValueWithoutNotify(_draft.masterVolume);
            if (bgmSlider != null) bgmSlider.SetValueWithoutNotify(_draft.bgmVolume);
            if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(_draft.sfxVolume);
            RefreshVolumeLabels();
            RefreshDisplayControls();
            if (vSyncToggle != null) vSyncToggle.SetIsOnWithoutNotify(_draft.vSync);
            if (fpsCapDropdown != null) fpsCapDropdown.SetValueWithoutNotify(DisplaySettingsMath.FpsCapIndex(_draft.fpsCap));
            if (qualityDropdown != null) qualityDropdown.SetValueWithoutNotify(_draft.qualityLevel);
            if (screenShakeToggle != null) screenShakeToggle.SetIsOnWithoutNotify(_draft.screenShake);
            RefreshFpsInteractable();
        }

        private void RefreshDisplayControls()
        {
            if (displayModeDropdown != null) displayModeDropdown.SetValueWithoutNotify(_draft.displayMode);
            if (resolutionDropdown != null)
            {
                Vector2Int current = DisplaySettingsMath.ResolveResolution(_draft.resolutionWidth, _draft.resolutionHeight, _resolutionOptions, _nativeResolution);
                resolutionDropdown.SetValueWithoutNotify(Mathf.Max(0, _resolutionOptions.IndexOf(current)));
            }
        }

        private void RefreshVolumeLabels()
        {
            if (masterValueText != null) masterValueText.text = SettingsMenuText.Percent(_draft.masterVolume);
            if (bgmValueText != null) bgmValueText.text = SettingsMenuText.Percent(_draft.bgmVolume);
            if (sfxValueText != null) sfxValueText.text = SettingsMenuText.Percent(_draft.sfxVolume);
        }

        private void RefreshFpsInteractable()
        {
            // VSync 開啟時 FPS 由螢幕更新率決定，上限選單反灰。
            if (fpsCapDropdown != null) fpsCapDropdown.interactable = !_draft.vSync;
        }

        // ------------------------------------------------------------------ Debug

        private static void Log(string message)
        {
#if UNITY_EDITOR || DEBUG
            Debug.Log($"[SettingsMenu] {message}");
#endif
        }

#if UNITY_EDITOR || DEBUG
        private float _fpsWindow;
        private int _fpsFrames;
        private Coroutine _measureRoutine;
#endif

        private void UpdateDebugFps()
        {
#if UNITY_EDITOR || DEBUG
            if (debugFpsText == null) return;
            _fpsWindow += Time.unscaledDeltaTime;
            _fpsFrames++;
            if (_fpsWindow < 0.5f) return;
            debugFpsText.text = $"FPS {_fpsFrames / _fpsWindow:F0}";
            _fpsWindow = 0f;
            _fpsFrames = 0;
#endif
        }

        // 畫面相關設定變更 2 秒後，把實測平均 FPS 寫進日誌，供驗證 FPS 上限與 VSync。
        private void MeasureFps()
        {
#if UNITY_EDITOR || DEBUG
            if (!isActiveAndEnabled) return;
            if (_measureRoutine != null) StopCoroutine(_measureRoutine);
            _measureRoutine = StartCoroutine(MeasureFpsRoutine());
#endif
        }

#if UNITY_EDITOR || DEBUG
        private IEnumerator MeasureFpsRoutine()
        {
            yield return new WaitForSecondsRealtime(0.5f);
            int startFrame = Time.frameCount;
            float startTime = Time.realtimeSinceStartup;
            yield return new WaitForSecondsRealtime(2f);
            float elapsed = Time.realtimeSinceStartup - startTime;
            float fps = elapsed > 0f ? (Time.frameCount - startFrame) / elapsed : 0f;
            SettingsData applied = _settings != null ? _settings.Applied : null;
            string detail = applied != null
                ? $"VSync {(applied.vSync ? "開" : "關")}、FPS 上限 {SettingsMenuText.FpsCap(applied.fpsCap, unlimitedFpsText)}、畫質 {QualitySettings.names[QualitySettings.GetQualityLevel()]}"
                : string.Empty;
            Debug.Log($"[SettingsMenu] 實測平均 FPS {fps:F1}（{detail}，targetFrameRate {Application.targetFrameRate}，vSyncCount {QualitySettings.vSyncCount}）");
            _measureRoutine = null;
        }
#endif
    }
}
