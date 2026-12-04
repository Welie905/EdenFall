using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 受擊框：標記一個 Collider2D 屬於哪個 <see cref="ICombatant"/>（自 Root 往上找）。
    /// 放在 Player2D／Enemy2D Layer 的碰撞體上即可。
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    [DisallowMultipleComponent]
    public sealed class Hurtbox2D : MonoBehaviour
    {
        private ICombatant _owner;

        /// <summary>擁有者。</summary>
        public ICombatant Owner
        {
            get
            {
                if (_owner == null) _owner = GetComponentInParent<ICombatant>();
                return _owner;
            }
        }
    }
}
