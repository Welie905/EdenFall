using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>
    /// 頓幀控制器（Bootstrap 常駐）：在戰鬥中短暫降低 <see cref="Time.timeScale"/> 製造打擊停頓。
    /// 不修改 <see cref="GameStateManager"/>，改由本元件讓路：只在 <see cref="GameState.Combat"/> 生效；
    /// 全域狀態一切換（暫停、戰鬥結束、撤退等）立即結束頓幀，切到暫停時不碰 timeScale，其餘狀態還原為 1。
    /// 頓幀倒數使用真實時間（unscaled），為 docs/00 §4.3 列出的例外。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HitStopController : MonoBehaviour, IHitStopService
    {
        [SerializeField, Tooltip("關閉後所有頓幀請求都會略過（除錯或比較手感用）。")]
        private bool hitStopEnabled = true;

        [SerializeField, Min(0f), Tooltip("單次頓幀的時長上限（真實秒數），避免設定失誤造成長時間卡頓。")]
        private float maxDuration = 0.3f;

        [SerializeField, Tooltip("（僅 Editor／Debug 版）在 Console 記錄每次頓幀的開始與結束，供手測後讀日誌確認。")]
        private bool logHitStops = true;

        private GameStateManager _state;
        private float _remaining;
        private float _scale = 1f;

        /// <inheritdoc />
        public bool IsActive => _remaining > 0f;

        private void Awake()
        {
            CoreServices.Register<IHitStopService>(this);
        }

        private void Start()
        {
            if (CoreServices.TryGet(out _state)) _state.StateChanged += HandleStateChanged;
        }

        private void OnDestroy()
        {
            if (_state != null) _state.StateChanged -= HandleStateChanged;
            if (IsActive) End(restore: _state == null || HitStopRules.ShouldRestoreOnStateChange(_state.CurrentState), "元件銷毀");
            CoreServices.Unregister<IHitStopService>(this);
        }

        /// <inheritdoc />
        public void Request(float duration, float timeScale)
        {
            if (!hitStopEnabled || duration <= 0f) return;
            if (_state == null || _state.CurrentState != GameState.Combat) return;

            float clamped = duration < maxDuration ? duration : maxDuration;
            HitStopRules.Merge(_remaining, _scale, clamped, timeScale, out _remaining, out _scale);
            Time.timeScale = _scale;
            Trace($"請求 {clamped:F2}s ×{timeScale:F2} → 剩餘 {_remaining:F2}s、timeScale {_scale:F2}");
        }

        private void Update()
        {
            if (!IsActive) return;
            _remaining = HitStopRules.Tick(_remaining, Time.unscaledDeltaTime);
            if (!IsActive) End(restore: _state != null && _state.CurrentState == GameState.Combat, "時間到");
        }

        private void HandleStateChanged(GameState from, GameState to)
        {
            if (IsActive) End(restore: HitStopRules.ShouldRestoreOnStateChange(to), $"狀態切換 {from} → {to}");
        }

        private void End(bool restore, string reason = "元件銷毀")
        {
            _remaining = 0f;
            _scale = 1f;
            if (restore) Time.timeScale = 1f;
            Trace($"結束（{reason}），timeScale = {Time.timeScale:F2}");
        }

        private void Trace(string message)
        {
#if UNITY_EDITOR || DEBUG
            if (logHitStops) Debug.Log($"[HitStop] {message}（frame={Time.frameCount}）", this);
#endif
        }
    }
}
