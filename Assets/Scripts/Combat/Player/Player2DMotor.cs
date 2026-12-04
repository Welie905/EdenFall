using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 2D 玩家移動（由 CombatStateMachine 驅動）：水平移動、跳躍、落地偵測、面向（只翻轉 Visuals）、
    /// 閃避衝刺與穿身（<c>Collider2D.excludeLayers</c>）、穿身結束仍重疊時延後恢復並微推開、受擊擊退。
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [DisallowMultipleComponent]
    public sealed class Player2DMotor : MonoBehaviour
    {
        [SerializeField, Tooltip("水平移動速度（公尺／秒）。")]
        private float moveSpeed = 6f;

        [SerializeField, Tooltip("跳躍高度（公尺）；起跳速度依重力換算。")]
        private float jumpHeight = 2.5f;

        [SerializeField, Tooltip("閃避衝刺速度（公尺／秒）。")]
        private float dodgeSpeed = 10f;

        [SerializeField, Tooltip("視為地面的 Layer（通常是 Battle2D）。")]
        private LayerMask groundLayers;

        [SerializeField, Tooltip("閃避時可穿過的 Layer（通常是 Enemy2D）。")]
        private LayerMask passThroughLayers;

        [SerializeField, Tooltip("落地偵測盒的高度（從碰撞體底部往下）。")]
        private float groundCheckDepth = 0.1f;

        [SerializeField, Tooltip("翻轉面向的視覺子物件（碰撞體留在 Root）。")]
        private Transform visuals;

        [SerializeField, Tooltip("穿身重疊超時後的水平推開速度（公尺／秒）。")]
        private float separationSpeed = 3f;

        private Rigidbody2D _rb;
        private Collider2D _collider;
        private float _moveInput;
        private bool _canMove;
        private bool _jumpQueued;
        private float _dodgeTimeLeft;
        private int _dodgeDirection;
        private float _overlapWaitLeft;
        private bool _passingThrough;
        private float _knockbackTimeLeft;
        private float _knockbackSpeed;
        private static readonly Collider2D[] s_overlaps = new Collider2D[8];

        /// <summary>面向（+1 右、-1 左）。</summary>
        public int Facing { get; private set; } = 1;

        /// <summary>是否站在地面。</summary>
        public bool IsGrounded { get; private set; } = true;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _collider = GetComponent<Collider2D>();
            _rb.freezeRotation = true;
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        }

        /// <summary>設定本幀水平輸入與可否移動（每幀由狀態機呼叫）。</summary>
        public void SetMoveInput(float horizontal, bool canMove)
        {
            _moveInput = Mathf.Clamp(horizontal, -1f, 1f);
            _canMove = canMove;
            if (canMove && Mathf.Abs(_moveInput) > 0.01f) SetFacing(_moveInput > 0f ? 1 : -1);
        }

        /// <summary>設定面向。</summary>
        public void SetFacing(int facing)
        {
            Facing = facing >= 0 ? 1 : -1;
            if (visuals != null)
            {
                Vector3 scale = visuals.localScale;
                scale.x = Mathf.Abs(scale.x) * Facing;
                visuals.localScale = scale;
            }
        }

        /// <summary>起跳（下一個物理幀施加）。</summary>
        public void Jump() => _jumpQueued = true;

        /// <summary>閃避衝刺：朝目前輸入方向（無輸入則面向）衝刺並穿過敵人。</summary>
        public void Dodge(float duration)
        {
            _dodgeDirection = Mathf.Abs(_moveInput) > 0.01f ? (_moveInput > 0f ? 1 : -1) : Facing;
            SetFacing(_dodgeDirection);
            _dodgeTimeLeft = Mathf.Max(0f, duration);
            _knockbackTimeLeft = 0f;
            SetPassThrough(true);
            _overlapWaitLeft = 0f;
        }

        /// <summary>閃避結束：若仍與敵人重疊，延後恢復碰撞（上限 <paramref name="overlapTimeout"/> 秒）。</summary>
        public void EndDodge(float overlapTimeout)
        {
            _dodgeTimeLeft = 0f;
            _overlapWaitLeft = Mathf.Max(0f, overlapTimeout);
            if (!IsOverlappingPassThrough()) SetPassThrough(false);
        }

        /// <summary>擊退：沿 <paramref name="direction"/>（+1／-1）在 <paramref name="duration"/> 內移動 <paramref name="distance"/>。</summary>
        public void Knockback(int direction, float distance, float duration)
        {
            if (duration <= 0f || distance <= 0f) return;
            _knockbackSpeed = (direction >= 0 ? 1f : -1f) * distance / duration;
            _knockbackTimeLeft = duration;
            _dodgeTimeLeft = 0f;
        }

        /// <summary>停止所有水平移動（死亡等）。</summary>
        public void Halt()
        {
            _moveInput = 0f;
            _canMove = false;
            _dodgeTimeLeft = 0f;
            _knockbackTimeLeft = 0f;
            _rb.linearVelocity = new Vector2(0f, _rb.linearVelocity.y);
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            IsGrounded = CheckGrounded();
            Vector2 velocity = _rb.linearVelocity;

            if (_dodgeTimeLeft > 0f)
            {
                _dodgeTimeLeft -= dt;
                velocity.x = _dodgeDirection * dodgeSpeed;
            }
            else if (_knockbackTimeLeft > 0f)
            {
                _knockbackTimeLeft -= dt;
                velocity.x = _knockbackSpeed;
            }
            else
            {
                velocity.x = _canMove ? _moveInput * moveSpeed : 0f;
            }

            if (_jumpQueued)
            {
                velocity.y = Mathf.Sqrt(2f * Mathf.Abs(Physics2D.gravity.y * _rb.gravityScale) * jumpHeight);
                _jumpQueued = false;
            }

            UpdateOverlapRecovery(dt, ref velocity);
            _rb.linearVelocity = velocity;
        }

        private void UpdateOverlapRecovery(float dt, ref Vector2 velocity)
        {
            if (!_passingThrough || _dodgeTimeLeft > 0f) return;
            if (!IsOverlappingPassThrough())
            {
                SetPassThrough(false);
                return;
            }
            _overlapWaitLeft -= dt;
            if (_overlapWaitLeft > 0f) return;
            // 超時仍重疊：微推開（往重疊物的反方向），直到分離後恢復碰撞。
            Collider2D other = s_overlaps[0];
            float away = other != null && other.bounds.center.x > _collider.bounds.center.x ? -1f : 1f;
            velocity.x = away * separationSpeed;
        }

        private void SetPassThrough(bool enabled)
        {
            _passingThrough = enabled;
            if (_collider != null) _collider.excludeLayers = enabled ? passThroughLayers : (LayerMask)0;
        }

        private bool IsOverlappingPassThrough()
        {
            if (_collider == null) return false;
            var filter = new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = passThroughLayers };
            return Physics2D.OverlapBox(_collider.bounds.center, _collider.bounds.size * 0.95f, 0f, filter, s_overlaps) > 0;
        }

        private bool CheckGrounded()
        {
            if (_collider == null) return true;
            Bounds b = _collider.bounds;
            Vector2 center = new Vector2(b.center.x, b.min.y - groundCheckDepth * 0.5f);
            Vector2 size = new Vector2(b.size.x * 0.9f, groundCheckDepth);
            var filter = new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = groundLayers };
            return Physics2D.OverlapBox(center, size, 0f, filter, s_overlaps) > 0 && _rb.linearVelocity.y <= 0.01f;
        }
    }
}
