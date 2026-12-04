using System;
using System.Collections.Generic;
using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>
    /// 劇情旗標（只記不對應實體或道具的劇情事實，鍵見 <see cref="StoryFlagKeys"/>）。
    /// 場景物件只能在 Start() 之後查詢。
    /// </summary>
    public sealed class StoryFlags : MonoBehaviour, IResettableSystem
    {
        private readonly HashSet<string> _flags = new HashSet<string>();

        /// <summary>旗標變化時觸發（含重置與讀檔）。</summary>
        public event Action Changed;

        /// <summary>已成立的旗標數。</summary>
        public int Count => _flags.Count;

        private void Awake()
        {
            CoreServices.Register(this);
        }

        private void OnDestroy()
        {
            CoreServices.Unregister(this);
        }

        /// <summary>旗標是否成立。</summary>
        public bool IsSet(string key)
        {
            return !string.IsNullOrEmpty(key) && _flags.Contains(key);
        }

        /// <summary>設定旗標成立；已成立時不重複觸發事件。</summary>
        public void Set(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (_flags.Add(key)) Changed?.Invoke();
        }

        /// <inheritdoc />
        public void ResetSession()
        {
            _flags.Clear();
            Changed?.Invoke();
        }

        /// <inheritdoc />
        public void ApplySaveData(SaveData data)
        {
            _flags.Clear();
            foreach (string key in data.storyFlags)
            {
                if (!string.IsNullOrEmpty(key)) _flags.Add(key);
            }
            Changed?.Invoke();
        }

        /// <inheritdoc />
        public void CaptureSaveData(SaveData data)
        {
            data.storyFlags = new List<string>(_flags);
            data.storyFlags.Sort(StringComparer.Ordinal);
        }
    }
}
