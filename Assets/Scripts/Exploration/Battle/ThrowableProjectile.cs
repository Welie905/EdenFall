using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Exploration
{
    /// <summary>
    /// 3D 投擲物：沿拋物線飛行，命中 <see cref="ExplorationEnemy"/> 觸發先制開戰，碰到其他東西即消失。
    /// 生成於目前的探索場景（隨場景卸載）；戰鬥中經 <see cref="IFreezable"/> 凍結。
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class ThrowableProjectile : MonoBehaviour, IFreezable
    {
        [SerializeField, Tooltip("最長存在秒數（未命中任何東西時自動消失）。")]
        private float lifetime = 5f;

        private Rigidbody _rb;
        private Vector3 _frozenVelocity;
        private bool _frozen;
        private bool _consumed;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        /// <summary>發射：設定初速並忽略與投擲者的碰撞。</summary>
        public void Launch(Vector3 velocity, Collider ignore)
        {
            Collider own = GetComponent<Collider>();
            if (ignore != null && own != null) Physics.IgnoreCollision(own, ignore);
            _rb.linearVelocity = velocity;
        }

        private void Update()
        {
            if (_frozen) return;
            lifetime -= Time.deltaTime;
            if (lifetime <= 0f) Destroy(gameObject);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (_consumed || _frozen) return;
            _consumed = true;
            Rigidbody body = collision.rigidbody;
            ExplorationEnemy enemy = body != null ? body.GetComponent<ExplorationEnemy>() : collision.collider.GetComponentInParent<ExplorationEnemy>();
            if (enemy != null) enemy.OnHitByThrowable();
            Destroy(gameObject);
        }

        /// <inheritdoc />
        public void SetFrozen(bool frozen)
        {
            if (_frozen == frozen) return;
            _frozen = frozen;
            if (frozen)
            {
                _frozenVelocity = _rb.linearVelocity;
                _rb.isKinematic = true;
            }
            else
            {
                _rb.isKinematic = false;
                _rb.linearVelocity = _frozenVelocity;
            }
        }
    }
}
