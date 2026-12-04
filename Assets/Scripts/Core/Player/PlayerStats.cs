using System;
using System.Collections.Generic;
using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>
    /// 玩家數值：HP 與攻防。裝備加成依 <see cref="WorldStateRegistry"/> 即時重算，不寫入存檔。
    /// 數值起始值見 docs/02_COMBAT_AND_BALANCE.md §4.3。
    /// </summary>
    public sealed class PlayerStats : MonoBehaviour, IResettableSystem
    {
        [SerializeField, Tooltip("最大 HP。")]
        private int maxHp = 100;

        [SerializeField, Tooltip("基礎攻擊力（不含裝備）。")]
        private int baseAttack = 15;

        [SerializeField, Tooltip("基礎防禦力（不含裝備）。")]
        private int baseDefense = 3;

        [SerializeField, Tooltip("隱藏房裝備清單；以拾取物 PersistentId 判斷是否已取得。")]
        private List<EquipmentBonus> equipmentBonuses = new List<EquipmentBonus>();

        private int _hp;
        private int _equipAttack;
        private int _equipDefense;
        private WorldStateRegistry _registry;

        /// <summary>HP 變化時觸發（目前 HP, 最大 HP）。</summary>
        public event Action<int, int> HpChanged;

        /// <summary>攻防因裝備改變時觸發。</summary>
        public event Action StatsChanged;

        /// <summary>目前 HP。</summary>
        public int Hp => _hp;
        /// <summary>最大 HP。</summary>
        public int MaxHp => maxHp;
        /// <summary>HP 是否已滿。</summary>
        public bool IsFullHp => _hp >= maxHp;
        /// <summary>含裝備加成的攻擊力。</summary>
        public int Attack => baseAttack + _equipAttack;
        /// <summary>含裝備加成的防禦力。</summary>
        public int Defense => baseDefense + _equipDefense;

        private void Awake()
        {
            _hp = maxHp;
            CoreServices.Register(this);
        }

        private void Start()
        {
            if (CoreServices.TryGet(out _registry))
            {
                _registry.Changed += RecalculateEquipment;
            }
            RecalculateEquipment();
        }

        private void OnDestroy()
        {
            if (_registry != null) _registry.Changed -= RecalculateEquipment;
            CoreServices.Unregister(this);
        }

        /// <summary>設定 HP（自動夾在 0～最大值）。</summary>
        public void SetHp(int value)
        {
            int clamped = Mathf.Clamp(value, 0, maxHp);
            if (clamped == _hp) return;
            _hp = clamped;
            HpChanged?.Invoke(_hp, maxHp);
        }

        /// <summary>回復 HP。</summary>
        public void Heal(int amount)
        {
            if (amount > 0) SetHp(_hp + amount);
        }

        /// <summary>扣除 HP。</summary>
        public void TakeDamage(int amount)
        {
            if (amount > 0) SetHp(_hp - amount);
        }

        /// <summary>回滿 HP（補給點用）。</summary>
        public void RestoreFull()
        {
            SetHp(maxHp);
        }

        /// <summary>依 WorldStateRegistry 重新計算裝備加成。</summary>
        public void RecalculateEquipment()
        {
            Func<string, bool> isCollected = _registry != null ? (Func<string, bool>)_registry.IsRegistered : _ => false;
            EquipmentBonusCalculator.Sum(equipmentBonuses, isCollected, out int attack, out int defense);
            if (attack == _equipAttack && defense == _equipDefense) return;
            _equipAttack = attack;
            _equipDefense = defense;
            StatsChanged?.Invoke();
        }

        /// <inheritdoc />
        public void ResetSession()
        {
            _hp = maxHp;
            HpChanged?.Invoke(_hp, maxHp);
            RecalculateEquipment();
        }

        /// <inheritdoc />
        public void ApplySaveData(SaveData data)
        {
            // 存檔只可能在探索中寫入，HP 必定 > 0；仍夾一次防止壞資料。
            _hp = Mathf.Clamp(data.playerHp, 1, maxHp);
            HpChanged?.Invoke(_hp, maxHp);
            RecalculateEquipment();
        }

        /// <inheritdoc />
        public void CaptureSaveData(SaveData data)
        {
            data.playerHp = _hp;
        }
    }
}
