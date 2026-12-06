using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Exploration
{
    /// <summary>
    /// 掛在 Player3DRoot：LMB 按住進入投擲瞄準（持有 0 時不進入），以世界空間 <see cref="LineRenderer"/> 畫拋物線與落點，
    /// 放開擲出並立即扣 1 個投擲物；RMB 取消（不扣）；暫停、對話、傳送（切離 Exploration Map）自動取消。
    /// </summary>
    [RequireComponent(typeof(ExplorationController))]
    [DisallowMultipleComponent]
    public sealed class PlayerThrower : MonoBehaviour
    {
        [SerializeField, Tooltip("投擲物 Prefab。")]
        private ThrowableProjectile projectilePrefab;

        [SerializeField, Tooltip("拋物線 LineRenderer（世界座標）。")]
        private LineRenderer trajectoryLine;

        [SerializeField, Tooltip("落點指示物（可空）。")]
        private Transform landingMarker;

        [SerializeField, Tooltip("滑鼠瞄準射線可命中的 Layer（地面與敵人）。")]
        private LayerMask aimLayers = ~0;

        [SerializeField, Tooltip("出手點相對玩家的高度（公尺）。")]
        private float releaseHeight = 1.2f;

        [SerializeField, Tooltip("最遠投擲水平距離（公尺）。")]
        private float maxRange = 10f;

        [SerializeField, Tooltip("水平飛行速度（公尺／秒），決定飛行時間。")]
        private float horizontalSpeed = 12f;

        [SerializeField, Tooltip("拋物線取樣點數。")]
        private int trajectorySegments = 24;

        private ExplorationController _player;
        private Collider _playerCollider;
        private InputReader _input;
        private GameStateManager _state;
        private bool _aiming;
        private Vector3 _launchVelocity;
        private Vector3 _origin;
        private float _flightTime;

        /// <summary>是否瞄準中。</summary>
        public bool IsAiming => _aiming;

        /// <summary>投擲物實際擲出（已扣數量並發射）時觸發，供音效使用。</summary>
        public event System.Action Thrown;

        private void Awake()
        {
            _player = GetComponent<ExplorationController>();
            _playerCollider = GetComponent<Collider>();
            ShowTrajectory(false);
        }

        private void Start()
        {
            CoreServices.WhenReady(Bind);
        }

        private void OnDestroy()
        {
            if (_input == null) return;
            _input.ThrowPressed -= HandleThrowPressed;
            _input.ThrowReleased -= HandleThrowReleased;
            _input.CancelThrowPressed -= CancelAim;
            _input.HeldStatesReset -= CancelAim;
        }

        private void Bind()
        {
            if (this == null) return;
            CoreServices.TryGet(out _state);
            if (!CoreServices.TryGet(out _input)) return;
            _input.ThrowPressed += HandleThrowPressed;
            _input.ThrowReleased += HandleThrowReleased;
            _input.CancelThrowPressed += CancelAim;
            _input.HeldStatesReset += CancelAim;
        }

        private bool CanThrow => _state != null && _state.CurrentState == GameState.Exploration && _player.IsActiveInWorld;

        private void HandleThrowPressed()
        {
            if (!CanThrow || projectilePrefab == null) return;
            if (!CoreServices.TryGet(out InventoryManager inventory) || inventory.Throwables <= 0) return;
            SetAiming(true);
        }

        private void HandleThrowReleased()
        {
            if (!_aiming) return;
            SetAiming(false);
            if (!CanThrow || !CoreServices.TryGet(out InventoryManager inventory)) return;
            // 投出瞬間即扣除數量。
            if (!inventory.TryConsumeThrowable()) return;
            ThrowableProjectile projectile = Instantiate(projectilePrefab, _origin, Quaternion.identity);
            projectile.Launch(_launchVelocity, _playerCollider);
            Thrown?.Invoke();
        }

        private void CancelAim()
        {
            if (_aiming) SetAiming(false);
        }

        private void SetAiming(bool aiming)
        {
            _aiming = aiming;
            ShowTrajectory(aiming);
            ExplorationEvents.RaiseThrowAimingChanged(aiming);
        }

        private void Update()
        {
            if (!_aiming) return;
            if (!CanThrow)
            {
                CancelAim();
                return;
            }
            UpdateSolution();
            DrawTrajectory();
        }

        private void UpdateSolution()
        {
            _origin = transform.position + Vector3.up * releaseHeight;
            Vector3 target = GetAimPoint();
            Vector3 flat = new Vector3(target.x - _origin.x, 0f, target.z - _origin.z);
            if (flat.magnitude > maxRange)
            {
                flat = flat.normalized * maxRange;
                target = new Vector3(_origin.x + flat.x, target.y, _origin.z + flat.z);
            }
            _flightTime = Mathf.Clamp(flat.magnitude / Mathf.Max(0.1f, horizontalSpeed), 0.25f, 2f);
            Vector3 g = Physics.gravity;
            _launchVelocity = (target - _origin - 0.5f * g * _flightTime * _flightTime) / _flightTime;
            if (landingMarker != null) landingMarker.position = target + Vector3.up * 0.02f;
        }

        private Vector3 GetAimPoint()
        {
            Camera cam = Camera.main;
            Vector3 fallback = transform.position + transform.forward * 3f;
            if (cam == null || _input == null) return fallback;
            Ray ray = cam.ScreenPointToRay(_input.PointerPosition);
            if (Physics.Raycast(ray, out RaycastHit hit, 200f, aimLayers, QueryTriggerInteraction.Ignore)) return hit.point;
            // 沒打到東西時改用玩家腳底高度的水平面。
            var plane = new Plane(Vector3.up, transform.position);
            return plane.Raycast(ray, out float enter) ? ray.GetPoint(enter) : fallback;
        }

        private void DrawTrajectory()
        {
            if (trajectoryLine == null) return;
            int segments = Mathf.Max(2, trajectorySegments);
            trajectoryLine.positionCount = segments + 1;
            Vector3 g = Physics.gravity;
            for (int i = 0; i <= segments; i++)
            {
                float t = _flightTime * i / segments;
                trajectoryLine.SetPosition(i, _origin + _launchVelocity * t + 0.5f * g * t * t);
            }
        }

        private void ShowTrajectory(bool visible)
        {
            if (trajectoryLine != null)
            {
                trajectoryLine.useWorldSpace = true;
                trajectoryLine.enabled = visible;
            }
            if (landingMarker != null) landingMarker.gameObject.SetActive(visible);
        }
    }
}
