using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 2D 戰鬥相機（Phase 2，不含震動）：水平跟隨玩家並夾在場地邊界內。
    /// Renderer Index 1（Battle2D_Renderer）與 Culling Mask 在場景的 Camera 上設定；Tag 需為 MainCamera，
    /// 讓唯一的 AudioListener 跟隨。
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class BattleCamera2D : MonoBehaviour
    {
        [SerializeField, Tooltip("場地左邊界（世界 X）；相機中心不超出 左邊界＋半寬。")]
        private float minX = 990f;

        [SerializeField, Tooltip("場地右邊界（世界 X）。")]
        private float maxX = 1010f;

        [SerializeField, Tooltip("跟隨平滑時間（秒）。")]
        private float smoothTime = 0.12f;

        private Camera _camera;
        private Transform _target;
        private float _velocityX;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        /// <summary>設定跟隨目標並立即對齊。</summary>
        public void SetTarget(Transform target)
        {
            _target = target;
            if (_target == null) return;
            Vector3 p = transform.position;
            p.x = ClampX(_target.position.x);
            transform.position = p;
            _velocityX = 0f;
        }

        private void LateUpdate()
        {
            if (_target == null) return;
            Vector3 p = transform.position;
            p.x = Mathf.SmoothDamp(p.x, ClampX(_target.position.x), ref _velocityX, smoothTime, Mathf.Infinity, Time.deltaTime);
            transform.position = p;
        }

        private float ClampX(float x)
        {
            float halfWidth = _camera != null && _camera.orthographic ? _camera.orthographicSize * _camera.aspect : 0f;
            float lo = minX + halfWidth;
            float hi = maxX - halfWidth;
            return lo > hi ? (minX + maxX) * 0.5f : Mathf.Clamp(x, lo, hi);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            float y = transform.position.y;
            Gizmos.DrawLine(new Vector3(minX, y - 5f, 0f), new Vector3(minX, y + 5f, 0f));
            Gizmos.DrawLine(new Vector3(maxX, y - 5f, 0f), new Vector3(maxX, y + 5f, 0f));
        }
    }
}
