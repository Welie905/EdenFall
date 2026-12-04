using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Exploration
{
    /// <summary>
    /// F 鍵可互動物件的基底：需要一個 Collider（建議 Trigger、Layer = Interactable），
    /// 由玩家身上的 <see cref="PlayerInteractor"/> 以範圍查詢找到最近者並顯示提示。
    /// </summary>
    public abstract class Interactable : MonoBehaviour
    {
        [SerializeField, Tooltip("靠近時顯示的提示文字（例：「F 對話」）。")]
        private string prompt = "F 互動";

        /// <summary>提示文字。</summary>
        public virtual string Prompt => prompt;

        /// <summary>目前可否互動（例如已拾取、條件不符時回傳 false）。</summary>
        public virtual bool CanInteract => isActiveAndEnabled;

        /// <summary>執行互動。</summary>
        public abstract void Interact(ExplorationController player);

        /// <summary>發布提示訊息給 UI。</summary>
        protected static void Notify(string message) => ExplorationEvents.RaiseNotification(message);
    }
}
