using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 攻擊判定框的表現驅動（掛在 Hitbox2D 同一物件；玩家與敵人共用）：
    /// 判定開啟期間播放提示，並把提示對齊判定框的位置與大小；關閉後多停留 <see cref="lingerTime"/> 秒，避免判定太短看不見。
    /// </summary>
    [RequireComponent(typeof(Hitbox2D))]
    [DisallowMultipleComponent]
    public sealed class HitboxCueDriver : MonoBehaviour
    {
        [SerializeField, Tooltip("判定開啟時顯示的提示（色塊佔位或正式特效）。")]
        private CombatCue cue;

        [SerializeField, Tooltip("勾選：每幀把提示移到判定框中心並縮放成判定框大小（提示本身大小需為 1×1）。")]
        private bool matchHitboxBounds = true;

        [SerializeField, Tooltip("判定關閉後提示多停留的秒數。")]
        private float lingerTime = 0.08f;

        private Hitbox2D _hitbox;
        private float _lingerLeft;

        private void Awake()
        {
            _hitbox = GetComponent<Hitbox2D>();
        }

        private void LateUpdate()
        {
            if (cue == null) return;
            if (_hitbox.IsActive)
            {
                _lingerLeft = lingerTime;
                cue.Play();
                if (matchHitboxBounds) AlignToHitbox();
                return;
            }

            if (!cue.IsPlaying) return;
            _lingerLeft -= Time.deltaTime;
            if (_lingerLeft <= 0f) cue.Stop();
        }

        private void OnDisable()
        {
            if (cue != null) cue.Stop();
        }

        private void AlignToHitbox()
        {
            Transform t = cue.transform;
            Vector2 center = _hitbox.WorldCenter;
            t.position = new Vector3(center.x, center.y, t.position.z);
            Vector2 size = _hitbox.Size;
            t.localScale = new Vector3(size.x, size.y, 1f);
        }
    }
}
