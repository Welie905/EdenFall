using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 2D 戰鬥相機（Phase 2；Phase 3 加入 <see cref="Shake"/> 鏡頭震動，由 <see cref="CameraShakeDriver"/> 觸發）。
    /// 預設「整場入鏡」：依目前畫面比例放大正交尺寸，讓場地左右邊界（＋邊距）完整入鏡、畫面底部對齊地面，
    /// 場地牆即是鏡頭邊界，玩家與敵人都不會離開視野；關閉時改為水平跟隨玩家並夾在場地邊界內。
    /// Renderer Index 1（Battle2D_Renderer）與 Culling Mask 在場景的 Camera 上設定；Tag 需為 MainCamera，
    /// 讓唯一的 AudioListener 跟隨。
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class BattleCamera2D : MonoBehaviour
    {
        [SerializeField, Tooltip("場地左邊界（世界 X，左牆內側）。")]
        private float minX = 990f;

        [SerializeField, Tooltip("場地右邊界（世界 X，右牆內側）。")]
        private float maxX = 1010f;

        [SerializeField, Tooltip("勾選：整個場地永遠完整入鏡（相機固定置中、依畫面比例縮放）。取消：水平跟隨玩家。")]
        private bool fitArenaToView = true;

        [SerializeField, Tooltip("整場入鏡時，左右邊界外多露出的距離（世界單位），讓牆面可見。")]
        private float edgePadding = 0.5f;

        [SerializeField, Tooltip("整場入鏡時，畫面下緣對齊的世界 Y（通常為地面底部）。")]
        private float viewBottomY = -2f;

        [SerializeField, Tooltip("跟隨平滑時間（秒）。")]
        private float smoothTime = 0.12f;

        private Camera _camera;
        private Transform _target;
        private float _velocityX;
        private float _baseOrthoSize;
        private readonly CameraShakeEnvelope _shake = new CameraShakeEnvelope();
        private Vector3 _shakeOffset;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _baseOrthoSize = _camera.orthographicSize;
        }

        private void Start()
        {
            ApplyFraming();
            SnapToTarget();
        }

        /// <summary>設定跟隨目標並立即對齊。</summary>
        public void SetTarget(Transform target)
        {
            _target = target;
            ApplyFraming();
            SnapToTarget();
        }

        /// <summary>觸發鏡頭震動（是否允許震動由呼叫端依設定判斷）。</summary>
        /// <param name="amplitude">最大位移（世界單位）。</param>
        /// <param name="duration">持續秒數（受 timeScale 影響，暫停時凍結）。</param>
        public void Shake(float amplitude, float duration)
        {
            _shake.Add(amplitude, duration);
        }

        private void LateUpdate()
        {
            // 先拿掉上一幀的震動位移，跟隨與構圖都以未震動的位置計算。
            transform.position -= _shakeOffset;
            // 每幀重算，視窗縮放或切換解析度時邊界仍與鏡頭一致。
            ApplyFraming();
            Vector3 p = transform.position;
            float targetX = _target != null ? _target.position.x : p.x;
            p.x = Mathf.SmoothDamp(p.x, ClampX(targetX), ref _velocityX, smoothTime, Mathf.Infinity, Time.deltaTime);
            transform.position = p;
            float amplitude = _shake.Tick(Time.deltaTime);
            _shakeOffset = amplitude > 0f ? (Vector3)(Random.insideUnitCircle * amplitude) : Vector3.zero;
            transform.position += _shakeOffset;
        }

        private void SnapToTarget()
        {
            transform.position -= _shakeOffset;
            _shakeOffset = Vector3.zero;
            Vector3 p = transform.position;
            p.x = ClampX(_target != null ? _target.position.x : p.x);
            transform.position = p;
            _velocityX = 0f;
        }

        private void ApplyFraming()
        {
            if (!fitArenaToView || _camera == null || !_camera.orthographic) return;
            float size = BattleCameraFraming.RequiredOrthoSize(minX, maxX, edgePadding, _camera.aspect, _baseOrthoSize);
            _camera.orthographicSize = size;
            Vector3 p = transform.position;
            p.y = viewBottomY + size;
            transform.position = p;
        }

        private float ClampX(float x)
        {
            float halfWidth = _camera != null && _camera.orthographic ? _camera.orthographicSize * _camera.aspect : 0f;
            return BattleCameraFraming.ClampCenterX(x, minX, maxX, halfWidth);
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
