using System;
using System.Collections.Generic;
using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>
    /// 一件裝備的加成設定：以拾取物的 PersistentId 判斷是否已取得（狀態歸屬 WorldStateRegistry）。
    /// </summary>
    [Serializable]
    public class EquipmentBonus
    {
        [Tooltip("裝備拾取物的 PersistentId（從場景物件複製）。")]
        public string persistentId = string.Empty;

        [Tooltip("取得後增加的攻擊力。")]
        public int attackBonus;

        [Tooltip("取得後增加的防禦力。")]
        public int defenseBonus;
    }

    /// <summary>
    /// 裝備加成重算（純函式）：依「是否已拾取」加總，不另存疊加後數值。
    /// </summary>
    public static class EquipmentBonusCalculator
    {
        /// <summary>加總已取得裝備的攻擊與防禦加成。</summary>
        public static void Sum(IEnumerable<EquipmentBonus> bonuses, Func<string, bool> isCollected, out int attack, out int defense)
        {
            attack = 0;
            defense = 0;
            if (bonuses == null || isCollected == null) return;
            foreach (EquipmentBonus bonus in bonuses)
            {
                if (bonus == null || string.IsNullOrEmpty(bonus.persistentId)) continue;
                if (!isCollected(bonus.persistentId)) continue;
                attack += bonus.attackBonus;
                defense += bonus.defenseBonus;
            }
        }
    }
}
