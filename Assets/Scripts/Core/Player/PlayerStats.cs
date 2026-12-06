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

        [SerializeField, Tooltip("補品回復量（探索與戰鬥共用）。")]
        private int potionHealAmount = 40;

        private int _hp;
        private int _equipAttack;
        private int _equipDefense;
        private WorldStateRegistry _registry;
        private bool _debugInvincible;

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

        /// <summary>Debug 無敵（Debug 面板切換）：開啟時 <see cref="TakeDamage"/> 不扣血。發行版恆為 false。</summary>
        public bool DebugInvincible
        {
            get => _debugInvincible;
#if UNITY_EDITOR || DEBUG
            set => _debugInvincible = value;
#else
            set { }
#endif
        }

        /// <summary>扣除 HP（<see cref="DebugInvincible"/> 開啟時忽略）。</summary>
        public void TakeDamage(int amount)
        {
            if (_debugInvincible) return;
            if (amount > 0) SetHp(_hp - amount);
        }

        /// <summary>回滿 HP（補給點用）。</summary>
        public void RestoreFull()
        {
            SetHp(maxHp);
        }

        /// <summary>
        /// 可否飲用補品（探索 Q 與戰鬥 Q 共用）：HP 已滿或補品為 0 時不可。
        /// </summary>
        public PotionUseResult CheckPotion()
        {
            if (!CoreServices.TryGet(out InventoryManager inventory)) return PotionUseResult.Unavailable;
            return PotionRules.Check(_hp, maxHp, inventory.Potions);
        }

        /// <summary>
        /// 飲用補品：扣 1 個並回復 <see cref="PotionHealAmount"/>（探索中立即呼叫；戰鬥中於 HealDuration 結束時呼叫）。
        /// </summary>
        public PotionUseResult TryDrinkPotion()
        {
            PotionUseResult check = CheckPotion();
            if (check != PotionUseResult.Ok) return check;
            if (!CoreServices.Get<InventoryManager>().TryConsumePotion()) return PotionUseResult.NoPotion;
            Heal(potionHealAmount);
            return PotionUseResult.Ok;
        }

        /// <summary>補品回復量。</summary>
        public int PotionHealAmount => potionHealAmount;

        /// <summary>依 WorldStateRegistry 重新計算裝備加成。</summary>
        public void RecalculateEquipment()
        {
            Func<string, bool> isCollected = _registry != null ? (Func<string, bool>)_registry.IsRegistered : _ => false;
            EquipmentBonusCalculator.Sum(equipmentBonuses, isCollected, out int attack, out int defense);
            if (attack == _equipAttack && defense == _equipDefense) return;
            _equipAttack = attack;
            _equipDefense = defense;
#if UNITY_EDITOR || DEBUG
            Debug.Log($"[Economy] 裝備加成變更 → Atk {Attack} / Def {Defense}（裝備 +{attack}/+{defense}）");
#endif
            StatsChanged?.Invoke();
        }

#if UNITY_EDITOR || DEBUG
        /// <summary>
        /// Debug：把所有裝備標記為已取得（寫入 WorldStateRegistry，與實際拾取相同；只能加不能取消，開新局或讀檔即還原）。
        /// 供 Boss 平衡驗證「滿裝 +3/+3」使用。
        /// </summary>
        public void DebugCollectAllEquipment()
        {
            if (_registry == null)
            {
                Debug.LogWarning("[PlayerStats] 找不到 WorldStateRegistry，無法套用 Debug 裝備。");
                return;
            }
            foreach (EquipmentBonus bonus in equipmentBonuses)
            {
                if (bonus != null && !string.IsNullOrEmpty(bonus.persistentId)) _registry.Register(bonus.persistentId);
            }
            RecalculateEquipment();
            Debug.Log($"[PlayerStats] Debug 取得全部裝備：Atk {Attack} / Def {Defense}");
        }
#endif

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
