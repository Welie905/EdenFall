using System;
using System.Collections.Generic;
using System.Text;
using EdenFall.Core;
using UnityEngine;

namespace EdenFall.UI
{
    /// <summary>HUD 上一個敵人欄位的顯示資料（純資料）。</summary>
    internal struct EnemyHudEntry
    {
        /// <summary>最後收到的狀態快照。</summary>
        public EnemyHudStatus Status;
        /// <summary>本地遞減中的淋濕剩餘秒數。</summary>
        public float WetRemaining;
        /// <summary>Boss 階段（非 Boss 為 None）。</summary>
        public BossHudPhase BossPhase;
    }

    /// <summary>
    /// 戰鬥 HUD 的敵人欄位分配（純 C#，供 EditMode 測試）：依 <see cref="EnemyHudStatus.EnemyId"/> 把敵人放進固定欄位，
    /// Boss 優先放專用欄位；死亡時釋放欄位；淋濕倒數以 <see cref="Tick"/> 本地遞減。
    /// </summary>
    internal sealed class EnemyHudRoster
    {
        /// <summary>沒有欄位可用或沒有變化。</summary>
        public const int NoSlot = -1;

        private readonly int _normalSlots;
        private readonly bool _hasBossSlot;
        private readonly int[] _slotIds;
        private readonly EnemyHudEntry[] _entries;
        private readonly Dictionary<int, BossHudPhase> _bossPhases = new Dictionary<int, BossHudPhase>();

        /// <summary>建立分配器：<paramref name="normalSlots"/> 個一般欄位，<paramref name="hasBossSlot"/> 時另加一個 Boss 專用欄位（索引排在最後）。</summary>
        public EnemyHudRoster(int normalSlots, bool hasBossSlot)
        {
            _normalSlots = Mathf.Max(0, normalSlots);
            _hasBossSlot = hasBossSlot;
            _slotIds = new int[SlotCount];
            _entries = new EnemyHudEntry[SlotCount];
            Clear();
        }

        /// <summary>欄位總數（含 Boss 專用欄位）。</summary>
        public int SlotCount => _normalSlots + (_hasBossSlot ? 1 : 0);

        /// <summary>Boss 專用欄位索引（沒有時為 <see cref="NoSlot"/>）。</summary>
        public int BossSlotIndex => _hasBossSlot ? _normalSlots : NoSlot;

        /// <summary>清空所有欄位（開戰、結算、中止時）。</summary>
        public void Clear()
        {
            for (int i = 0; i < _slotIds.Length; i++)
            {
                _slotIds[i] = 0;
                _entries[i] = default;
            }
            _bossPhases.Clear();
        }

        /// <summary>
        /// 套用一筆狀態快照，回傳受影響的欄位索引（沒有空位時為 <see cref="NoSlot"/>）。
        /// 死亡的敵人會釋放欄位（呼叫端把該欄位隱藏）。
        /// </summary>
        public int Apply(in EnemyHudStatus status)
        {
            int slot = FindSlot(status.EnemyId);
            if (!status.IsAlive)
            {
                if (slot == NoSlot) return NoSlot;
                _slotIds[slot] = 0;
                _entries[slot] = default;
                _bossPhases.Remove(status.EnemyId);
                return slot;
            }

            if (slot == NoSlot)
            {
                slot = AllocateSlot(status.IsBoss);
                if (slot == NoSlot) return NoSlot;
                _slotIds[slot] = status.EnemyId;
            }

            BossHudPhase phase = BossHudPhase.None;
            if (status.IsBoss) phase = _bossPhases.TryGetValue(status.EnemyId, out BossHudPhase known) ? known : BossHudPhase.One;
            _entries[slot] = new EnemyHudEntry
            {
                Status = status,
                WetRemaining = status.IsWet ? Mathf.Max(0f, status.WetRemaining) : 0f,
                BossPhase = phase,
            };
            return slot;
        }

        /// <summary>記錄 Boss 階段；回傳受影響的欄位索引（該 Boss 尚未有欄位時先記下，回傳 <see cref="NoSlot"/>）。</summary>
        public int SetBossPhase(int enemyId, BossHudPhase phase)
        {
            _bossPhases[enemyId] = phase;
            int slot = FindSlot(enemyId);
            if (slot == NoSlot) return NoSlot;
            _entries[slot].BossPhase = phase;
            return slot;
        }

        /// <summary>遞減所有欄位的淋濕倒數；回傳是否有任何欄位仍在倒數（呼叫端據此刷新文字）。</summary>
        public bool Tick(float deltaTime)
        {
            bool any = false;
            for (int i = 0; i < _entries.Length; i++)
            {
                if (_slotIds[i] == 0 || _entries[i].WetRemaining <= 0f) continue;
                _entries[i].WetRemaining = Mathf.Max(0f, _entries[i].WetRemaining - deltaTime);
                any = true;
            }
            return any;
        }

        /// <summary>取得欄位內容；空欄位回傳 false。</summary>
        public bool TryGetEntry(int slot, out EnemyHudEntry entry)
        {
            if (slot < 0 || slot >= _slotIds.Length || _slotIds[slot] == 0)
            {
                entry = default;
                return false;
            }
            entry = _entries[slot];
            return true;
        }

        private int FindSlot(int enemyId)
        {
            if (enemyId == 0) return NoSlot;
            for (int i = 0; i < _slotIds.Length; i++)
            {
                if (_slotIds[i] == enemyId) return i;
            }
            return NoSlot;
        }

        private int AllocateSlot(bool isBoss)
        {
            if (isBoss && _hasBossSlot && _slotIds[BossSlotIndex] == 0) return BossSlotIndex;
            for (int i = 0; i < _normalSlots; i++)
            {
                if (_slotIds[i] == 0) return i;
            }
            return NoSlot;
        }
    }

    /// <summary>敵人狀態列的文字標籤（可在 Inspector 調整，不寫死在邏輯）。</summary>
    [Serializable]
    internal sealed class EnemyHudLabels
    {
        [SerializeField, Tooltip("已破甲標籤。")]
        private string armorBroken = "破甲";

        [SerializeField, Tooltip("淋濕標籤格式（{0} = 剩餘秒數）。")]
        private string wetFormat = "淋濕 {0:0.0}s";

        [SerializeField, Tooltip("Boss 第一階段標籤。")]
        private string bossPhaseOne = "第一階段";

        [SerializeField, Tooltip("Boss 轉階段咆哮標籤。")]
        private string bossRoar = "咆哮！";

        [SerializeField, Tooltip("Boss 第二階段標籤。")]
        private string bossPhaseTwo = "第二階段";

        [SerializeField, Tooltip("多個標籤之間的分隔字串。")]
        private string separator = "｜";

        /// <summary>組合狀態列：Boss 階段、破甲、淋濕倒數（皆無時為空字串）。</summary>
        public string Compose(in EnemyHudEntry entry)
        {
            var sb = new StringBuilder();
            switch (entry.BossPhase)
            {
                case BossHudPhase.One: Append(sb, bossPhaseOne); break;
                case BossHudPhase.Roar: Append(sb, bossRoar); break;
                case BossHudPhase.Two: Append(sb, bossPhaseTwo); break;
            }
            if (entry.Status.ArmorBroken) Append(sb, armorBroken);
            if (entry.WetRemaining > 0f) Append(sb, string.Format(wetFormat, entry.WetRemaining));
            return sb.ToString();
        }

        private void Append(StringBuilder sb, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (sb.Length > 0) sb.Append(separator);
            sb.Append(text);
        }
    }
}
