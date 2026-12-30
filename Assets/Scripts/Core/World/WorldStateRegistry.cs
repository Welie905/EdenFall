using System;
using System.Collections.Generic;
using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>
    /// 場景實體存續登記（已擊敗的敵人編隊、已拾取的道具與裝備）。
    /// 是「實體是否還存在」的唯一資料來源；場景物件只能在 Start() 之後查詢。
    /// </summary>
    public sealed class WorldStateRegistry : MonoBehaviour, IResettableSystem
    {
        private readonly HashSet<string> _registered = new HashSet<string>();

        /// <summary>登記內容變化時觸發（含重置與讀檔）。</summary>
        public event Action Changed;

        /// <summary>已登記數量。</summary>
        public int Count => _registered.Count;

        private void Awake()
        {
            CoreServices.Register(this);
        }

        private void OnDestroy()
        {
            CoreServices.Unregister(this);
        }

        /// <summary>此 PersistentId 是否已登記（已擊敗／已拾取）。</summary>
        public bool IsRegistered(string persistentId)
        {
            return !string.IsNullOrEmpty(persistentId) && _registered.Contains(persistentId);
        }

        /// <summary>登記 PersistentId；已存在時不重複觸發事件。</summary>
        public void Register(string persistentId)
        {
            if (string.IsNullOrEmpty(persistentId)) return;
            if (_registered.Add(persistentId)) Changed?.Invoke();
        }

        /// <summary>移除已登記的 PersistentId（例：困難模式戰敗還原本次用過的補給點）；不存在時不觸發事件。</summary>
        public bool Unregister(string persistentId)
        {
            if (string.IsNullOrEmpty(persistentId)) return false;
            if (!_registered.Remove(persistentId)) return false;
            Changed?.Invoke();
            return true;
        }

        /// <inheritdoc />
        public void ResetSession()
        {
            _registered.Clear();
            Changed?.Invoke();
        }

        /// <inheritdoc />
        public void ApplySaveData(SaveData data)
        {
            _registered.Clear();
            foreach (string id in data.worldStateIds)
            {
                if (!string.IsNullOrEmpty(id)) _registered.Add(id);
            }
            Changed?.Invoke();
        }

        /// <inheritdoc />
        public void CaptureSaveData(SaveData data)
        {
            data.worldStateIds = new List<string>(_registered);
            data.worldStateIds.Sort(StringComparer.Ordinal);
        }
    }
}
