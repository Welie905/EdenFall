using System;
using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>
    /// 全域 7 態狀態機（Bootstrap 常駐）：拒絕非法轉換、暫停時控制 <c>Time.timeScale</c>、
    /// 視窗失焦自動暫停，並發布 <see cref="StateChanged"/> 給 InputReader 與 UI。
    /// </summary>
    public sealed class GameStateManager : MonoBehaviour
    {
        [SerializeField, Tooltip("視窗失去焦點時，Exploration／Combat 自動進入 Paused。")]
        private bool pauseOnFocusLoss = true;

        private readonly GameStateMachine _machine = new GameStateMachine(GameState.Transitioning);
        private InputReader _input;

        /// <summary>狀態切換後觸發（舊狀態, 新狀態）。</summary>
        public event Action<GameState, GameState> StateChanged;

        /// <summary>目前狀態。</summary>
        public GameState CurrentState => _machine.Current;

        /// <summary>進入暫停前的狀態（只會是 Exploration 或 Combat）。</summary>
        public GameState PausedFrom => _machine.PausedFrom;

        /// <summary>目前是否可以手動存檔（只有探索暫停時）。</summary>
        public bool CanManualSave => GameStateRules.CanManualSave(_machine.Current, _machine.PausedFrom);

        private void Awake()
        {
            _machine.StateChanged += HandleMachineStateChanged;
            CoreServices.Register(this);
        }

        private void Start()
        {
            if (CoreServices.TryGet(out _input)) _input.PausePressed += HandlePausePressed;
        }

        private void OnDestroy()
        {
            if (_input != null) _input.PausePressed -= HandlePausePressed;
            _machine.StateChanged -= HandleMachineStateChanged;
            CoreServices.Unregister(this);
            Time.timeScale = 1f;
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && pauseOnFocusLoss) TryPause();
        }

        /// <summary>嘗試切換狀態；非法轉換時回傳 false（開發版輸出警告）。</summary>
        public bool TryChangeState(GameState next)
        {
            if (_machine.TryChange(next)) return true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.LogWarning($"[GameStateManager] 拒絕非法轉換：{_machine.Current} → {next}");
#endif
            return false;
        }

        /// <summary>從 Exploration／Combat 進入暫停；其他狀態不處理。</summary>
        public bool TryPause()
        {
            return GameStateRules.IsPausable(_machine.Current) && _machine.TryChange(GameState.Paused);
        }

        /// <summary>從 Paused 恢復到暫停前狀態。</summary>
        public bool TryResume()
        {
            return _machine.TryResume();
        }

        private void HandlePausePressed()
        {
            TryPause();
        }

        private void HandleMachineStateChanged(GameState from, GameState to)
        {
            // ESC 暫停統一用 timeScale = 0；離開暫停（恢復、讀檔、回標題、撤退）一律還原。
            if (to == GameState.Paused) Time.timeScale = 0f;
            else if (from == GameState.Paused) Time.timeScale = 1f;

            StateChanged?.Invoke(from, to);
        }
    }
}
