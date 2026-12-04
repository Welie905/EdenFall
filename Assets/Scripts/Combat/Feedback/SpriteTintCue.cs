using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 染色佔位提示：Play 期間把目標 Sprite 染成指定顏色（可半透明），Stop 時還原；
    /// Trigger 短暫閃色後還原。用於閃避無敵、受擊硬直、開場硬直、彈反成功、喝完補品等「身體狀態」。
    /// 同一個目標可掛多個本元件；狀態互斥，同一時間只會有一個在顯示。
    /// </summary>
    public sealed class SpriteTintCue : CombatCue
    {
        [SerializeField, Tooltip("要染色的 Sprite（通常是 Visuals/Body）。")]
        private SpriteRenderer target;

        [SerializeField, Tooltip("染色顏色（Alpha 小於 1 即半透明）。")]
        private Color tint = new Color(1f, 0.3f, 0.3f, 1f);

        [SerializeField, Tooltip("Trigger 一次性閃色持續秒數。")]
        private float triggerDuration = 0.15f;

        private Color _original;
        private bool _hasOriginal;
        private float _triggerLeft;

        private void Awake()
        {
            CaptureOriginal();
        }

        /// <inheritdoc />
        public override void Trigger()
        {
            if (target == null) return;
            CaptureOriginal();
            _triggerLeft = Mathf.Max(0.01f, triggerDuration);
            target.color = tint;
        }

        /// <inheritdoc />
        protected override void OnPlay()
        {
            if (target == null) return;
            CaptureOriginal();
            target.color = tint;
        }

        /// <inheritdoc />
        protected override void OnStop()
        {
            if (target != null && _hasOriginal && _triggerLeft <= 0f) target.color = _original;
        }

        private void Update()
        {
            if (_triggerLeft <= 0f) return;
            _triggerLeft -= Time.deltaTime;
            if (_triggerLeft > 0f || target == null || !_hasOriginal) return;
            target.color = IsPlaying ? tint : _original;
        }

        private void OnDisable()
        {
            if (target != null && _hasOriginal) target.color = _original;
            _triggerLeft = 0f;
        }

        private void CaptureOriginal()
        {
            if (_hasOriginal || target == null) return;
            _original = target.color;
            _hasOriginal = true;
        }
    }
}
