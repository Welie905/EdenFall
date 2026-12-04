using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 色塊佔位提示：用一個 SpriteRenderer 方塊表示動作。
    /// 進度樣式：<see cref="ProgressStyle.Blink"/> 進度越高閃越快、滿了常亮（蓄力）；
    /// <see cref="ProgressStyle.Fill"/> 由左往右填滿（飲用進度條）；<see cref="ProgressStyle.Solid"/> 單純顯示（格擋、攻擊判定）。
    /// <see cref="CombatCue.Trigger"/> 以觸發色短暫閃一下。正式特效上線後以其他 <see cref="CombatCue"/> 取代即可。
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class BlockCue : CombatCue
    {
        /// <summary>進度顯示方式。</summary>
        public enum ProgressStyle
        {
            /// <summary>單純顯示，不理會進度。</summary>
            Solid,
            /// <summary>閃爍，進度越高越快；進度滿時常亮並改用滿格色。</summary>
            Blink,
            /// <summary>寬度依進度由左往右填滿。</summary>
            Fill,
        }

        [SerializeField, Tooltip("色塊大小（世界單位，Sprite 需為 Sliced 繪製模式）。")]
        private Vector2 size = new Vector2(0.25f, 0.25f);

        [SerializeField, Tooltip("顯示中的顏色。")]
        private Color color = new Color(1f, 0.75f, 0.2f, 1f);

        [SerializeField, Tooltip("進度滿時的顏色（Blink／Fill）。")]
        private Color fullColor = new Color(1f, 1f, 0.6f, 1f);

        [SerializeField, Tooltip("進度顯示方式。")]
        private ProgressStyle progressStyle = ProgressStyle.Solid;

        [SerializeField, Tooltip("Blink：進度 0 時的閃爍頻率（Hz）。")]
        private float minBlinkHz = 3f;

        [SerializeField, Tooltip("Blink：進度接近滿時的閃爍頻率（Hz）。")]
        private float maxBlinkHz = 12f;

        [SerializeField, Tooltip("Trigger 一次性閃色的顏色。")]
        private Color triggerColor = Color.white;

        [SerializeField, Tooltip("Trigger 一次性閃色持續秒數。")]
        private float triggerDuration = 0.25f;

        private SpriteRenderer _renderer;
        private Vector3 _baseLocalPosition;
        private float _progress;
        private float _phase;
        private float _triggerLeft;

        private void Awake()
        {
            _renderer = GetComponent<SpriteRenderer>();
            _baseLocalPosition = transform.localPosition;
            ApplyWidth(1f);
            _renderer.enabled = false;
        }

        /// <inheritdoc />
        public override void SetProgress(float progress01)
        {
            _progress = Mathf.Clamp01(progress01);
        }

        /// <inheritdoc />
        public override void Trigger()
        {
            _triggerLeft = Mathf.Max(0.01f, triggerDuration);
            ApplyWidth(1f);
            _renderer.color = triggerColor;
            _renderer.enabled = true;
        }

        /// <inheritdoc />
        protected override void OnPlay()
        {
            _progress = 0f;
            _phase = 0f;
            Refresh(0f);
        }

        /// <inheritdoc />
        protected override void OnStop()
        {
            if (_triggerLeft <= 0f) _renderer.enabled = false;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_triggerLeft > 0f)
            {
                _triggerLeft -= dt;
                if (_triggerLeft > 0f) return;
                if (!IsPlaying)
                {
                    _renderer.enabled = false;
                    return;
                }
            }
            if (IsPlaying) Refresh(dt);
        }

        private void Refresh(float dt)
        {
            switch (progressStyle)
            {
                case ProgressStyle.Blink:
                    _phase = CueBlink.Advance(_phase, dt, _progress, minBlinkHz, maxBlinkHz);
                    ApplyWidth(1f);
                    _renderer.color = _progress >= 1f ? fullColor : color;
                    _renderer.enabled = CueBlink.IsVisible(_phase, _progress);
                    break;
                case ProgressStyle.Fill:
                    ApplyWidth(_progress);
                    _renderer.color = _progress >= 1f ? fullColor : color;
                    _renderer.enabled = _progress > 0f;
                    break;
                default:
                    ApplyWidth(1f);
                    _renderer.color = color;
                    _renderer.enabled = true;
                    break;
            }
        }

        private void ApplyWidth(float fraction)
        {
            if (_renderer == null) return;
            float width = size.x * Mathf.Clamp01(fraction);
            if (_renderer.drawMode != SpriteDrawMode.Simple) _renderer.size = new Vector2(width, size.y);
            // Fill 時以左緣為錨點：往右偏移未填滿的一半。
            transform.localPosition = _baseLocalPosition - new Vector3((size.x - width) * 0.5f, 0f, 0f);
        }
    }
}
