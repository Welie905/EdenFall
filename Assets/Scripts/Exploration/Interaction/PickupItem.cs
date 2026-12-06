using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Exploration
{
    /// <summary>
    /// 一次性拾取物（補品、投擲物、關鍵道具、隱藏房裝備）：拾取時登記 <see cref="PersistentId"/> 至 WorldStateRegistry
    /// 並移除物件；讀檔後由 PersistentId 於 Start() 自我銷毀。裝備加成由 PlayerStats 依 WorldStateRegistry 重算，這裡不加數值。
    /// </summary>
    [RequireComponent(typeof(PersistentId))]
    public sealed class PickupItem : Interactable
    {
        [SerializeField, Tooltip("拾取補品數（超過上限不發放）。")]
        private int potions;

        [SerializeField, Tooltip("拾取投擲物數（超過上限不發放）。")]
        private int throwables;

        [SerializeField, Tooltip("拾取的關鍵道具 ID（KeyItemIds；可空）。")]
        private string keyItemId = string.Empty;

        [SerializeField, Tooltip("拾取後的提示文字（例：「取得 攻擊裝備 +3」）。")]
        private string pickupMessage = "取得道具";

        [SerializeField, Tooltip("補品已滿而無法全部拾取時的提示。")]
        private string potionFullMessage = "補品已滿";

        private PersistentId _id;
        private bool _taken;

        /// <summary>任一拾取物成功拾取時觸發（拾取物的世界座標），供音效使用；補品已滿而未拾取時不觸發。</summary>
        public static event System.Action<Vector3> PickedUp;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            PickedUp = null;
        }

        /// <inheritdoc />
        public override bool CanInteract => base.CanInteract && !_taken;

        private void Awake()
        {
            _id = GetComponent<PersistentId>();
        }

        /// <inheritdoc />
        public override void Interact(ExplorationController player)
        {
            if (_taken || !CoreServices.TryGet(out InventoryManager inventory)) return;

            if (potions > 0 && inventory.Potions >= inventory.MaxPotions && throwables <= 0 && string.IsNullOrEmpty(keyItemId))
            {
                // 只有補品且已滿：不拾取，留在原地。
                Notify(potionFullMessage);
                return;
            }

            _taken = true;
            int grantedPotions = potions > 0 ? inventory.AddPotions(potions) : 0;
            if (throwables > 0) inventory.SetThrowables(inventory.Throwables + throwables);
            if (!string.IsNullOrEmpty(keyItemId)) inventory.AddKeyItem(keyItemId);
            _id.MarkCleared();

            Notify(grantedPotions < potions ? $"{pickupMessage}（{potionFullMessage}）" : pickupMessage);
            PickedUp?.Invoke(transform.position);
            Destroy(gameObject);
        }
    }
}
