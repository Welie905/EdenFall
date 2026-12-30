using System;

namespace EdenFall.Combat
{
    /// <summary>
    /// 困難模式精英怪／反叛幫組長純邏輯（不使用亂數，供 EditMode 測試）：
    /// 1) 舉盾反制（ShieldBashCounter）：正面擋下蓄力或連扛 3 刀即反打快盾擊；被玩家完美彈反則震開 0.8s 正面破甲窗口。
    /// 2) 受壓回馬槍（QuickTurnBackhand）：轉身延遲縮為 0.65 倍，每第 2 次繞背轉身帶橫掃反擊。
    /// 3) 半血二段折返紅光衝刺（DoubleRedDash）：HP ≤ 50% 解鎖折返二段衝刺，結尾保留大破綻。
    /// 4) 破甲狂暴（ArmorBrokenFrenzy）：破甲後改為二連斬且攻擊間隔縮短 25%。
    /// </summary>
    public sealed class HardEliteCounterTracker
    {
        /// <summary>正面舉盾連續硬扛幾下普攻就會觸發盾擊反擊。</summary>
        public const int NormalFrontHitsToCounter = 3;

        /// <summary>每幾次繞背轉身會觸發一次回馬槍橫掃。</summary>
        public const int FlankTurnsPerBackhand = 2;

        private int _frontShieldHits;
        private int _flankTurnCount;
        private bool _shieldBashQueued;

        /// <summary>目前累積的正面扛刀次數。</summary>
        public int FrontShieldHits => _frontShieldHits;

        /// <summary>是否已排入盾擊反擊。</summary>
        public bool IsShieldBashQueued => _shieldBashQueued;

        /// <summary>記錄一次命中：若正面且舉盾中，蓄力被擋立刻排入盾擊，或普攻滿 3 下排入盾擊。</summary>
        public bool RecordHit(bool isHard, bool fromBehind, bool shieldRaised, bool blockedHeavyByShield)
        {
            if (!isHard || fromBehind || !shieldRaised)
            {
                if (fromBehind) _frontShieldHits = 0;
                return false;
            }

            if (blockedHeavyByShield)
            {
                _frontShieldHits = 0;
                _shieldBashQueued = true;
                return true;
            }

            _frontShieldHits++;
            if (_frontShieldHits >= NormalFrontHitsToCounter)
            {
                _frontShieldHits = 0;
                _shieldBashQueued = true;
                return true;
            }
            return false;
        }

        /// <summary>嘗試消耗已排入的盾擊反擊；成功回傳 true。</summary>
        public bool TryConsumeShieldBash(bool isHard, bool shieldRaised, bool cooldownReady)
        {
            if (!isHard || !shieldRaised || !cooldownReady || !_shieldBashQueued) return false;
            _shieldBashQueued = false;
            return true;
        }

        /// <summary>記錄一次繞背完成轉身；回傳這次轉身是否應帶出「回馬槍橫掃」。</summary>
        public bool RecordFlankTurnAndShouldBackhand(bool isHard, bool armorBroken)
        {
            if (!isHard || armorBroken) return false;
            _flankTurnCount++;
            return _flankTurnCount % FlankTurnsPerBackhand == 0;
        }

        /// <summary>重置計數（例如破甲或重置狀態）。</summary>
        public void Reset()
        {
            _frontShieldHits = 0;
            _flankTurnCount = 0;
            _shieldBashQueued = false;
        }
    }

    /// <summary>困難模式精英怪參數與判定規則（純 C#）。</summary>
    public static class HardEliteRules
    {
        /// <summary>困難模式轉身延遲倍率（1.0s → 0.65s）。</summary>
        public const float TurnDelayScale = 0.65f;

        /// <summary>困難模式紅光衝刺招式倍率（對應平衡表：組長 20/17、精英 26/23）。</summary>
        public const float HardDashDamageMultiplier = 1.25f;

        /// <summary>困難模式紅光衝刺預警倍率（0.80s → 0.65s）。</summary>
        public const float DashTelegraphScale = 0.8125f;

        /// <summary>玩家完美格擋盾擊反擊後，精英強制收盾的正面破甲窗口秒數。</summary>
        public const float ParriedShieldBashOpenSeconds = 0.8f;

        /// <summary>破甲狂暴時的攻擊間隔倍率（縮短 25%）。</summary>
        public const float BrokenFrenzyCooldownScale = 0.75f;

        /// <summary>是否已達半血（≤ 50% HP）解鎖二段折返紅光衝刺。</summary>
        public static bool ShouldDoubleDash(bool isHard, int hp, int maxHp)
        {
            return isHard && hp > 0 && maxHp > 0 && hp * 2 <= maxHp;
        }

        /// <summary>破甲狂暴時，第一刀斬擊後是否接第二段快速狂暴斬。</summary>
        public static bool ShouldChainFrenzySlash(bool isHard, bool armorBroken, bool alreadyChained, float distance, float slashRange)
        {
            return isHard && armorBroken && !alreadyChained && distance <= slashRange * 1.25f;
        }
    }
}
