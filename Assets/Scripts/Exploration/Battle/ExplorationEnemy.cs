using System.Collections.Generic;
using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Exploration
{
    /// <summary>
    /// 3D 敵人實體（1 個實體 = 1 組編隊）：巡邏 → 發現玩家後追擊 → 夠近時衝刺；撤退／敗北還原後 3 秒無敵閃爍。
    /// 只在 Exploration 狀態行動；戰鬥中由 ExplorationFreezer 經 <see cref="IFreezable"/> 凍結。
    /// 碰到玩家時交給玩家身上的 <see cref="EncounterTrigger"/> 判定開戰型態。外觀形式未定，先用佔位方塊。
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(PersistentId))]
    [DisallowMultipleComponent]
    public sealed class ExplorationEnemy : MonoBehaviour, IFreezable
    {
        private enum Mode { Patrol, Chase, Dash }

        [SerializeField, Tooltip("此實體代表的編隊。")]
        private BattleEncounterProfile profile;

        [SerializeField, Tooltip("視覺子物件（無敵閃爍與 Billboard 只作用於此）。")]
        private GameObject visuals;

        [SerializeField, Tooltip("巡邏路徑點（依序往返）；空清單則原地待命。")]
        private List<Transform> patrolPoints = new List<Transform>();

        [SerializeField, Tooltip("巡邏速度（公尺／秒）。")]
        private float patrolSpeed = 1.8f;

        [SerializeField, Tooltip("追擊速度（公尺／秒）。")]
        private float chaseSpeed = 3.2f;

        [SerializeField, Tooltip("發現玩家距離（EnemyDetectRange）。")]
        private float detectRange = 8f;

        [SerializeField, Tooltip("放棄追擊距離（需大於發現距離）。")]
        private float loseRange = 12f;

        [SerializeField, Tooltip("進入衝刺的距離（DashTriggerRange）。")]
        private float dashTriggerRange = 3f;

        [SerializeField, Tooltip("衝刺速度（公尺／秒）。")]
        private float dashSpeed = 8f;

        [SerializeField, Tooltip("衝刺持續秒數。")]
        private float dashDuration = 0.5f;

        [SerializeField, Tooltip("衝刺後冷卻秒數。")]
        private float dashCooldown = 1.5f;

        [SerializeField, Tooltip("抵達巡邏點後停留秒數。")]
        private float patrolWait = 1f;

        private Rigidbody _rb;
        private PersistentId _id;
        private readonly InvincibilityBlink _blink = new InvincibilityBlink();
        private GameStateManager _state;
        private Mode _mode = Mode.Patrol;
        private int _patrolIndex;
        private float _waitLeft;
        private float _dashLeft;
        private float _dashCooldownLeft;
        private Vector3 _dashDirection;
        private bool _frozen;

        /// <summary>編隊設定。</summary>
        public BattleEncounterProfile Profile => profile;
        /// <summary>PersistentId。</summary>
        public string Id => _id != null ? _id.Id : string.Empty;
        /// <summary>是否處於追擊衝刺攻擊態（撞到玩家視為敵先碰到）。</summary>
        public bool IsDashing => _mode == Mode.Dash;
        /// <summary>是否無敵（不會開戰）。</summary>
        public bool IsInvincible => _blink.IsActive;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _id = GetComponent<PersistentId>();
            _rb.isKinematic = true;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
        }

        private void Start()
        {
            CoreServices.WhenReady(() => { if (this != null) CoreServices.TryGet(out _state); });
        }

        private bool CanAct => !_frozen && _state != null && _state.CurrentState == GameState.Exploration;

        private void Update()
        {
            if (_frozen) return;
            _blink.Tick(Time.deltaTime);
        }

        private void FixedUpdate()
        {
            if (!CanAct) return;
            float dt = Time.fixedDeltaTime;
            if (_dashCooldownLeft > 0f) _dashCooldownLeft -= dt;

            Vector3 playerPos;
            bool hasPlayer = TryGetPlayer(out playerPos);
            Vector3 toPlayer = hasPlayer ? Flat(playerPos - _rb.position) : Vector3.zero;
            float distance = toPlayer.magnitude;

            switch (_mode)
            {
                case Mode.Patrol:
                    if (hasPlayer && distance <= detectRange && !IsInvincible) _mode = Mode.Chase;
                    else Patrol(dt);
                    break;

                case Mode.Chase:
                    if (!hasPlayer || distance > loseRange)
                    {
                        _mode = Mode.Patrol;
                        break;
                    }
                    if (distance <= dashTriggerRange && _dashCooldownLeft <= 0f && !IsInvincible)
                    {
                        _mode = Mode.Dash;
                        _dashLeft = dashDuration;
                        _dashDirection = toPlayer.normalized;
                        break;
                    }
                    MoveTowards(toPlayer, chaseSpeed, dt);
                    break;

                case Mode.Dash:
                    _dashLeft -= dt;
                    MoveTowards(_dashDirection, dashSpeed, dt);
                    if (_dashLeft <= 0f)
                    {
                        _dashCooldownLeft = dashCooldown;
                        _mode = Mode.Chase;
                    }
                    break;
            }
        }

        private void Patrol(float dt)
        {
            if (patrolPoints.Count == 0) return;
            if (_waitLeft > 0f)
            {
                _waitLeft -= dt;
                return;
            }
            Transform point = patrolPoints[_patrolIndex % patrolPoints.Count];
            if (point == null) return;
            Vector3 toPoint = Flat(point.position - _rb.position);
            if (toPoint.magnitude < 0.2f)
            {
                _patrolIndex = (_patrolIndex + 1) % patrolPoints.Count;
                _waitLeft = patrolWait;
                return;
            }
            MoveTowards(toPoint, patrolSpeed, dt);
        }

        private void MoveTowards(Vector3 direction, float speed, float dt)
        {
            if (direction.sqrMagnitude < 0.0001f) return;
            Vector3 dir = direction.normalized;
            _rb.MovePosition(_rb.position + dir * speed * dt);
            _rb.MoveRotation(Quaternion.LookRotation(dir, Vector3.up));
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private static bool TryGetPlayer(out Vector3 position)
        {
            if (CoreServices.TryGet(out IPlayerAvatar avatar))
            {
                position = avatar.Position;
                return true;
            }
            position = Vector3.zero;
            return false;
        }

        // ------------------------------------------------------------------ 接觸

        private void OnTriggerEnter(Collider other) => HandleContact(other);

        private void OnTriggerStay(Collider other) => HandleContact(other);

        private void HandleContact(Collider other)
        {
            if (!CanAct || IsInvincible) return;
            Rigidbody body = other.attachedRigidbody;
            EncounterTrigger trigger = body != null ? body.GetComponent<EncounterTrigger>() : null;
            if (trigger != null) trigger.HandleEnemyContact(this);
        }

        /// <summary>被投擲物命中：玩家先制開戰。</summary>
        public void OnHitByThrowable()
        {
            if (!CanAct || IsInvincible) return;
            EncounterRequests.RequestEnemyEncounter(this, EncounterType.PlayerFirstStrike);
        }

        // ------------------------------------------------------------------ 結算後

        /// <summary>給予無敵閃爍（撤退、敗北還原後），並中止衝刺。</summary>
        public void GrantInvincibility(float duration)
        {
            _mode = Mode.Patrol;
            _dashCooldownLeft = dashCooldown;
            _blink.Start(duration, visuals);
        }

        /// <summary>瞬移回指定位置與朝向（敗北還原）。</summary>
        public void ResetTo(Vector3 position, float yaw)
        {
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            transform.SetPositionAndRotation(position, rotation);
            _rb.position = position;
            _rb.rotation = rotation;
            _mode = Mode.Patrol;
        }

        /// <inheritdoc />
        public void SetFrozen(bool frozen)
        {
            _frozen = frozen;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.5f, 0f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, detectRange);
            Gizmos.color = new Color(1f, 0f, 0f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, dashTriggerRange);
        }
    }
}
