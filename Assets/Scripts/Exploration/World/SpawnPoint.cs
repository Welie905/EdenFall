using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Exploration
{
    /// <summary>
    /// 出生點：Portal 抵達、自動存檔讀回、直啟時的玩家落點。
    /// 必須放在回程 Portal 的 Trigger 範圍之外，並面向離開門的方向；每個探索場景恰好一個勾選 IsDefault。
    /// </summary>
    public sealed class SpawnPoint : MonoBehaviour, ISpawnPoint
    {
        [SerializeField, Tooltip("出生點 ID（同場景內唯一，例：FromSC002_PortalA）。Portal 與自動存檔以此對應。")]
        private string spawnId = string.Empty;

        [SerializeField, Tooltip("場景預設出生點（直啟、找不到 ID 時使用）。每個探索場景恰好勾一個。")]
        private bool isDefault;

        /// <inheritdoc />
        public string SpawnId => spawnId;

        /// <inheritdoc />
        public bool IsDefault => isDefault;

        /// <inheritdoc />
        public Vector3 Position => transform.position;

        /// <inheritdoc />
        public float Yaw => transform.eulerAngles.y;

        private void OnDrawGizmos()
        {
            Gizmos.color = isDefault ? new Color(0.2f, 1f, 0.3f) : new Color(0.3f, 0.7f, 1f);
            Vector3 p = transform.position;
            Gizmos.DrawWireSphere(p + Vector3.up * 0.1f, 0.35f);
            Gizmos.DrawLine(p + Vector3.up * 0.1f, p + Vector3.up * 0.1f + transform.forward * 1f);
        }
    }
}
