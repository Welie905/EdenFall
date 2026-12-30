using System;

namespace EdenFall.Combat
{
    /// <summary>
    /// 困難模式近戰小怪純邏輯（不使用亂數，供 EditMode 測試）：
    /// 二段變招連擊、偵測玩家蓄力時的墊步反制、以及沒輪到攻擊權時的主動包夾走位。
    /// </summary>
    public static class HardMeleeRules
    {
        /// <summary>每幾次普攻觸發一次二段變招（2 = 第 2、4、6... 刀接二段快斬）。</summary>
        public const int AttacksPerCombo = 2;

        /// <summary>是否應在第一段普攻結束後直接銜接二段變招連擊。</summary>
        public static bool ShouldChainCombo(bool isHard, int attackIndexZeroBased, float distanceToTarget, float comboTriggerRange)
        {
            if (!isHard || attackIndexZeroBased < 0) return false;
            bool onComboBeat = (attackIndexZeroBased + 1) % AttacksPerCombo == 0;
            return onComboBeat && distanceToTarget <= comboTriggerRange;
        }

        /// <summary>玩家正在近距原地蓄力時，是否觸發墊步反制（打斷無腦見面蓄力破甲）。</summary>
        public static bool ShouldFeintStep(bool isHard, bool playerCharging, float distanceToTarget, float detectRange, bool cooldownReady)
        {
            return isHard && playerCharging && cooldownReady && distanceToTarget <= detectRange;
        }

        /// <summary>
        /// 計算未持攻擊權時的水平目標位置：
        /// 一般模式維持在原側 <paramref name="waitRange"/>；困難模式若有隊友在同一側，主動繞往玩家另一側形成包夾。
        /// </summary>
        public static float ComputeDesiredWaitSide(bool isHard, float selfOffsetFromPlayer, bool hasAllyOnSameSide)
        {
            float currentSide = selfOffsetFromPlayer >= 0f ? 1f : -1f;
            if (!isHard || !hasAllyOnSameSide) return currentSide;
            return -currentSide;
        }
    }

    /// <summary>
    /// 困難模式遠程小怪純邏輯（不使用亂數，供 EditMode 測試）：
    /// 兩連發節奏彈（間隔 0.28s > 0.20s 完美格擋窗，支援連續雙彈反）、近身緊急後跳、防空微仰角彈道。
    /// </summary>
    public static class HardRangedRules
    {
        /// <summary>兩連發之間的間隔秒數（刻意大於 0.20s 完美格擋窗，讓高手可以連續兩下彈反）。</summary>
        public const float BurstGapSeconds = 0.28f;

        /// <summary>本次主攻擊權要發射幾發投射物（一般固定 1；困難每第 2 輪發 2 發）。</summary>
        public static int ShotCountForTurn(bool isHard, int shotTurnIndexZeroBased)
        {
            if (!isHard || shotTurnIndexZeroBased < 0) return 1;
            return (shotTurnIndexZeroBased + 1) % 2 == 0 ? 2 : 1;
        }

        /// <summary>玩家貼身逼近時，是否觸發緊急後跳拉距。</summary>
        public static bool ShouldBackstepHop(bool isHard, float distanceToTarget, float triggerRange, bool cooldownReady)
        {
            return isHard && cooldownReady && distanceToTarget <= triggerRange;
        }

        /// <summary>
        /// 計算射擊俯仰角（度，0 = 水平，正值往上）：
        /// 困難模式下若玩家跳起（高於敵人超過門檻）或每第 3 發，改射微仰角防空彈道。
        /// </summary>
        public static float ComputeShotAngleDeg(bool isHard, float targetDeltaY, int totalShotsFired, float antiAirThresholdY, float antiAirAngleDeg)
        {
            if (!isHard) return 0f;
            if (targetDeltaY >= antiAirThresholdY) return Math.Max(0f, antiAirAngleDeg);
            if (totalShotsFired > 0 && totalShotsFired % 3 == 2) return Math.Max(0f, antiAirAngleDeg * 0.65f);
            return 0f;
        }
    }
}
