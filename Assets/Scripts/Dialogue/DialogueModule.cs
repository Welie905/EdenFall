using System;
using System.Diagnostics;
using EdenFall.Core;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace EdenFall.Dialogue
{
    /// <summary>
    /// Phase 4 完整分支對話服務（Bootstrap 常駐，實作 <see cref="IDialogueService"/>），整個替換 PlaceholderDialogueService，
    /// 呼叫端不需修改。職責只有「接線」：播放規則在 <see cref="DialogueRunner"/>、條件判定在 <see cref="IDialogueConditionEvaluator"/>、
    /// 資料指令在 <see cref="DialogueCommandExecutor"/>、畫面在 <see cref="DialogueViewBase"/>，各自可單獨替換。
    /// 流程：開始時切 Dialogue 狀態（UI Map，鎖探索與 ESC）；推進鍵在逐字中先顯示整句、否則下一句；有選項時等玩家選擇；
    /// 正常結束才執行資料指令並發布結果，若狀態仍是 Dialogue 再切回 Exploration。被外部切離 Dialogue（讀檔、回標題）時中止且不執行指令。
    /// </summary>
    public sealed class DialogueModule : MonoBehaviour, IDialogueService
    {
        [SerializeField, Tooltip("對話框畫面（DialogueViewBase 的任一實作）。")]
        private DialogueViewBase view;

        [SerializeField, Tooltip("開始對話或選擇選項後忽略推進鍵的秒數（unscaled），避免同一次按鍵直接跳過下一句。")]
        private float advanceGuardSeconds = 0.1f;

        private GameStateManager _state;
        private InputReader _input;
        private DialogueRunner _runner;
        private DialogueCommandExecutor _commands;
        private UnityEngine.Object _initiator;
        private bool _running;
        private bool _choicesShown;
        private float _guardUntil;

        /// <inheritdoc />
        public event Action<DialogueData> DialogueStarted;

        /// <inheritdoc />
        public event Action<DialogueResult> DialogueEnded;

        /// <inheritdoc />
        public bool IsRunning => _running;

        private void Awake()
        {
            _runner = new DialogueRunner(new CoreStateConditionEvaluator());
            _runner.Warning += HandleRunnerWarning;
            _commands = DialogueCommandExecutor.CreateDefault();
            CoreServices.Register<IDialogueService>(this);
        }

        private void Start()
        {
            CoreServices.WhenReady(Bind);
        }

        private void OnDestroy()
        {
            if (_input != null) _input.DialogueAdvancePressed -= HandleAdvance;
            if (_state != null) _state.StateChanged -= HandleStateChanged;
            if (_runner != null) _runner.Warning -= HandleRunnerWarning;
            CoreServices.Unregister<IDialogueService>(this);
        }

        private void Bind()
        {
            if (this == null) return;
            if (CoreServices.TryGet(out _state)) _state.StateChanged += HandleStateChanged;
            if (CoreServices.TryGet(out _input)) _input.DialogueAdvancePressed += HandleAdvance;
        }

        /// <summary>註冊或覆寫資料指令的處理函式（擴充新指令類型用）。</summary>
        public void RegisterCommandHandler(DialogueCommandType type, Action<string> handler)
        {
            _commands.Register(type, handler);
        }

        /// <inheritdoc />
        public bool StartDialogue(DialogueData data, UnityEngine.Object initiator = null)
        {
            if (data == null || _running || _state == null) return false;
            if (_state.CurrentState != GameState.Exploration) return false;
            if (!_runner.Start(data))
            {
                Debug.LogWarning($"[DialogueModule] 對話 {data.name} 沒有可播放的台詞（全部被條件跳過或為空）。", data);
                return false;
            }
            if (!_state.TryChangeState(GameState.Dialogue)) return false;

            _running = true;
            _initiator = initiator;
            _guardUntil = Time.unscaledTime + advanceGuardSeconds;
            if (view != null) view.SetVisible(true);
            ShowCurrentLine();
            Trace($"開始 {data.name}");
            DialogueStarted?.Invoke(data);
            return true;
        }

        private void Update()
        {
            // 逐字顯示完才出現選項，讓玩家先看完問題。
            if (!_running || _choicesShown || !_runner.HasChoices) return;
            if (view != null && view.IsRevealing) return;
            _choicesShown = true;
            if (view != null) view.ShowChoices(_runner.Choices, HandleChoice);
        }

        private void HandleAdvance()
        {
            if (!_running || Time.unscaledTime < _guardUntil) return;
            if (view != null && view.IsRevealing)
            {
                view.CompleteReveal();
                return;
            }
            if (_runner.HasChoices) return; // 等玩家選擇
            _runner.Advance();
            AfterStep();
        }

        private void HandleChoice(int optionIndex)
        {
            if (!_running || !_choicesShown) return;
            string label = optionIndex >= 0 && optionIndex < _runner.Choices.Count ? _runner.Choices[optionIndex].Text : "?";
            if (!_runner.Choose(optionIndex)) return;
            Trace($"選擇 [{optionIndex}] {label}");
            _guardUntil = Time.unscaledTime + advanceGuardSeconds;
            AfterStep();
        }

        private void AfterStep()
        {
            if (_runner.IsFinished) Finish(true);
            else ShowCurrentLine();
        }

        private void ShowCurrentLine()
        {
            _choicesShown = false;
            if (view == null) return;
            view.HideChoices();
            view.ShowLine(_runner.CurrentLine);
        }

        // 被外部切離 Dialogue（例：讀檔、回標題）時強制中止：不執行指令。
        private void HandleStateChanged(GameState from, GameState to)
        {
            if (_running && from == GameState.Dialogue && to != GameState.Dialogue) Finish(false);
        }

        private void Finish(bool completed)
        {
            DialogueData root = _runner.Root;
            UnityEngine.Object initiator = _initiator;
            string resultCode = _runner.ResultCode;
            _running = false;
            _choicesShown = false;
            _initiator = null;
            if (view != null) view.SetVisible(false);

            if (completed) _commands.Execute(_runner.CollectCommandsOnComplete(), HandleRunnerWarning);
            var result = new DialogueResult(root, initiator, completed, resultCode);
            Trace($"結束 {(root != null ? root.name : "null")} completed={completed} result='{result.ResultCode}' choices=[{string.Join(", ", _runner.ChoiceTrail)}]");
            DialogueEnded?.Invoke(result);

            // 訂閱端（例：ScriptedEncounter）可能已切去 Transitioning 開戰；仍在 Dialogue 才切回探索。
            if (completed && _state != null && _state.CurrentState == GameState.Dialogue)
            {
                _state.TryChangeState(GameState.Exploration);
            }
        }

        private void HandleRunnerWarning(string message)
        {
            Debug.LogWarning($"[DialogueModule] {message}", this);
        }

        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
        private static void Trace(string message)
        {
            Debug.Log($"[DialogueModule] {message}");
        }
    }
}
