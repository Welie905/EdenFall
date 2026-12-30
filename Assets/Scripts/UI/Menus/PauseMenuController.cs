using EdenFall.Core;
using TMPro;
using UnityEngine;

namespace EdenFall.UI
{
    /// <summary>
    /// ESC 暫停選單（常駐 Canvas）：繼續／手動存檔（僅探索暫停）／戰鬥撤退（僅戰鬥暫停，強制戰反灰）／讀取存檔／
    /// 系統設定／返回標題／退出至桌面。
    /// 狀態進入 Paused 時顯示、離開時隱藏並清掉子面板。ESC 依序關閉彈窗 → 設定面板 → 存檔面板 → 恢復遊戲。
    /// 撤退經 <see cref="BattleEvents.RaiseRetreatRequested"/> 發布，不直接呼叫 Combat。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class PauseMenuController : MonoBehaviour
    {
        [SerializeField, Tooltip("繼續遊戲按鈕。")]
        private UnityEngine.UI.Button resumeButton;

        [SerializeField, Tooltip("手動存檔按鈕（只在探索暫停可用）。")]
        private UnityEngine.UI.Button saveButton;

        [SerializeField, Tooltip("戰鬥撤退按鈕（只在戰鬥暫停顯示；強制戰反灰）。")]
        private UnityEngine.UI.Button retreatButton;

        [SerializeField, Tooltip("強制戰時顯示的「此戰鬥無法撤退」小字（可空）。")]
        private GameObject retreatUnavailableNote;

        [SerializeField, Tooltip("撤退前的確認訊息。")]
        private string retreatConfirmMessage = "撤退會保留戰鬥中的損耗，且敵人會滿編復活，確定要撤退嗎？";

        [SerializeField, Tooltip("讀取存檔按鈕。")]
        private UnityEngine.UI.Button loadButton;

        [SerializeField, Tooltip("返回標題按鈕。")]
        private UnityEngine.UI.Button titleButton;

        [SerializeField, Tooltip("系統設定按鈕。")]
        private UnityEngine.UI.Button settingsButton;

        [SerializeField, Tooltip("難度自由切換按鈕（一般 ↔ 困難雙向即時切換，可留空）。")]
        private UnityEngine.UI.Button difficultyToggleButton;

        [SerializeField, Tooltip("難度切換按鈕文字（可留空，留空則自動找按鈕子物件 TMP_Text）。")]
        private TMP_Text difficultyToggleLabel;

        [SerializeField, Tooltip("難度按鈕文字格式（{0} = 難度名稱）。")]
        private string difficultyButtonFormat = "難度：{0}（點擊切換）";

        [SerializeField, Tooltip("切換難度後的提示格式（{0} = 新難度名稱）。")]
        private string difficultyChangedToastFormat = "已切換為{0}";

        [SerializeField, Tooltip("退出至桌面按鈕。")]
        private UnityEngine.UI.Button quitButton;

        [SerializeField, Tooltip("退出至桌面前的確認訊息。")]
        private string quitConfirmMessage = "未存檔的進度將會遺失，確定要退出遊戲嗎？";

        [SerializeField, Tooltip("共用設定面板（常駐）。")]
        private SettingsMenuController settingsPanel;

        [SerializeField, Tooltip("存檔選擇面板（常駐）。")]
        private LoadSavePanel loadPanel;

        [SerializeField, Tooltip("二次確認彈窗（常駐）。")]
        private ConfirmDialog confirmDialog;

        [SerializeField, Tooltip("提示訊息。")]
        private ToastNotifier toast;

        [SerializeField, Tooltip("手動存檔成功提示。")]
        private string saveSuccessMessage = "存檔成功";

        [SerializeField, Tooltip("手動存檔失敗提示。")]
        private string saveFailedMessage = "存檔失敗";

        [SerializeField, Tooltip("讀檔前的確認訊息。")]
        private string loadConfirmMessage = "未存檔的進度將會遺失，確定要讀取存檔嗎？";

        [SerializeField, Tooltip("返回標題前的確認訊息。")]
        private string titleConfirmMessage = "未存檔的進度將會遺失，確定要返回標題畫面嗎？";

        private CanvasGroup _group;
        private GameStateManager _state;
        private SaveSystem _saveSystem;
        private SceneFlowController _flow;
        private InputReader _input;
        private DifficultyManager _difficulty;

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            UIVisibility.SetVisible(_group, false);
            if (resumeButton != null) resumeButton.onClick.AddListener(HandleResume);
            if (saveButton != null) saveButton.onClick.AddListener(HandleSave);
            if (retreatButton != null) retreatButton.onClick.AddListener(HandleRetreat);
            if (loadButton != null) loadButton.onClick.AddListener(HandleLoad);
            if (titleButton != null) titleButton.onClick.AddListener(HandleReturnToTitle);
            if (settingsButton != null) settingsButton.onClick.AddListener(HandleSettings);
            if (difficultyToggleButton != null) difficultyToggleButton.onClick.AddListener(HandleToggleDifficulty);
            if (quitButton != null) quitButton.onClick.AddListener(HandleQuit);
        }

        private void Start()
        {
            CoreServices.WhenReady(Bind);
        }

        private void OnDestroy()
        {
            if (_state != null) _state.StateChanged -= HandleStateChanged;
            if (_input != null) _input.UICancelPressed -= HandleCancel;
            if (_difficulty != null) _difficulty.DifficultyChanged -= HandleDifficultyChanged;
        }

        private void Bind()
        {
            if (this == null) return;
            _state = CoreServices.Get<GameStateManager>();
            _saveSystem = CoreServices.Get<SaveSystem>();
            _flow = CoreServices.Get<SceneFlowController>();
            if (CoreServices.TryGet(out _difficulty)) _difficulty.DifficultyChanged += HandleDifficultyChanged;
            if (CoreServices.TryGet(out _input)) _input.UICancelPressed += HandleCancel;
            _state.StateChanged += HandleStateChanged;
            RefreshDifficultyButton();
        }

        private void HandleStateChanged(GameState from, GameState to)
        {
            if (to == GameState.Paused) Show();
            else if (from == GameState.Paused) Hide();
        }

        private void Show()
        {
            bool fromCombat = _state.PausedFrom == GameState.Combat;
            bool canRetreat = fromCombat && CanRetreat();
            // 戰鬥暫停時「存檔」改為「戰鬥撤退」。
            if (saveButton != null)
            {
                saveButton.gameObject.SetActive(!fromCombat);
                saveButton.interactable = _state.CanManualSave;
            }
            if (retreatButton != null)
            {
                retreatButton.gameObject.SetActive(fromCombat);
                retreatButton.interactable = canRetreat;
            }
            if (retreatUnavailableNote != null) retreatUnavailableNote.SetActive(fromCombat && !canRetreat);
            RefreshDifficultyButton();
            UIVisibility.SetVisible(_group, true);
            UIVisibility.Select(resumeButton);
        }

        private void Hide()
        {
            if (confirmDialog != null && confirmDialog.IsOpen) confirmDialog.Close();
            if (settingsPanel != null && settingsPanel.IsOpen) settingsPanel.ForceClose();
            if (loadPanel != null && loadPanel.IsOpen) loadPanel.Hide();
            UIVisibility.SetVisible(_group, false);
        }

        private bool IsInteractive => _state != null && _state.CurrentState == GameState.Paused && !_flow.IsBusy;

        private void HandleResume()
        {
            if (IsInteractive) _state.TryResume();
        }

        private void HandleSave()
        {
            if (!IsInteractive || !_state.CanManualSave) return;
            bool ok = _saveSystem.TrySaveManual();
            if (toast != null) toast.Show(ok ? saveSuccessMessage : saveFailedMessage);
            // 存檔後留在本頁，讀檔面板若開著由 Saved 事件自動刷新。
        }

        private static bool CanRetreat()
        {
            return CoreServices.TryGet(out BattleSession session) && session.Current != null && !session.Current.IsForced;
        }

        private void HandleRetreat()
        {
            if (!IsInteractive || _state.PausedFrom != GameState.Combat || !CanRetreat()) return;
            if (confirmDialog == null)
            {
                BattleEvents.RaiseRetreatRequested();
                return;
            }
            confirmDialog.Show(retreatConfirmMessage, BattleEvents.RaiseRetreatRequested, () => UIVisibility.Select(retreatButton));
        }

        private void HandleLoad()
        {
            if (!IsInteractive || loadPanel == null) return;
            loadPanel.Open(ConfirmLoad, () => UIVisibility.Select(loadButton));
        }

        private void ConfirmLoad(SaveSlot slot, SaveData data)
        {
            if (confirmDialog == null)
            {
                _flow.LoadGame(data);
                return;
            }
            confirmDialog.Show(loadConfirmMessage, () => _flow.LoadGame(data), () => UIVisibility.Select(loadButton));
        }

        private void HandleReturnToTitle()
        {
            if (!IsInteractive) return;
            if (confirmDialog == null)
            {
                _flow.ReturnToTitle();
                return;
            }
            confirmDialog.Show(titleConfirmMessage, () => _flow.ReturnToTitle(), () => UIVisibility.Select(titleButton));
        }

        private void HandleSettings()
        {
            if (!IsInteractive || settingsPanel == null) return;
            settingsPanel.Open(() => UIVisibility.Select(settingsButton));
        }

        private void HandleToggleDifficulty()
        {
            if (!IsInteractive) return;
            if (_difficulty == null && !CoreServices.TryGet(out _difficulty)) return;
            GameDifficulty next = _difficulty.ToggleDifficulty();
            RefreshDifficultyButton();
            if (toast != null) toast.Show(string.Format(difficultyChangedToastFormat, DifficultyRules.DisplayName(next)));
        }

        private void HandleDifficultyChanged(GameDifficulty _)
        {
            RefreshDifficultyButton();
        }

        private void RefreshDifficultyButton()
        {
            if (difficultyToggleButton == null) return;
            if (_difficulty == null) CoreServices.TryGet(out _difficulty);
            bool available = _difficulty != null;
            difficultyToggleButton.gameObject.SetActive(available);
            if (!available) return;

            TMP_Text label = difficultyToggleLabel != null ? difficultyToggleLabel : difficultyToggleButton.GetComponentInChildren<TMP_Text>();
            if (label != null) label.text = PauseDifficultyFormatter.FormatButton(_difficulty.Current, difficultyButtonFormat);
        }

        private void HandleQuit()
        {
            if (!IsInteractive) return;
            if (confirmDialog == null)
            {
                QuitToDesktop();
                return;
            }
            confirmDialog.Show(quitConfirmMessage, QuitToDesktop, () => UIVisibility.Select(quitButton));
        }

        private static void QuitToDesktop()
        {
#if UNITY_EDITOR || DEBUG
            Debug.Log("[PauseMenu] 退出至桌面（不自動存檔）");
#endif
#if UNITY_EDITOR
            UnityEditor.EditorApplication.ExitPlaymode();
#else
            Application.Quit();
#endif
        }

        // ESC：關最上層彈窗 → 關設定面板 → 關存檔面板 → 恢復遊戲。
        private void HandleCancel()
        {
            if (_state == null || _state.CurrentState != GameState.Paused || _flow.IsBusy) return;
            if (confirmDialog != null && confirmDialog.IsOpen) confirmDialog.Cancel();
            else if (settingsPanel != null && settingsPanel.IsOpen) settingsPanel.RequestClose();
            else if (loadPanel != null && loadPanel.IsOpen) loadPanel.Close();
            else _state.TryResume();
        }
    }
}
