using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 戰鬥表現「提示點」的共用介面（抽象元件，可在 Inspector 拖曳）。
    /// 驅動端（<see cref="PlayerCombatFeedback"/>、<see cref="HitboxCueDriver"/>）只決定「何時、哪個動作」，
    /// 外觀由子類別決定：Phase 2 用色塊佔位（<see cref="BlockCue"/>、<see cref="SpriteTintCue"/>），
    /// 之後特效只要繼承本類別（粒子、Sprite 動畫、光效）並掛到同一個欄位即可替換，不需改戰鬥邏輯。
    /// </summary>
    public abstract class CombatCue : MonoBehaviour
    {
        /// <summary>是否持續顯示中（Play 之後、Stop 之前）。</summary>
        public bool IsPlaying { get; private set; }

        /// <summary>開始持續顯示（重複呼叫無作用）。</summary>
        public void Play()
        {
            if (IsPlaying) return;
            IsPlaying = true;
            OnPlay();
        }

        /// <summary>停止持續顯示（重複呼叫無作用）。</summary>
        public void Stop()
        {
            if (!IsPlaying) return;
            IsPlaying = false;
            OnStop();
        }

        /// <summary>更新進度（0～1，例如蓄力、飲用）；不需要進度的提示可忽略。</summary>
        public virtual void SetProgress(float progress01) { }

        /// <summary>播放一次性提示（例如喝完、被打斷、彈反成功）。</summary>
        public virtual void Trigger() { }

        /// <summary>Play 時呼叫。</summary>
        protected virtual void OnPlay() { }

        /// <summary>Stop 時呼叫。</summary>
        protected virtual void OnStop() { }
    }
}
