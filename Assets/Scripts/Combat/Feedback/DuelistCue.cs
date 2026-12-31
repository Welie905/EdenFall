using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 困難模式敵人的佔位表現（由 AI 在執行期加上，不需改 Prefab）：以傾斜、壓縮與疊色讓玩家讀得懂招式，並在頭頂顯示架勢條。
    /// AI 只呼叫「何時、哪個動作」；正式美術進場後改寫本檔的外觀即可，AI 不需改。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DuelistCue : MonoBehaviour
    {
        private static readonly Color FlashColor = new Color(1f, 1f, 1f, 0.95f);
        private static readonly Color StanceColor = new Color(0.25f, 0.7f, 1f, 0.6f);
        private static readonly Color BrokenColor = new Color(1f, 0.65f, 0.1f, 0.75f);
        private static readonly Color WarnColor = new Color(1f, 0.05f, 0.05f, 0.9f);
        private static readonly Color EnragedColor = new Color(1f, 0.15f, 0.1f, 0.3f);
        private const float FlashDuration = 0.14f;
        private const float BarWidth = 1.2f;

        private EnemyCombatant _self;
        private Transform _visuals;
        private SpriteRenderer _body;
        private SpriteRenderer _overlay;
        private GameObject _bar;
        private Transform _barFill;
        private float _lean;
        private float _height = 1f;
        private float _currentLean;
        private float _currentHeight = 1f;
        private float _poseSpeed = 10f;
        private float _flashLeft;
        private float _brokenLeft;
        private float _guardLeft;
        private bool _stance;
        private bool _enraged;
        private bool _warning;
        private float _baseHeight = 1f;

        /// <summary>建立疊色與架勢條；<paramref name="self"/> 需有 Visuals/Body。</summary>
        public void Build(EnemyCombatant self)
        {
            _self = self;
            _visuals = self.Visuals;
            Transform body = _visuals != null ? _visuals.Find("Body") : null;
            _body = body != null ? body.GetComponent<SpriteRenderer>() : null;
            if (_body == null) return;
            _baseHeight = _visuals.localScale.y; // 老鼠的 Visuals 本來就壓扁

            _overlay = Copy("DuelOverlay", body, _body.size, 3);
            _overlay.color = Color.clear;

            _bar = new GameObject("PostureBar");
            _bar.transform.SetParent(transform, false);
            _bar.transform.localPosition = new Vector3(0f, (body.localPosition.y + _body.size.y * 0.5f) * _baseHeight + 0.75f, 0f);
            Copy("Back", _bar.transform, new Vector2(BarWidth + 0.06f, 0.16f), 6).color = new Color(0.08f, 0.08f, 0.1f, 0.85f);
            SpriteRenderer fill = Copy("Fill", _bar.transform, new Vector2(BarWidth, 0.1f), 7);
            fill.color = BrokenColor;
            _barFill = fill.transform;
            SetPosture(0f);
        }

        /// <summary>更新架勢條（0～1）；從中間往兩側長，空的時候隱藏。</summary>
        public void SetPosture(float normalized)
        {
            if (_bar == null) return;
            _bar.SetActive(normalized > 0.01f);
            _barFill.localScale = new Vector3(Mathf.Clamp01(normalized), 1f, 1f);
        }

        /// <summary>前搖：後仰蓄勢；地面震波則整個人蹲扁，提示要跳。</summary>
        public void Windup(bool ground = false)
        {
            if (ground) Pose(0f, 0.68f, 9f);
            else Pose(14f, 0.94f, 9f);
        }

        /// <summary>判定前一刻的白色閃光。</summary>
        public void Flash() => _flashLeft = FlashDuration;

        /// <summary>沒有 TelegraphController 的敵人出紅光招：整個身體閃紅，直到這一下打完。</summary>
        public void Warn(bool active) => _warning = active;

        /// <summary>出手：快速前傾。</summary>
        public void Strike() => Pose(-20f, 1.04f, 40f);

        /// <summary>收招破綻：身體下沉。</summary>
        public void Recover() => Pose(-8f, 0.88f, 8f);

        /// <summary>回到站姿。</summary>
        public void Relax()
        {
            if (_brokenLeft <= 0f) Pose(0f, 1f, 8f); // 崩潰中維持跪姿
        }

        /// <summary>閃避：壓低。</summary>
        public void Evade() => Pose(-16f, 0.75f, 40f);

        /// <summary>盾反架勢（身體變藍、站定）。</summary>
        public void Stance(bool active)
        {
            _stance = active;
            if (active) Pose(4f, 0.92f, 20f);
        }

        /// <summary>盾擋下普攻：短暫亮藍。</summary>
        public void Guard() => _guardLeft = FlashDuration;

        /// <summary>架勢崩潰：跪地並閃橘光。</summary>
        public void Broken(float duration)
        {
            _brokenLeft = duration;
            Pose(18f, 0.72f, 20f);
        }

        /// <summary>激怒：之後身體一直帶紅。</summary>
        public void Enrage()
        {
            _enraged = true;
            _flashLeft = FlashDuration;
            Pose(8f, 1.15f, 14f);
        }

        private void Pose(float lean, float height, float speed)
        {
            _lean = lean;
            _height = height;
            _poseSpeed = speed;
        }

        private void LateUpdate()
        {
            if (_overlay == null) return;
            float dt = Time.deltaTime;
            float blend = 1f - Mathf.Exp(-_poseSpeed * dt);
            _currentLean = Mathf.Lerp(_currentLean, _lean, blend);
            _currentHeight = Mathf.Lerp(_currentHeight, _height, blend);
            ApplyPose();

            if (_flashLeft > 0f) _flashLeft -= dt;
            if (_guardLeft > 0f) _guardLeft -= dt;
            if (_brokenLeft > 0f && (_brokenLeft -= dt) <= 0f) Relax();
            _overlay.color = _flashLeft > 0f ? FlashColor
                : _brokenLeft > 0f ? BrokenColor * new Color(1f, 1f, 1f, 0.6f + 0.4f * Mathf.Sin(Time.time * 18f))
                : _warning ? WarnColor * new Color(1f, 1f, 1f, 0.65f + 0.35f * Mathf.Sin(Time.time * 45f))
                : _stance || _guardLeft > 0f ? StanceColor
                : _self.IsEvading ? new Color(0f, 0f, 0f, 0.55f)
                : _enraged ? EnragedColor
                : Color.clear;
        }

        // 後仰為正；以腳底為軸，依面向鏡像。
        private void ApplyPose()
        {
            _visuals.localRotation = Quaternion.Euler(0f, 0f, _currentLean * _self.Facing);
            Vector3 scale = _visuals.localScale;
            _visuals.localScale = new Vector3(scale.x, _baseHeight * _currentHeight, scale.z);
        }

        private void OnDisable()
        {
            if (_overlay == null) return;
            _overlay.color = Color.clear;
            _bar.SetActive(false);
            _currentLean = 0f;
            _currentHeight = 1f;
            ApplyPose();
        }

        private SpriteRenderer Copy(string objectName, Transform parent, Vector2 size, int orderOffset)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(parent, false);
            var copy = go.AddComponent<SpriteRenderer>();
            copy.sprite = _body.sprite;
            copy.sharedMaterial = _body.sharedMaterial;
            copy.drawMode = SpriteDrawMode.Sliced;
            copy.size = size;
            copy.sortingLayerID = _body.sortingLayerID;
            copy.sortingOrder = _body.sortingOrder + orderOffset;
            return copy;
        }
    }
}
