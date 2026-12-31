using System;

namespace EdenFall.Combat
{
    /// <summary>困難模式汽水怪 Boss 的水與過壓規則（純 C#）；招式與選招見 <see cref="BossDuelRules"/>。</summary>
    public static class HardBossRules
    {
        /// <summary>困難模式水閥門賦予的淋濕秒數（一般 8.0s → 困難 7.0s，閥門冷卻維持 20.0s）。</summary>
        public const float HardWetDurationSeconds = 7.0f;

        /// <summary>困難模式完美格擋拍擊或反彈噴吐命中 Boss 時，延長的淋濕秒數。</summary>
        public const float ParryOrReflectWetBonusSeconds = 1.5f;

        /// <summary>困難模式過壓階段血量門檻比例（25% → 300 HP 的 75）。</summary>
        public const float OverpressureHpFraction = 0.25f;

        /// <summary>過壓階段前搖時間倍率（縮短 10%）。</summary>
        public const float OverpressureStartupScale = 0.90f;

        /// <summary>是否已達殘血過壓階段（HP ≤ 25% MaxHP）。</summary>
        public static bool IsOverpressureHp(bool isHard, int hp, int maxHp)
        {
            if (!isHard || hp <= 0 || maxHp <= 0) return false;
            return hp <= Math.Ceiling(maxHp * OverpressureHpFraction);
        }
    }
}
