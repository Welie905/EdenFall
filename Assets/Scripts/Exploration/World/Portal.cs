using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Exploration
{
    /// <summary>
    /// 雙向傳送門的一側：3D 玩家進入 Trigger 時請求 SceneFlowController 執行 7 步傳送。
    /// 「正向抵達自動存檔」只勾在往前推進方向那一側（<see cref="autosaveOnArrival"/>），不在程式寫死門名。
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class Portal : MonoBehaviour
    {
        [SerializeField, Tooltip("目標探索場景名（需在 Build Settings 中）。")]
        private string targetSceneName = string.Empty;

        [SerializeField, Tooltip("目標場景的 SpawnPoint ID（必須在目標場景回程門的 Trigger 之外）。")]
        private string targetSpawnPointId = string.Empty;

        [SerializeField, Tooltip("勾選：從此門出發抵達目標場景後寫入自動存檔（只勾正向那一側，例：Portal_D/E/F 往前）。")]
        private bool autosaveOnArrival;

        /// <summary>任一傳送門的傳送請求被接受時觸發（傳送門的世界座標），供音效使用；被拒絕（傳送中、對話中等）時不觸發。</summary>
        public static event System.Action<Vector3> TransitionStarted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            TransitionStarted = null;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!CoreServices.IsReady) return;
            Rigidbody body = other.attachedRigidbody;
            if (body == null || body.GetComponent<ExplorationController>() == null) return;
            if (!CoreServices.TryGet(out SceneFlowController flow)) return;

            // 狀態非 Exploration（傳送中、對話中等）時 SceneFlowController 會拒絕，不會重複觸發。
            if (flow.RequestPortalTransition(targetSceneName, targetSpawnPointId, autosaveOnArrival))
            {
                TransitionStarted?.Invoke(transform.position);
            }
        }

        private void OnValidate()
        {
            Collider trigger = GetComponent<Collider>();
            if (trigger != null && !trigger.isTrigger)
            {
                Debug.LogWarning($"[Portal] {name} 的 Collider 需勾選 Is Trigger。", this);
            }
        }

        private void OnDrawGizmos()
        {
            Collider trigger = GetComponent<Collider>();
            if (trigger == null) return;
            Gizmos.color = autosaveOnArrival ? new Color(1f, 0.6f, 0.1f, 0.35f) : new Color(0.6f, 0.3f, 1f, 0.35f);
            Bounds b = trigger.bounds;
            Gizmos.DrawCube(b.center, b.size);
        }
    }
}
