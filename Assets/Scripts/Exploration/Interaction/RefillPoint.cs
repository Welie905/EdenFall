using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Exploration
{
    /// <summary>
    /// 可重複使用的補充點（不掛 PersistentId）：廢品堆只補投擲物；強制戰門前補給點同時補滿 HP、補品與投擲物。
    /// 補滿的上限讀自 PlayerStats／InventoryManager，不在這裡寫死。
    /// </summary>
    public sealed class RefillPoint : Interactable
    {
        [SerializeField, Tooltip("回滿 HP。")]
        private bool restoreHp;

        [SerializeField, Tooltip("補品補滿至上限。")]
        private bool refillPotions;

        [SerializeField, Tooltip("投擲物補滿至上限。")]
        private bool refillThrowables = true;

        [SerializeField, Tooltip("補充後的提示文字。")]
        private string message = "投擲物已補滿";

        /// <summary>任一補充點被使用時觸發（補充點的世界座標），供音效使用。</summary>
        public static event System.Action<Vector3> Refilled;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Refilled = null;
        }

        /// <inheritdoc />
        public override void Interact(ExplorationController player)
        {
            if (restoreHp && CoreServices.TryGet(out PlayerStats stats)) stats.RestoreFull();
            if (CoreServices.TryGet(out InventoryManager inventory))
            {
                if (refillPotions) inventory.RefillPotions();
                if (refillThrowables) inventory.RefillThrowables();
            }
            Notify(message);
            Refilled?.Invoke(transform.position);
        }
    }
}
