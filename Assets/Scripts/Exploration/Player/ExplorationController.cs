using System;
using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Exploration
{
    /// <summary>
    /// 3D 玩家控制（Phase 1 精簡版：相機相對 8 向移動與跳躍）。掛在 Bootstrap 的 Player3DRoot，
    /// 實作 <see cref="IPlayerAvatar"/> 供 Core 的場景流程與存檔對齊、停放。
    /// 停放（Title／Ending）與凍結（戰鬥中）都只停控制、轉 isKinematic、隱藏 Visuals，不 SetActive(false) Root。
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [DisallowMultipleComponent]
    public sealed class ExplorationController : MonoBehaviour, IPlayerAvatar
    {
        [SerializeField, Tooltip("視覺子物件（模型）。停放／凍結時隱藏，碰撞體留在 Root。")]
        private GameObject visuals;

        [SerializeField, Tooltip("移動方向參考（通常是探索相機）；留空則使用 Camera.main。")]
        private Transform movementReference;

        [SerializeField, Tooltip("移動速度（公尺／秒）。")]
        private float moveSpeed = 5f;

        [SerializeField, Tooltip("轉身速度（度／秒）。")]
        private float turnSpeed = 720f;

        [SerializeField, Tooltip("起跳垂直速度（公尺／秒）。")]
        private float jumpVelocity = 5.5f;

        [SerializeField, Tooltip("地面判定用的球形射線半徑。")]
        private float groundCheckRadius = 0.25f;

        [SerializeField, Tooltip("地面判定距離（從腳底往下）。")]
        private float groundCheckDistance = 0.15f;

        [SerializeField, Tooltip("視為地面的 Layer（不要包含 Player3D 與 2D 戰鬥層）。")]
        private LayerMask groundLayers = ~0;
        [SerializeField, Min(0f), Tooltip("身體只有邊緣架在箱角上（地面判定沒命中）時，往外推開的水平速度（公尺／秒）；0 = 關閉。")]
        private float ledgePushSpeed = 1.5f;

        private Rigidbody _rb;
        private Collider _collider;
        private InputReader _input;
        private bool _parked = true;
        private bool _frozen;
        private bool _jumpQueued;
        private Vector3 _frozenVelocity;

        /// <summary>瞬移後觸發（位移量），供鏡頭呼叫 OnTargetObjectWarped。</summary>
        public event Action<Vector3> Warped;

        /// <summary>是否在世界中活動（未停放且未凍結）改變時觸發。</summary>
        public event Action<bool> ActiveInWorldChanged;

        /// <summary>起跳生效（已在地面並施加起跳速度）時觸發，供音效使用。</summary>
        public event Action Jumped;

        /// <inheritdoc />
        public Vector3 Position => _rb != null ? _rb.position : transform.position;

        /// <inheritdoc />
        public float Yaw => transform.eulerAngles.y;

        /// <summary>是否在世界中活動（可操控、有物理、可見）。</summary>
        public bool IsActiveInWorld => !_parked && !_frozen;

        /// <summary>是否站在地面。</summary>
        public bool IsGrounded { get; private set; }

        private void Reset()
        {
            groundLayers = ~LayerMask.GetMask("Player3D", "Battle2D", "Player2D", "Enemy2D", "Hitbox2D");
        }

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _collider = GetComponent<Collider>();
            _rb.constraints = RigidbodyConstraints.FreezeRotation;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            CoreServices.Register<IPlayerAvatar>(this);
            ApplyWorldPresence();
        }

        private void Start()
        {
            CoreServices.WhenReady(BindInput);
        }

        private void OnDestroy()
        {
            if (_input != null)
            {
                _input.ExplorationJumpPressed -= HandleJump;
                _input.HeldStatesReset -= HandleHeldStatesReset;
            }
            CoreServices.Unregister<IPlayerAvatar>(this);
        }

        private void BindInput()
        {
            if (this == null || !CoreServices.TryGet(out _input)) return;
            _input.ExplorationJumpPressed += HandleJump;
            _input.HeldStatesReset += HandleHeldStatesReset;
        }

        private void FixedUpdate()
        {
            if (!IsActiveInWorld) return;

            IsGrounded = CheckGrounded();
            Vector3 direction = GetMoveDirection();

            Vector3 velocity = _rb.linearVelocity;
            velocity.x = direction.x * moveSpeed;
            velocity.z = direction.z * moveSpeed;
            if (!IsGrounded && TryGetLedgeContact(out Vector3 contact))
                velocity += LedgeRules.PushVelocity(_collider.bounds.center, contact, velocity.y, ledgePushSpeed);
            bool jumped = _jumpQueued && IsGrounded;
            if (jumped) velocity.y = jumpVelocity;
            _jumpQueued = false;
            _rb.linearVelocity = velocity;
            if (jumped) Jumped?.Invoke();

            if (direction.sqrMagnitude > 0.0001f)
            {
                Quaternion target = Quaternion.LookRotation(direction, Vector3.up);
                _rb.MoveRotation(Quaternion.RotateTowards(_rb.rotation, target, turnSpeed * Time.fixedDeltaTime));
            }
        }

        /// <inheritdoc />
        public void WarpTo(Vector3 position, float yaw)
        {
            Vector3 delta = position - Position;
            if (!_rb.isKinematic) _rb.linearVelocity = Vector3.zero;
            _frozenVelocity = Vector3.zero;
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            transform.SetPositionAndRotation(position, rotation);
            _rb.position = position;
            _rb.rotation = rotation;
            Physics.SyncTransforms();
            Warped?.Invoke(delta);
        }

        /// <inheritdoc />
        public void SetParked(bool parked)
        {
            if (_parked == parked) return;
            _parked = parked;
            if (parked) _frozenVelocity = Vector3.zero;
            ApplyWorldPresence();
        }

        /// <summary>
        /// 戰鬥凍結／解凍：凍結時記下速度，解凍時恢復，確保返回探索後物理狀態完整。
        /// </summary>
        public void SetFrozen(bool frozen)
        {
            if (_frozen == frozen) return;
            if (frozen && !_rb.isKinematic) _frozenVelocity = _rb.linearVelocity;
            _frozen = frozen;
            ApplyWorldPresence();
        }

        private void ApplyWorldPresence()
        {
            bool active = IsActiveInWorld;
            if (!active && !_rb.isKinematic) _rb.linearVelocity = Vector3.zero;
            _rb.isKinematic = !active;
            if (active) _rb.linearVelocity = _frozenVelocity;
            if (visuals != null) visuals.SetActive(active);
            _jumpQueued = false;
            ActiveInWorldChanged?.Invoke(active);
        }

        private void HandleJump()
        {
            if (IsActiveInWorld) _jumpQueued = true;
        }

        private void HandleHeldStatesReset()
        {
            _jumpQueued = false;
        }

        private Vector3 GetMoveDirection()
        {
            Vector2 input = _input != null ? _input.ExplorationMove : Vector2.zero;
            if (input.sqrMagnitude < 0.0001f) return Vector3.zero;

            Transform reference = movementReference != null ? movementReference : (Camera.main != null ? Camera.main.transform : null);
            Vector3 forward = Vector3.forward;
            Vector3 right = Vector3.right;
            if (reference != null)
            {
                forward = Vector3.ProjectOnPlane(reference.forward, Vector3.up).normalized;
                right = Vector3.ProjectOnPlane(reference.right, Vector3.up).normalized;
            }
            Vector3 direction = forward * input.y + right * input.x;
            return Vector3.ClampMagnitude(direction, 1f);
        }

        private bool CheckGrounded()
        {
            Bounds bounds = _collider != null ? _collider.bounds : new Bounds(transform.position, Vector3.zero);
            // 起點在碰撞體內，SphereCast 會忽略自身碰撞體。
            Vector3 origin = new Vector3(bounds.center.x, bounds.min.y + groundCheckRadius + 0.05f, bounds.center.z);
            return Physics.SphereCast(origin, groundCheckRadius, Vector3.down, out _, groundCheckDistance + 0.05f,
                groundLayers, QueryTriggerInteraction.Ignore);
        }

        /// <summary>以接近身體寬度的球往下掃，找出地面判定漏掉、但身體邊緣正架著的接觸點。</summary>
        private bool TryGetLedgeContact(out Vector3 point)
        {
            point = default;
            if (ledgePushSpeed <= 0f || _collider == null) return false;
            Bounds bounds = _collider.bounds;
            float radius = Mathf.Min(bounds.extents.x, bounds.extents.z) * 0.95f;
            Vector3 origin = new Vector3(bounds.center.x, bounds.min.y + radius + 0.05f, bounds.center.z);
            if (!Physics.SphereCast(origin, radius, Vector3.down, out RaycastHit hit, groundCheckDistance + 0.05f,
                    groundLayers, QueryTriggerInteraction.Ignore)) return false;
            point = hit.point;
            return true;
        }
    }
}
