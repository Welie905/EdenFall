using System;

namespace EdenFall.Combat
{
    /// <summary>
    /// 困難模式汽水怪 Boss 純邏輯（不使用亂數，供 EditMode 測試）：
    /// 1) 快慢變奏二連拍（SlamCombo）：每第 2 次拍擊接延遲二拍，完美格擋任一拍皆可打斷霸體。
    /// 2) 升級噴吐彈幕（SpitBarrage）：一階段 2 發交錯；二階段 3+2 兩波扇形。
    /// 3) 二階段紅光連攜（ChargeToBubble）：衝撞後接縮短前搖的氣泡爆裂（先閃後跳），結尾送 1.6s 大破綻。
    /// 4) 水閥門意識（ValveAvoidance）：乾燥且站進就緒閥門區時，主動衝撞或噴吐脫離。
    /// 5) 殘血過壓（Overpressure）：HP ≤ 25%（75/300）短咆哮，前搖再快 10%、每 2 招必出紅光。
    /// 6) 技巧正向獎賞：完美彈反拍擊或反彈噴吐命中，延長 Boss 當前淋濕 +1.5s。
    /// </summary>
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

        /// <summary>過壓階段一般招出滿幾次就強制紅光（一般 3 → 過壓 2）。</summary>
        public const int OverpressureNormalMovesBeforeRed = 2;

        /// <summary>困難模式衝撞接氣泡爆裂連攜完畢後的喘息大破綻秒數。</summary>
        public const float ComboBubbleRecoverySeconds = 1.6f;

        /// <summary>困難模式二階段兩波扇形噴吐的波間間隔秒數。</summary>
        public const float SpitWaveGapSeconds = 0.38f;

        /// <summary>困難模式一階段 2 發交錯噴吐角度。</summary>
        public static readonly float[] PhaseOneHardAngles = { 6f, -6f };

        /// <summary>困難模式二階段第 1 波 3 發扇形角度。</summary>
        public static readonly float[] PhaseTwoHardWaveOneAngles = { 14f, 0f, -14f };

        /// <summary>困難模式二階段第 2 波 2 發補位角度。</summary>
        public static readonly float[] PhaseTwoHardWaveTwoAngles = { 7f, -7f };

        /// <summary>拍擊後是否應銜接延遲二連拍（每第 2 次拍擊且玩家仍在近距）。</summary>
        public static bool ShouldChainSlamCombo(bool isHard, int slamCountZeroBased, float distance, float slamRange)
        {
            if (!isHard || slamCountZeroBased < 0) return false;
            return (slamCountZeroBased + 1) % 2 == 0 && distance <= slamRange * 1.35f;
        }

        /// <summary>二階段噴吐是否發動第二波（3+2 兩波扇形）。</summary>
        public static bool ShouldFireSpitWaveTwo(bool isHard, bool phaseTwo)
        {
            return isHard && phaseTwo;
        }

        /// <summary>二階段衝撞結束後，是否銜接紅光氣泡爆裂連攜（每第 2 次衝撞且氣泡冷卻就緒或允許）。</summary>
        public static bool ShouldChainChargeToBubble(bool isHard, bool phaseTwo, int chargeCountZeroBased)
        {
            if (!isHard || !phaseTwo || chargeCountZeroBased < 0) return false;
            return (chargeCountZeroBased + 1) % 2 == 0;
        }

        /// <summary>是否已達殘血過壓階段（HP ≤ 25% MaxHP）。</summary>
        public static bool IsOverpressureHp(bool isHard, int hp, int maxHp)
        {
            if (!isHard || hp <= 0 || maxHp <= 0) return false;
            return hp <= Math.Ceiling(maxHp * OverpressureHpFraction);
        }

        /// <summary>
        /// 水閥門博弈：困難模式下 Boss 處於乾燥且站進就緒閥門潑水區時，
        /// 優先選擇衝撞脫離，其次噴吐逼退玩家；不強制覆寫時回傳 <see cref="BossMove.None"/>。
        /// </summary>
        public static BossMove ChooseValveEscapeMove(bool isHard, bool isWet, bool inReadyValveZone, bool chargeReady, bool spitReady)
        {
            if (!isHard || isWet || !inReadyValveZone) return BossMove.None;
            if (chargeReady) return BossMove.Charge;
            if (spitReady) return BossMove.Spit;
            return BossMove.None;
        }
    }
}
