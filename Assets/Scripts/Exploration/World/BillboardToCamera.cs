using UnityEngine;

namespace EdenFall.Exploration
{
    /// <summary>
    /// 掛在地圖固定 NPC 的 2D 立繪 Visuals（不是 Root）：每幀把旋轉對齊目前主相機，
    /// 讓立繪平面完全平行斜 45° 探索相機的成像平面，任何位置都不出現紙片斜切。
    /// 佔位物件可用 Quad（正面朝 -Z）或 SpriteRenderer。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BillboardToCamera : MonoBehaviour
    {
        [SerializeField, Tooltip("指定相機；留空則使用 Camera.main（目前啟用的主相機）。")]
        private Camera targetCamera;

        private void LateUpdate()
        {
            Camera cam = targetCamera != null ? targetCamera : Camera.main;
            if (cam == null) return;
            transform.rotation = cam.transform.rotation;
        }
    }
}
