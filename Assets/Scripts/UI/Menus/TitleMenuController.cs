using EdenFall.Core;
using UnityEngine;

namespace EdenFall.UI
{
    /// <summary>
    /// 標題畫面（放在 Title 場景）：開始新遊戲／繼續（saveRevision 較新者）／讀取存檔／系統設定／退出。
    /// 存檔面板、設定面板與確認彈窗使用 Bootstrap 常駐實例（經 CoreServices 取得）。
    /// </summary>
    public sealed class TitleMenuController : MonoBehaviour
    {
        [SerializeField, Tooltip("開始新遊戲按鈕。")]
        private UnityEngine.UI.Button newGameButton;

        [SerializeField, Tooltip("繼續遊戲按鈕（無存檔時反灰）。")]
        private UnityEngine.UI.Button continueButton;

        [SerializeField, Tooltip("讀取存檔按鈕（無存檔時反灰）。")]
        private UnityEngine.UI.Button loadButton;

        [SerializeField, Tooltip("系統設定按鈕（開啟 Bootstrap 常駐的共用設定面板）。")]
        private UnityEngine.UI.Button settingsButton;

        [SerializeField, Tooltip("退出遊戲按鈕。")]
        private UnityEngine.UI.Button quitButton;

        [SerializeField, Tooltip("已有存檔時按開始新遊戲的確認訊息。")]
        private string newGameConfirmMessage = "開始新遊戲將重置目前進度。\n既有存檔會保留，直到下次存檔時才被覆蓋。\n確定要開始新遊戲嗎？";

        [SerializeField, Tooltip("繼續遊戲時找不到有效存檔的訊息。")]
        private string corruptMessage = "存檔損毀或版本不相容，無法讀取。";

        private GameStateManager _state;
        private SaveSystem _saveSystem;
        private SceneFlowController _flow;
        private InputReader _input;
        private ConfirmDialog _confirm;
        private LoadSavePanel _loadPanel;
        private SettingsMenuController _settingsPanel;
        private DifficultySelectPanel _difficultyPanel;

        private void Awake()
        {
            if (newGameButton != null) newGameButton.onClick.AddListener(HandleNewGame);
            if (continueButton != null) continueButton.onClick.AddListener(HandleContinue);
            if (loadButton != null) loadButton.onClick.AddListener(HandleLoad);
            if (quitButton != null) quitButton.onClick.AddListener(HandleQuit);
            if (settingsButton != null) settingsButton.onClick.AddListener(HandleSettings);
        }

        private void Start()
        {
            CoreServices.WhenReady(Bind);
        }

        private void OnDestroy()
        {
            if (_input != null) _input.UICancelPressed -= HandleCancel;
            if (_state != null) _state.StateChanged -= HandleStateChanged;
        }

        private void Bind()
        {
            if (this == null) return;
            _state = CoreServices.Get<GameStateManager>();
            _saveSystem = CoreServices.Get<SaveSystem>();
            _flow = CoreServices.Get<SceneFlowController>();
            CoreServices.TryGet(out _confirm);
            CoreServices.TryGet(out _loadPanel);
            CoreServices.TryGet(out _settingsPanel);
            CoreServices.TryGet(out _difficultyPanel);
            if (settingsButton != null) settingsButton.interactable = _settingsPanel != null;
            if (CoreServices.TryGet(out _input)) _input.UICancelPressed += HandleCancel;
            _state.StateChanged += HandleStateChanged;
            RefreshButtons();
        }

        private void HandleStateChanged(GameState from, GameState to)
        {
            if (to == GameState.Title) RefreshButtons();
        }

        private void RefreshButtons()
        {
            bool hasSave = _saveSystem != null && _saveSystem.AnyExists();
            if (continueButton != null) continueButton.interactable = hasSave;
            if (loadButton != null) loadButton.interactable = hasSave;
            UIVisibility.Select(hasSave ? continueButton : newGameButton);
        }

        private bool IsInteractive => _state != null && _state.CurrentState == GameState.Title && !_flow.IsBusy;

        private void HandleNewGame()
        {
            if (!IsInteractive) return;
            if (_difficultyPanel != null)
            {
                _difficultyPanel.Open(ConfirmAndStartNewGame, () => UIVisibility.Select(newGameButton));
                return;
            }
            ConfirmAndStartNewGame(GameDifficulty.Normal);
        }

        private void ConfirmAndStartNewGame(GameDifficulty difficulty)
        {
            if (!IsInteractive) return;
            if (_saveSystem.AnyExists() && _confirm != null)
            {
                _confirm.Show(newGameConfirmMessage, () => _flow.StartNewGame(difficulty), () => UIVisibility.Select(newGameButton));
                return;
            }
            _flow.StartNewGame(difficulty);
        }

        private void HandleContinue()
        {
            if (!IsInteractive) return;
            if (_saveSystem.TryGetLatest(out _, out SaveData data))
            {
                _flow.LoadGame(data);
                return;
            }
            ShowCorrupt();
        }

        private void HandleLoad()
        {
            if (!IsInteractive || _loadPanel == null) return;
            _loadPanel.Open((slot, data) => _flow.LoadGame(data), () => UIVisibility.Select(loadButton));
        }

        private void HandleSettings()
        {
            if (!IsInteractive || _settingsPanel == null) return;
            _settingsPanel.Open(() => UIVisibility.Select(settingsButton));
        }

        private void HandleQuit()
        {
            if (!IsInteractive) return;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.ExitPlaymode();
#else
            Application.Quit();
#endif
        }

        // ESC：依序關閉最上層彈窗；標題本身不處理返回。
        private void HandleCancel()
        {
            if (_state == null || _state.CurrentState != GameState.Title) return;
            if (_confirm != null && _confirm.IsOpen) _confirm.Cancel();
            else if (_difficultyPanel != null && _difficultyPanel.IsOpen) _difficultyPanel.Close();
            else if (_settingsPanel != null && _settingsPanel.IsOpen) _settingsPanel.RequestClose();
            else if (_loadPanel != null && _loadPanel.IsOpen) _loadPanel.Close();
        }

        private void ShowCorrupt()
        {
            if (_confirm != null) _confirm.ShowMessage(corruptMessage, RefreshButtons);
            else Debug.LogWarning("[TitleMenuController] " + corruptMessage);
        }
    }
}
