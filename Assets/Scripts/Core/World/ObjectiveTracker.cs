using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EdenFall.Core
{
    /// <summary>
    /// 目前任務目標（Bootstrap 常駐）：道具、旗標或探索場景變化時重新推導並通知 UI（任務清單、小地圖）。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ObjectiveTracker : MonoBehaviour
    {
        [SerializeField, Tooltip("主線任務資料。")]
        private ObjectiveData data;

        private InventoryManager _inventory;
        private StoryFlags _flags;
        private SceneFlowController _flow;

        /// <summary>目前步驟；沒有未完成的步驟時為 null。</summary>
        public ObjectiveStep Current { get; private set; }

        /// <summary>目前探索場景名。</summary>
        public string SceneName { get; private set; } = string.Empty;

        /// <summary>道具、旗標或探索場景變化並重新推導後觸發（目標不一定有變）。</summary>
        public event Action Changed;

        private void Awake()
        {
            CoreServices.Register(this);
        }

        private void Start()
        {
            CoreServices.WhenReady(Bind);
        }

        private void OnDestroy()
        {
            CoreServices.Unregister(this);
            if (_inventory != null) _inventory.Changed -= Refresh;
            if (_flags != null) _flags.Changed -= Refresh;
            if (_flow != null) _flow.ExplorationSceneActivated -= HandleSceneActivated;
        }

        private void Bind()
        {
            if (this == null) return;
            if (CoreServices.TryGet(out _inventory)) _inventory.Changed += Refresh;
            if (CoreServices.TryGet(out _flags)) _flags.Changed += Refresh;
            if (CoreServices.TryGet(out _flow)) _flow.ExplorationSceneActivated += HandleSceneActivated;
            SceneName = SceneManager.GetActiveScene().name;
            Refresh();
        }

        private void HandleSceneActivated(SceneInfo info)
        {
            SceneName = info != null ? info.gameObject.scene.name : string.Empty;
            Refresh();
        }

        private void Refresh()
        {
            Current = data != null && _inventory != null && _flags != null
                ? ObjectiveRules.Current(data.Steps, _inventory.HasKeyItem, _flags.IsSet, SceneName)
                : null;
            Changed?.Invoke();
        }
    }
}