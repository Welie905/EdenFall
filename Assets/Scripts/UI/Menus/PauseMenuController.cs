using EdenFall.Core;
using UnityEngine;

namespace EdenFall.UI
{
    /// <summary>
    /// ESC 暫停選單（常駐 Canvas，Phase 1 最小版）：繼續／手動存檔（僅探索暫停）／讀取存檔／返回標題。
    /// 狀態進入 Paused 時顯示、離開時隱藏並清掉子面板。ESC 依序關閉彈窗 → 存檔面板 → 恢復遊戲。
    /// Phase 2 加入戰鬥撤退，Phase 3 加入設定與退出桌面。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class PauseMenuController : MonoBehaviour
    {
        [SerializeField, Tooltip("繼續遊戲按鈕。")]
        private UnityEngine.UI.Button resumeButton;

        [SerializeField, Tooltip("手動存檔按鈕（只在探索暫停可用）。")]
        private UnityEngine.UI.Button saveButton;

        [SerializeField, Tooltip("讀取存檔按鈕。")]
        private UnityEngine.UI.Button loadButton;

        [SerializeField, Tooltip("返回標題按鈕。")]
        private UnityEngine.UI.Button titleButton;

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

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            UIVisibility.SetVisible(_group, false);
            if (resumeButton != null) resumeButton.onClick.AddListener(HandleResume);
            if (saveButton != null) saveButton.onClick.AddListener(HandleSave);
            if (loadButton != null) loadButton.onClick.AddListener(HandleLoad);
            if (titleButton != null) titleButton.onClick.AddListener(HandleReturnToTitle);
        }

        private void Start()
        {
            CoreServices.WhenReady(Bind);
        }

        private void OnDestroy()
        {
            if (_state != null) _state.StateChanged -= HandleStateChanged;
            if (_input != null) _input.UICancelPressed -= HandleCancel;
        }

        private void Bind()
        {
            if (this == null) return;
            _state = CoreServices.Get<GameStateManager>();
            _saveSystem = CoreServices.Get<SaveSystem>();
            _flow = CoreServices.Get<SceneFlowController>();
            if (CoreServices.TryGet(out _input)) _input.UICancelPressed += HandleCancel;
            _state.StateChanged += HandleStateChanged;
        }

        private void HandleStateChanged(GameState from, GameState to)
        {
            if (to == GameState.Paused) Show();
            else if (from == GameState.Paused) Hide();
        }

        private void Show()
        {
            if (saveButton != null) saveButton.interactable = _state.CanManualSave;
            UIVisibility.SetVisible(_group, true);
            UIVisibility.Select(resumeButton);
        }

        private void Hide()
        {
            if (confirmDialog != null && confirmDialog.IsOpen) confirmDialog.Close();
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

        // ESC：關最上層彈窗 → 關存檔面板 → 恢復遊戲。
        private void HandleCancel()
        {
            if (_state == null || _state.CurrentState != GameState.Paused || _flow.IsBusy) return;
            if (confirmDialog != null && confirmDialog.IsOpen) confirmDialog.Cancel();
            else if (loadPanel != null && loadPanel.IsOpen) loadPanel.Close();
            else _state.TryResume();
        }
    }
}
