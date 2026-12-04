using System;
using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Dialogue
{
    /// <summary>
    /// Phase 2 暫代對話服務（Bootstrap 常駐，實作 <see cref="IDialogueService"/>）：逐句播放 <see cref="DialogueData"/>，
    /// 開始時切 Dialogue 狀態（UI Map，鎖探索與 ESC）；播完時執行資料指令（給／收道具、設旗標）、發布結果，
    /// 若狀態仍是 Dialogue 再切回 Exploration。Phase 4 由 DialogueModule 整個替換，呼叫端不需修改。
    /// </summary>
    public sealed class PlaceholderDialogueService : MonoBehaviour, IDialogueService
    {
        [SerializeField, Tooltip("對話框畫面。")]
        private PlaceholderDialogueView view;

        [SerializeField, Tooltip("開始對話後忽略推進鍵的秒數（unscaled），避免同一次按鍵直接跳過第一句。")]
        private float advanceGuardSeconds = 0.1f;

        private GameStateManager _state;
        private InputReader _input;
        private DialogueData _current;
        private UnityEngine.Object _initiator;
        private int _lineIndex;
        private float _guardUntil;

        /// <inheritdoc />
        public event Action<DialogueData> DialogueStarted;

        /// <inheritdoc />
        public event Action<DialogueResult> DialogueEnded;

        /// <inheritdoc />
        public bool IsRunning => _current != null;

        private void Awake()
        {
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
            CoreServices.Unregister<IDialogueService>(this);
        }

        private void Bind()
        {
            if (this == null) return;
            if (CoreServices.TryGet(out _state)) _state.StateChanged += HandleStateChanged;
            if (CoreServices.TryGet(out _input)) _input.DialogueAdvancePressed += HandleAdvance;
        }

        /// <inheritdoc />
        public bool StartDialogue(DialogueData data, UnityEngine.Object initiator = null)
        {
            if (data == null || IsRunning || _state == null) return false;
            if (data.Lines.Count == 0)
            {
                Debug.LogWarning($"[PlaceholderDialogueService] 對話 {data.name} 沒有台詞。", data);
                return false;
            }
            if (_state.CurrentState != GameState.Exploration || !_state.TryChangeState(GameState.Dialogue)) return false;

            _current = data;
            _initiator = initiator;
            _lineIndex = 0;
            _guardUntil = Time.unscaledTime + advanceGuardSeconds;
            if (view != null)
            {
                view.SetVisible(true);
                view.ShowLine(data.Lines[0]);
            }
            DialogueStarted?.Invoke(data);
            return true;
        }

        private void HandleAdvance()
        {
            if (!IsRunning || Time.unscaledTime < _guardUntil) return;
            _lineIndex++;
            if (_lineIndex < _current.Lines.Count)
            {
                if (view != null) view.ShowLine(_current.Lines[_lineIndex]);
                return;
            }
            Finish(true);
        }

        // 被外部切離 Dialogue（例：讀檔、回標題）時強制中止：不執行指令。
        private void HandleStateChanged(GameState from, GameState to)
        {
            if (IsRunning && from == GameState.Dialogue && to != GameState.Dialogue) Finish(false);
        }

        private void Finish(bool completed)
        {
            DialogueData data = _current;
            UnityEngine.Object initiator = _initiator;
            _current = null;
            _initiator = null;
            if (view != null) view.SetVisible(false);

            if (completed) ExecuteCommands(data);
            DialogueEnded?.Invoke(new DialogueResult(data, initiator, completed));

            // 訂閱端（例：ScriptedEncounter）可能已切去 Transitioning 開戰；仍在 Dialogue 才切回探索。
            if (completed && _state != null && _state.CurrentState == GameState.Dialogue)
            {
                _state.TryChangeState(GameState.Exploration);
            }
        }

        private static void ExecuteCommands(DialogueData data)
        {
            if (data == null) return;
            CoreServices.TryGet(out InventoryManager inventory);
            CoreServices.TryGet(out StoryFlags flags);
            foreach (DialogueCommand command in data.CommandsOnComplete)
            {
                if (command == null) continue;
                switch (command.type)
                {
                    case DialogueCommandType.GiveKeyItem:
                        if (inventory != null) inventory.AddKeyItem(command.argument);
                        break;
                    case DialogueCommandType.TakeKeyItem:
                        if (inventory != null) inventory.RemoveKeyItem(command.argument);
                        break;
                    case DialogueCommandType.SetStoryFlag:
                        if (flags != null) flags.Set(command.argument);
                        break;
                }
            }
        }
    }
}
