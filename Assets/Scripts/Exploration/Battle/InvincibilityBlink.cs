using UnityEngine;

namespace EdenFall.Exploration
{
    /// <summary>
    /// 3D 端短暫無敵（撤退／敗北還原後 3 秒）：倒數期間以 Renderer.enabled 閃爍視覺，
    /// 不動 GameObject 的啟用狀態（避免和停放／凍結的 Visuals 開關衝突）。
    /// </summary>
    public sealed class InvincibilityBlink
    {
        private readonly float _interval;
        private Renderer[] _renderers = new Renderer[0];
        private float _timeLeft;
        private float _blinkClock;

        /// <summary>是否無敵中。</summary>
        public bool IsActive => _timeLeft > 0f;

        /// <summary>建立；<paramref name="interval"/> 為閃爍切換間隔。</summary>
        public InvincibilityBlink(float interval = 0.1f)
        {
            _interval = Mathf.Max(0.02f, interval);
        }

        /// <summary>開始無敵並指定要閃爍的視覺根物件。</summary>
        public void Start(float duration, GameObject visualsRoot)
        {
            _timeLeft = Mathf.Max(0f, duration);
            _blinkClock = 0f;
            _renderers = visualsRoot != null ? visualsRoot.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
        }

        /// <summary>推進倒數；結束時恢復顯示。</summary>
        public void Tick(float deltaTime)
        {
            if (_timeLeft <= 0f) return;
            _timeLeft -= deltaTime;
            _blinkClock += deltaTime;
            bool visible = _timeLeft <= 0f || Mathf.FloorToInt(_blinkClock / _interval) % 2 == 0;
            SetVisible(visible);
            if (_timeLeft <= 0f) _timeLeft = 0f;
        }

        /// <summary>立即結束並恢復顯示。</summary>
        public void Stop()
        {
            _timeLeft = 0f;
            SetVisible(true);
        }

        private void SetVisible(bool visible)
        {
            foreach (Renderer r in _renderers)
            {
                if (r != null) r.enabled = visible;
            }
        }
    }
}
