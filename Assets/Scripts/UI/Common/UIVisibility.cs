using UnityEngine;
using UnityEngine.EventSystems;

namespace EdenFall.UI
{
    /// <summary>
    /// UI 共用小工具：以 CanvasGroup 顯示／隱藏面板（不 SetActive，避免訂閱中斷），以及設定鍵盤焦點。
    /// </summary>
    internal static class UIVisibility
    {
        /// <summary>顯示或隱藏 CanvasGroup（同時控制互動與射線阻擋）。</summary>
        public static void SetVisible(CanvasGroup group, bool visible)
        {
            if (group == null) return;
            group.alpha = visible ? 1f : 0f;
            group.interactable = visible;
            group.blocksRaycasts = visible;
        }

        /// <summary>將 EventSystem 焦點設到指定物件（鍵盤操作用）。</summary>
        public static void Select(Component target)
        {
            if (target == null || EventSystem.current == null) return;
            EventSystem.current.SetSelectedGameObject(target.gameObject);
        }
    }
}
