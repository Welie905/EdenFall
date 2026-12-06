using System;
using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>各種打擊情況的頓幀時長（真實秒數，Inspector 可調；0 = 不頓幀）。</summary>
    [Serializable]
    public struct HitStopDurations
    {
        [Tooltip("玩家打中敵人、敵人受傷（仍存活）。")]
        public float enemyHurt;
        [Tooltip("敵人被破甲。")]
        public float enemyArmorBreak;
        [Tooltip("一般／精英敵人死亡。")]
        public float enemyDeath;
        [Tooltip("Boss 死亡。")]
        public float bossDeath;
        [Tooltip("玩家完美格擋（彈反）成功。")]
        public float parry;
        [Tooltip("玩家受擊。")]
        public float playerHurt;
        [Tooltip("玩家普通格擋擋下攻擊。")]
        public float block;

        /// <summary>預設值（2026-12-06 負責人選定的起始手感，待實機微調）。</summary>
        public static HitStopDurations Default => new HitStopDurations
        {
            enemyHurt = 0.05f,
            enemyArmorBreak = 0.10f,
            enemyDeath = 0.12f,
            bossDeath = 0.25f,
            parry = 0.12f,
            playerHurt = 0.08f,
            block = 0.04f,
        };
    }

    /// <summary>
    /// 依打擊情況挑選頓幀時長（純函式，供 EditMode 測試）。同時發生多種情況時取最長者。
    /// </summary>
    internal static class HitStopSelection
    {
        /// <summary>玩家側受擊結果對應的頓幀時長；<see cref="HitOutcome.Ignored"/> 等其他結果為 0。</summary>
        public static float ForPlayerOutcome(HitOutcome outcome, in HitStopDurations durations)
        {
            switch (outcome)
            {
                case HitOutcome.Parried: return Positive(durations.parry);
                case HitOutcome.Blocked: return Positive(durations.block);
                case HitOutcome.Hit: return Positive(durations.playerHurt);
                default: return 0f;
            }
        }

        /// <summary>敵人狀態變化對應的頓幀時長；死亡優先，否則取受傷與破甲中較長者。淋濕不頓幀。</summary>
        public static float ForEnemyEvents(EnemySoundEvent events, bool isBoss, in HitStopDurations durations)
        {
            if ((events & EnemySoundEvent.Died) != 0)
            {
                return Positive(isBoss ? durations.bossDeath : durations.enemyDeath);
            }
            float result = 0f;
            if ((events & EnemySoundEvent.Hurt) != 0) result = Max(result, Positive(durations.enemyHurt));
            if ((events & EnemySoundEvent.ArmorBroken) != 0) result = Max(result, Positive(durations.enemyArmorBreak));
            return result;
        }

        private static float Positive(float value) => value > 0f ? value : 0f;

        private static float Max(float a, float b) => a > b ? a : b;
    }
}
