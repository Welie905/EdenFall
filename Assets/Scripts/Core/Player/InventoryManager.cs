using System;
using System.Collections.Generic;
using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>
    /// 可持有／消耗／交出的道具：補品、投擲物、關鍵道具。
    /// 開局與上限數值見 docs/02_COMBAT_AND_BALANCE.md §4.4。
    /// </summary>
    public sealed class InventoryManager : MonoBehaviour, IResettableSystem
    {
        [SerializeField, Tooltip("開局補品數。")]
        private int startingPotions = 2;

        [SerializeField, Tooltip("補品持有上限。")]
        private int maxPotions = 3;

        [SerializeField, Tooltip("開局投擲物數。")]
        private int startingThrowables = 0;

        [SerializeField, Tooltip("投擲物持有上限。")]
        private int maxThrowables = 3;

        [SerializeField, Tooltip("開局持有的關鍵道具 ID（見 KeyItemIds）。")]
        private List<string> startingKeyItems = new List<string> { KeyItemIds.VisaApplication };

        private int _potions;
        private int _throwables;
        private readonly List<string> _keyItems = new List<string>();

        /// <summary>任何道具數量或關鍵道具變化時觸發。</summary>
        public event Action Changed;

        /// <summary>補品數。</summary>
        public int Potions => _potions;
        /// <summary>補品上限。</summary>
        public int MaxPotions => maxPotions;
        /// <summary>投擲物數。</summary>
        public int Throwables => _throwables;
        /// <summary>投擲物上限。</summary>
        public int MaxThrowables => maxThrowables;
        /// <summary>目前持有的關鍵道具（唯讀）。</summary>
        public IReadOnlyList<string> KeyItems => _keyItems;

        private void Awake()
        {
            ApplyStartingValues();
            CoreServices.Register(this);
        }

        private void OnDestroy()
        {
            CoreServices.Unregister(this);
        }

        /// <summary>設定補品數（夾在 0～上限）。</summary>
        public void SetPotions(int value)
        {
            int clamped = Mathf.Clamp(value, 0, maxPotions);
            if (clamped == _potions) return;
#if UNITY_EDITOR || DEBUG
            Debug.Log($"[Economy] 補品 {_potions} → {clamped}（t={Time.time:F1}）");
#endif
            _potions = clamped;
            Changed?.Invoke();
        }

        /// <summary>增加補品；回傳實際增加數（超過上限的部分不發放）。</summary>
        public int AddPotions(int amount)
        {
            int before = _potions;
            SetPotions(_potions + Mathf.Max(0, amount));
            return _potions - before;
        }

        /// <summary>扣除 1 個補品；沒有時回傳 false。</summary>
        public bool TryConsumePotion()
        {
            if (_potions <= 0) return false;
            SetPotions(_potions - 1);
            return true;
        }

        /// <summary>設定投擲物數（夾在 0～上限）。</summary>
        public void SetThrowables(int value)
        {
            int clamped = Mathf.Clamp(value, 0, maxThrowables);
            if (clamped == _throwables) return;
            _throwables = clamped;
            Changed?.Invoke();
        }

        /// <summary>扣除 1 個投擲物；沒有時回傳 false。</summary>
        public bool TryConsumeThrowable()
        {
            if (_throwables <= 0) return false;
            SetThrowables(_throwables - 1);
            return true;
        }

        /// <summary>補滿投擲物（廢品堆、補給點用）。</summary>
        public void RefillThrowables()
        {
            SetThrowables(maxThrowables);
        }

        /// <summary>補滿補品（補給點用）。</summary>
        public void RefillPotions()
        {
            SetPotions(maxPotions);
        }

        /// <summary>是否持有關鍵道具。</summary>
        public bool HasKeyItem(string itemId)
        {
            return !string.IsNullOrEmpty(itemId) && _keyItems.Contains(itemId);
        }

        /// <summary>加入關鍵道具（不重複）。</summary>
        public void AddKeyItem(string itemId)
        {
            if (string.IsNullOrEmpty(itemId) || _keyItems.Contains(itemId)) return;
            _keyItems.Add(itemId);
            Changed?.Invoke();
        }

        /// <summary>移除關鍵道具；未持有時回傳 false。</summary>
        public bool RemoveKeyItem(string itemId)
        {
            if (!_keyItems.Remove(itemId)) return false;
            Changed?.Invoke();
            return true;
        }

        /// <inheritdoc />
        public void ResetSession()
        {
            ApplyStartingValues();
            Changed?.Invoke();
        }

        /// <inheritdoc />
        public void ApplySaveData(SaveData data)
        {
            _potions = Mathf.Clamp(data.potionCount, 0, maxPotions);
            _throwables = Mathf.Clamp(data.throwableCount, 0, maxThrowables);
            _keyItems.Clear();
            foreach (string item in data.keyItems)
            {
                if (!string.IsNullOrEmpty(item) && !_keyItems.Contains(item)) _keyItems.Add(item);
            }
            Changed?.Invoke();
        }

        /// <inheritdoc />
        public void CaptureSaveData(SaveData data)
        {
            data.potionCount = _potions;
            data.throwableCount = _throwables;
            data.keyItems = new List<string>(_keyItems);
        }

        private void ApplyStartingValues()
        {
            _potions = Mathf.Clamp(startingPotions, 0, maxPotions);
            _throwables = Mathf.Clamp(startingThrowables, 0, maxThrowables);
            _keyItems.Clear();
            foreach (string item in startingKeyItems)
            {
                if (!string.IsNullOrEmpty(item) && !_keyItems.Contains(item)) _keyItems.Add(item);
            }
        }
    }
}
