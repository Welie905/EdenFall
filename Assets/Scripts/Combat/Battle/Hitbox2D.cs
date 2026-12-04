using System.Collections.Generic;
using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 攻擊判定框：開關由狀態機依數值表秒數控制（不用 Animation Event）。
    /// 開啟期間每個物理幀以 OverlapBox 查詢 Hurtbox2D，同一次開啟對同一目標只命中一次。
    /// 以查詢取代 Trigger 回呼，不受碰撞矩陣與觸發時序影響。
    /// </summary>
    public sealed class Hitbox2D : MonoBehaviour
    {
        [SerializeField, Tooltip("判定框中心相對擁有者的偏移（朝右時；朝左自動鏡像）。")]
        private Vector2 offset = new Vector2(0.8f, 0f);

        [SerializeField, Tooltip("判定框大小（公尺）。")]
        private Vector2 size = new Vector2(1.2f, 1.0f);

        [SerializeField, Tooltip("要查詢的受擊 Layer（玩家打 Enemy2D、敵人打 Player2D）。")]
        private LayerMask targetLayers;

        private static readonly Collider2D[] s_results = new Collider2D[16];
        private readonly HashSet<ICombatant> _alreadyHit = new HashSet<ICombatant>();
        private ICombatant _owner;
        private AttackInfo _info;
        private int _facing = 1;
        private ContactFilter2D _filter;

        /// <summary>是否開啟中。</summary>
        public bool IsActive { get; private set; }

        /// <summary>判定框目前的世界中心（已依面向鏡像；供表現層對位）。</summary>
        public Vector2 WorldCenter => Center;

        /// <summary>判定框大小（公尺）。</summary>
        public Vector2 Size => size;

        private void Awake()
        {
            _owner = GetComponentInParent<ICombatant>();
            _filter = new ContactFilter2D { useTriggers = true, useLayerMask = true, layerMask = targetLayers };
        }

        /// <summary>開啟判定。</summary>
        public void Activate(in AttackInfo info, int facing)
        {
            _info = info;
            _facing = facing >= 0 ? 1 : -1;
            _alreadyHit.Clear();
            IsActive = true;
            Query();
        }

        /// <summary>關閉判定。</summary>
        public void Deactivate()
        {
            IsActive = false;
            _alreadyHit.Clear();
        }

        private void FixedUpdate()
        {
            if (IsActive) Query();
        }

        private Vector2 Center => (Vector2)transform.position + new Vector2(offset.x * _facing, offset.y);

        private void Query()
        {
            int count = Physics2D.OverlapBox(Center, size, 0f, _filter, s_results);
            for (int i = 0; i < count; i++)
            {
                Collider2D hit = s_results[i];
                s_results[i] = null;
                if (hit == null || !IsActive) continue;
                Hurtbox2D hurtbox = hit.GetComponent<Hurtbox2D>();
                ICombatant target = hurtbox != null ? hurtbox.Owner : null;
                if (target == null || target == _owner || !target.IsAlive) continue;
                if (_owner != null && target.Team == _owner.Team) continue;
                if (!_alreadyHit.Add(target)) continue;
                target.ReceiveAttack(_info);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.4f);
            int facing = Application.isPlaying ? _facing : 1;
            Vector3 center = transform.position + new Vector3(offset.x * facing, offset.y, 0f);
            Gizmos.DrawCube(center, new Vector3(size.x, size.y, 0.05f));
        }
    }
}
