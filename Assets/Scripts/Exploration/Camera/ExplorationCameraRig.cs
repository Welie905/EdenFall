using EdenFall.Core;
using Unity.Cinemachine;
using UnityEngine;

namespace EdenFall.Exploration
{
    /// <summary>
    /// 探索鏡頭（Bootstrap 常駐）：Cinemachine 3 固定斜 45° 跟隨玩家；玩家瞬移時呼叫
    /// <c>OnTargetObjectWarped</c> 防阻尼飛行；新場景啟用時綁定 SceneInfo 的局部 CameraBounds；
    /// 玩家停放或凍結時停用探索相機（戰鬥改由 2D 相機渲染）。
    /// </summary>
    public sealed class ExplorationCameraRig : MonoBehaviour
    {
        [SerializeField, Tooltip("3D 玩家控制器（跟隨目標與瞬移事件來源）。")]
        private ExplorationController player;

        [SerializeField, Tooltip("探索用 CinemachineCamera（Body 用 Follow、不設 Aim，固定斜 45° 角）。")]
        private CinemachineCamera virtualCamera;

        [SerializeField, Tooltip("鏡頭邊界限制器（可空）；場景沒有 CameraBounds 時自動停用。")]
        private CinemachineConfiner3D confiner;

        [SerializeField, Tooltip("輸出用的 Unity Camera（掛 CinemachineBrain，Tag 為 MainCamera）。")]
        private Camera outputCamera;

        private SceneFlowController _flow;

        private void Awake()
        {
            if (virtualCamera != null && player != null) virtualCamera.Follow = player.transform;
            BindBounds(null);
        }

        private void OnEnable()
        {
            if (player == null) return;
            player.Warped += HandleWarped;
            player.ActiveInWorldChanged += HandleActiveInWorldChanged;
            HandleActiveInWorldChanged(player.IsActiveInWorld);
        }

        private void Start()
        {
            CoreServices.WhenReady(BindFlow);
        }

        private void OnDisable()
        {
            if (player != null)
            {
                player.Warped -= HandleWarped;
                player.ActiveInWorldChanged -= HandleActiveInWorldChanged;
            }
        }

        private void OnDestroy()
        {
            if (_flow != null) _flow.ExplorationSceneActivated -= BindBounds;
        }

        private void BindFlow()
        {
            if (this == null || !CoreServices.TryGet(out _flow)) return;
            _flow.ExplorationSceneActivated += BindBounds;
        }

        private void HandleWarped(Vector3 delta)
        {
            if (virtualCamera == null || player == null) return;
            virtualCamera.OnTargetObjectWarped(player.transform, delta);
        }

        private void HandleActiveInWorldChanged(bool active)
        {
            if (outputCamera != null) outputCamera.gameObject.SetActive(active);
            if (virtualCamera != null) virtualCamera.enabled = active;
        }

        private void BindBounds(SceneInfo info)
        {
            if (confiner == null) return;
            Collider bounds = info != null ? info.CameraBounds : null;
            confiner.BoundingVolume = bounds;
            confiner.enabled = bounds != null;
        }
    }
}
