using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>
    /// 累計遊玩時間（探索、對話、戰鬥中計時；暫停時 timeScale = 0 自然停止）。供結算畫面摘要。
    /// </summary>
    public sealed class PlayTimeTracker : MonoBehaviour, IResettableSystem
    {
        private GameStateManager _state;

        /// <summary>本局累計秒數。</summary>
        public float PlayTimeSeconds { get; private set; }

        private void Awake()
        {
            CoreServices.Register(this);
        }

        private void Start()
        {
            CoreServices.TryGet(out _state);
        }

        private void OnDestroy()
        {
            CoreServices.Unregister(this);
        }

        private void Update()
        {
            if (_state == null) return;
            GameState current = _state.CurrentState;
            if (current == GameState.Exploration || current == GameState.Dialogue || current == GameState.Combat)
            {
                PlayTimeSeconds += Time.deltaTime;
            }
        }

        /// <inheritdoc />
        public void ResetSession() => PlayTimeSeconds = 0f;

        /// <inheritdoc />
        public void ApplySaveData(SaveData data) => PlayTimeSeconds = Mathf.Max(0f, data.playTimeSeconds);

        /// <inheritdoc />
        public void CaptureSaveData(SaveData data) => data.playTimeSeconds = PlayTimeSeconds;
    }
}
