using System.Collections.Generic;
using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 遠程慢速投射物（docs/02 §3）：水平直線飛行，以 OverlapCircle 查詢 Hurtbox2D。
    /// 命中玩家時：閃避中穿過繼續飛；普通格擋或受擊後消失；完美格擋時反彈回敵方方向，
    /// 改為打敵人並以原攻擊力計傷（傷害公式同玩家普攻，附帶敵人的一般受擊硬直）。
    /// 自身實作 <see cref="ICombatant"/>，讓玩家的完美格擋能透過 OnParried 通知反彈。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyProjectile2D : MonoBehaviour, ICombatant
    {
        [SerializeField, Tooltip("飛行速度（公尺／秒）；慢速，讓玩家有時間判斷格擋時機。")]
        private float speed = 4f;

        [SerializeField, Tooltip("反彈後的速度倍率。")]
        private float reflectSpeedMultiplier = 1.5f;

        [SerializeField, Tooltip("存在秒數上限，逾時自動消失（反彈時重新計時）。")]
        private float lifetime = 6f;

        [SerializeField, Tooltip("命中判定半徑（公尺）。")]
        private float radius = 0.25f;

        [SerializeField, Tooltip("玩家受擊 Layer（敵方投射物查詢用）。")]
        private LayerMask playerLayers;

        [SerializeField, Tooltip("敵人受擊 Layer（反彈後查詢用）。")]
        private LayerMask enemyLayers;

        [SerializeField, Tooltip("翻轉飛行方向的視覺子物件（可留空）。")]
        private Transform visuals;

        private static readonly Collider2D[] s_results = new Collider2D[8];
        private readonly HashSet<ICombatant> _passedThrough = new HashSet<ICombatant>();
        private int _attack;
        private int _direction = 1;
        private float _currentSpeed;
        private float _age;
        private bool _launched;
        private bool _parryRequested;
        private bool _finished;

        /// <inheritdoc />
        public CombatTeam Team { get; private set; } = CombatTeam.Enemy;
        /// <inheritdoc />
        public bool IsAlive => !_finished;
        /// <inheritdoc />
        public int Facing => _direction;
        /// <inheritdoc />
        public Transform Root => transform;

        /// <summary>是否已被反彈。</summary>
        public bool Reflected => Team == CombatTeam.Player;

        private void Reset()
        {
            playerLayers = LayerMask.GetMask("Player2D");
            enemyLayers = LayerMask.GetMask("Enemy2D");
        }

        /// <summary>發射：<paramref name="attack"/> 為已套用招式倍率的攻擊力，<paramref name="direction"/> 為 +1 右／-1 左。</summary>
        public void Launch(int attack, int direction)
        {
            _attack = Mathf.Max(0, attack);
            _direction = direction >= 0 ? 1 : -1;
            _currentSpeed = speed;
            _age = 0f;
            Team = CombatTeam.Enemy;
            _passedThrough.Clear();
            _launched = true;
            ApplyVisualDirection();
        }

        private void Update()
        {
            if (!_launched || _finished) return;
            float dt = Time.deltaTime;
            transform.position += new Vector3(_direction * _currentSpeed * dt, 0f, 0f);
            _age += dt;
            if (_age >= lifetime) Finish();
        }

        private void FixedUpdate()
        {
            if (_launched && !_finished) Query();
        }

        private void Query()
        {
            var filter = new ContactFilter2D
            {
                useTriggers = true,
                useLayerMask = true,
                layerMask = Reflected ? enemyLayers : playerLayers,
            };
            int count = Physics2D.OverlapCircle(transform.position, radius, filter, s_results);
            for (int i = 0; i < count; i++)
            {
                Collider2D hit = s_results[i];
                s_results[i] = null;
                if (_finished || hit == null) continue;
                Hurtbox2D hurtbox = hit.GetComponent<Hurtbox2D>();
                ICombatant target = hurtbox != null ? hurtbox.Owner : null;
                if (target == null || !target.IsAlive || target.Team == Team || _passedThrough.Contains(target)) continue;

                _parryRequested = false;
                bool landed = target.ReceiveAttack(new AttackInfo(this, _attack, false, false));
                if (_parryRequested)
                {
                    Reflect(target);
                    return;
                }
                if (landed)
                {
                    Finish();
                    return;
                }
                _passedThrough.Add(target); // 閃避穿身：同一目標不再判定
            }
        }

        private void Reflect(ICombatant parrier)
        {
            Team = CombatTeam.Player;
            _direction = -_direction;
            _currentSpeed = speed * Mathf.Max(0.1f, reflectSpeedMultiplier);
            _age = 0f;
            _passedThrough.Clear();
            _passedThrough.Add(parrier);
            ApplyVisualDirection();
#if UNITY_EDITOR || DEBUG
            Debug.Log($"[EnemyProjectile2D] 完美格擋反彈，攻擊力 {_attack}");
#endif
        }

        private void ApplyVisualDirection()
        {
            if (visuals == null) return;
            Vector3 scale = visuals.localScale;
            scale.x = Mathf.Abs(scale.x) * _direction;
            visuals.localScale = scale;
        }

        private void Finish()
        {
            if (_finished) return;
            _finished = true;
            Destroy(gameObject);
        }

        /// <inheritdoc />
        public bool ReceiveAttack(in AttackInfo info) => false; // 投射物不可被打掉，只能閃、擋或彈反

        /// <inheritdoc />
        public void OnParried(ICombatant parrier)
        {
            _parryRequested = true;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}
