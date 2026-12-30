using System;

namespace EdenFall.Combat
{
    /// <summary>
    /// 【淋濕】狀態計時（純 C#，docs/02 §5.1）：重觸發時重置倒數、不疊加；
    /// 淋濕中移速 ×<see cref="MoveSpeedMultiplier"/>、攻擊前搖動畫速率 ×0.75（前搖時間 ÷0.75，出招變慢）。
    /// 護甲減半由 <see cref="CombatDamageCalculator.EffectiveDefense"/> 的 wet 參數處理。
    /// </summary>
    public sealed class WetStatus
    {
        private readonly float _wetMoveSpeedMultiplier;
        private readonly float _wetStartupRate;

        /// <summary>建立計時器；倍率由呼叫端（SerializeField）傳入，不寫死。</summary>
        /// <param name="wetMoveSpeedMultiplier">淋濕時的移速倍率（docs：0.75 = 降低 25%）。</param>
        /// <param name="wetStartupRate">淋濕時的前搖動畫速率（docs：0.75）；前搖時間 = 原時間 ÷ 速率。</param>
        public WetStatus(float wetMoveSpeedMultiplier, float wetStartupRate)
        {
            _wetMoveSpeedMultiplier = Math.Max(0f, wetMoveSpeedMultiplier);
            _wetStartupRate = Math.Max(0.01f, wetStartupRate);
        }

        /// <summary>剩餘淋濕秒數（0 代表乾燥）。</summary>
        public float Remaining { get; private set; }

        /// <summary>是否淋濕中。</summary>
        public bool IsWet => Remaining > 0f;

        /// <summary>目前的移速倍率（乾燥為 1）。</summary>
        public float MoveSpeedMultiplier => IsWet ? _wetMoveSpeedMultiplier : 1f;

        /// <summary>目前的前搖時間倍率（乾燥為 1；淋濕為 1 ÷ 前搖速率）。</summary>
        public float StartupTimeScale => IsWet ? 1f / _wetStartupRate : 1f;

        /// <summary>施加淋濕：重置倒數為 <paramref name="duration"/>（不疊加）；回傳施加前是否乾燥。</summary>
        public bool Apply(float duration)
        {
            bool wasDry = !IsWet;
            if (duration > 0f) Remaining = duration;
            return wasDry && IsWet;
        }

        /// <summary>延長目前淋濕秒數（困難模式彈反／反彈命中 Boss 的正向獎賞）；若當前乾燥不延長。</summary>
        public bool Extend(float extraSeconds, float maxRemaining)
        {
            if (!IsWet || extraSeconds <= 0f) return false;
            float cap = Math.Max(Remaining, maxRemaining);
            Remaining = Math.Min(cap, Remaining + extraSeconds);
            return true;
        }

        /// <summary>經過 <paramref name="deltaTime"/> 秒；回傳是否在這次 Tick 剛好變乾。</summary>
        public bool Tick(float deltaTime)
        {
            if (!IsWet || deltaTime <= 0f) return false;
            Remaining = Math.Max(0f, Remaining - deltaTime);
            return !IsWet;
        }

        /// <summary>立即清除（死亡、戰後）；回傳清除前是否淋濕。</summary>
        public bool Clear()
        {
            bool wasWet = IsWet;
            Remaining = 0f;
            return wasWet;
        }
    }

    /// <summary>
    /// 單一水閥門的冷卻（純 C#，docs/02 §5.1）：擊破潑水後進入冷卻，冷卻中再打無效。
    /// </summary>
    public sealed class ValveCooldown
    {
        private readonly float _cooldown;

        /// <summary>建立冷卻計時器（<paramref name="cooldown"/> 秒）。</summary>
        public ValveCooldown(float cooldown)
        {
            _cooldown = Math.Max(0f, cooldown);
        }

        /// <summary>剩餘冷卻秒數。</summary>
        public float Remaining { get; private set; }

        /// <summary>是否可再次潑水。</summary>
        public bool IsReady => Remaining <= 0f;

        /// <summary>嘗試潑水：可用時進入冷卻並回傳 true；冷卻中回傳 false。</summary>
        public bool TryTrigger()
        {
            if (!IsReady) return false;
            Remaining = _cooldown;
            return true;
        }

        /// <summary>經過 <paramref name="deltaTime"/> 秒；回傳是否在這次 Tick 剛好冷卻完畢。</summary>
        public bool Tick(float deltaTime)
        {
            if (IsReady || deltaTime <= 0f) return false;
            Remaining = Math.Max(0f, Remaining - deltaTime);
            return IsReady;
        }
    }

    /// <summary>
    /// 閥門配置的永控檢查（純 C#）：N 個閥門完美輪流時，每個冷卻週期最多能製造 N × 淋濕秒數的淋濕時間；
    /// 若不少於冷卻秒數就可以 100% 永控（docs/02 §5.1 要求必須存在乾燥窗口）。
    /// </summary>
    public static class ValveCoverage
    {
        /// <summary>完美輪流下的最高淋濕比例（0～1）。</summary>
        public static float MaxWetFraction(int valveCount, float cooldown, float wetDuration)
        {
            if (valveCount <= 0 || wetDuration <= 0f) return 0f;
            if (cooldown <= 0f) return 1f;
            return Math.Min(1f, valveCount * wetDuration / cooldown);
        }

        /// <summary>是否可能 100% 永控淋濕。</summary>
        public static bool AllowsPermanentWet(int valveCount, float cooldown, float wetDuration)
        {
            return MaxWetFraction(valveCount, cooldown, wetDuration) >= 1f;
        }
    }
}
