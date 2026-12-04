using System;
using System.Collections.Generic;
using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>
    /// 場景實體的永久識別碼（GUID）。於 <c>Start()</c> 之後比對 <see cref="WorldStateRegistry"/>，
    /// 已登記（已擊敗／已拾取）的實體自我銷毀。Editor 內自動產生 GUID，並防止複製物件造成重複 ID。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PersistentId : MonoBehaviour
    {
        [SerializeField, Tooltip("永久識別碼（Editor 自動產生，請勿手動修改或複製）。")]
        private string id = string.Empty;

        [SerializeField, Tooltip("勾選時：若 WorldStateRegistry 已登記此 ID，於 Start() 後銷毀整個 GameObject。")]
        private bool destroyIfRegistered = true;

        /// <summary>永久識別碼。</summary>
        public string Id => id;

        private void Start()
        {
            CoreServices.WhenReady(ApplyWorldState);
        }

        private void ApplyWorldState()
        {
            if (this == null || !destroyIfRegistered) return;
            if (string.IsNullOrEmpty(id))
            {
                Debug.LogWarning($"[PersistentId] {name} 沒有 ID，無法比對 WorldStateRegistry。", this);
                return;
            }
            if (CoreServices.TryGet(out WorldStateRegistry registry) && registry.IsRegistered(id))
            {
                Destroy(gameObject);
            }
        }

        /// <summary>將此實體登記為已擊敗／已拾取（寫入 WorldStateRegistry）。</summary>
        public void MarkCleared()
        {
            if (CoreServices.TryGet(out WorldStateRegistry registry)) registry.Register(id);
        }

#if UNITY_EDITOR
        // Editor 用：ID → 第一個認領的元件。複製出來的新物件因 ID 已被認領而重新產生。
        private static readonly Dictionary<string, PersistentId> s_editorClaims = new Dictionary<string, PersistentId>();

        private void OnValidate()
        {
            if (Application.isPlaying) return;
            if (UnityEditor.PrefabUtility.IsPartOfPrefabAsset(this)) return;
            if (UnityEditor.SceneManagement.PrefabStageUtility.GetPrefabStage(gameObject) != null) return;

            if (string.IsNullOrEmpty(id) || IsClaimedByOther())
            {
                AssignNewId();
            }
            s_editorClaims[id] = this;
        }

        private bool IsClaimedByOther()
        {
            return s_editorClaims.TryGetValue(id, out PersistentId owner)
                && owner != null
                && owner != this
                && owner.id == id;
        }

        [ContextMenu("重新產生 ID")]
        private void AssignNewId()
        {
            id = Guid.NewGuid().ToString("N");
            UnityEditor.EditorUtility.SetDirty(this);
            if (UnityEditor.PrefabUtility.IsPartOfPrefabInstance(this))
            {
                UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(this);
            }
        }
#endif
    }
}
