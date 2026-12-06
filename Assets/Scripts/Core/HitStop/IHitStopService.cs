namespace EdenFall.Core
{
    /// <summary>
    /// 頓幀服務（Bootstrap 常駐的 <see cref="HitStopController"/> 實作並註冊到 <see cref="CoreServices"/>）。
    /// 只在 <see cref="GameState.Combat"/> 生效；其他狀態的請求直接略過。
    /// </summary>
    public interface IHitStopService
    {
        /// <summary>目前是否頓幀中。</summary>
        bool IsActive { get; }

        /// <summary>
        /// 請求頓幀：以真實時間 <paramref name="duration"/> 秒，把遊戲時間放慢到 <paramref name="timeScale"/>（0～1）。
        /// 頓幀中再次請求時不疊加，取較長時長與較低倍率。
        /// </summary>
        void Request(float duration, float timeScale);
    }
}
