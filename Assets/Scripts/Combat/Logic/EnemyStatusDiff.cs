using System;
using EdenFall.Core;

namespace EdenFall.Combat
{
    /// <summary>敵人狀態變化對應的音效事件（可組合）。</summary>
    [Flags]
    internal enum EnemySoundEvent
    {
        /// <summary>沒有需要出聲的變化。</summary>
        None = 0,
        /// <summary>受傷（仍存活）。</summary>
        Hurt = 1,
        /// <summary>剛被破甲。</summary>
        ArmorBroken = 2,
        /// <summary>剛開始淋濕（淋濕中重置倒數不算）。</summary>
        WetStarted = 4,
        /// <summary>死亡（不同時算受傷）。</summary>
        Died = 8,
    }

    /// <summary>
    /// 比對同一隻敵人前後兩次 <see cref="EnemyHudStatus"/> 快照，判斷該播哪些音效（純邏輯，供 EditMode 測試）。
    /// </summary>
    internal static class EnemyStatusDiff
    {
        /// <summary>
        /// 比對快照。沒有前次（剛生成）時不出聲；由活轉死只回報 <see cref="EnemySoundEvent.Died"/>。
        /// </summary>
        public static EnemySoundEvent Compare(bool hasPrevious, in EnemyHudStatus previous, in EnemyHudStatus current)
        {
            if (!hasPrevious) return EnemySoundEvent.None;
            if (previous.IsAlive && !current.IsAlive) return EnemySoundEvent.Died;
            if (!current.IsAlive) return EnemySoundEvent.None;

            EnemySoundEvent result = EnemySoundEvent.None;
            if (current.Hp < previous.Hp) result |= EnemySoundEvent.Hurt;
            if (!previous.ArmorBroken && current.ArmorBroken) result |= EnemySoundEvent.ArmorBroken;
            if (!previous.IsWet && current.IsWet) result |= EnemySoundEvent.WetStarted;
            return result;
        }
    }
}
