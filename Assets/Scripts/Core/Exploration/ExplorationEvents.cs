using System;
using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>
    /// 探索層 → UI 的 static 事件（HUD 不直接讀 Exploration 腳本）。
    /// 所有 static 事件在 SubsystemRegistration 清空（Domain Reload 關閉）。
    /// </summary>
    public static class ExplorationEvents
    {
        /// <summary>可互動提示變化：參數為提示文字，null 代表隱藏。</summary>
        public static event Action<string> InteractPromptChanged;

        /// <summary>投擲瞄準開始／結束。</summary>
        public static event Action<bool> ThrowAimingChanged;

        /// <summary>請 UI 顯示簡短提示（例：「補品已滿」「HP 已滿」）。</summary>
        public static event Action<string> NotificationRequested;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            InteractPromptChanged = null;
            ThrowAimingChanged = null;
            NotificationRequested = null;
        }

        /// <summary>發布互動提示（null 代表隱藏）。</summary>
        public static void RaiseInteractPromptChanged(string prompt) => InteractPromptChanged?.Invoke(prompt);

        /// <summary>發布投擲瞄準狀態。</summary>
        public static void RaiseThrowAimingChanged(bool aiming) => ThrowAimingChanged?.Invoke(aiming);

        /// <summary>發布提示訊息。</summary>
        public static void RaiseNotification(string message)
        {
            if (!string.IsNullOrEmpty(message)) NotificationRequested?.Invoke(message);
        }
    }

    /// <summary>
    /// 可被 ExplorationFreezer 凍結／解凍的 3D 動態物件（敵人、飛行中的投擲物、移動機關）。
    /// 戰鬥期間 3D 世界不使用 timeScale 凍結，改由各物件自行停止。
    /// </summary>
    public interface IFreezable
    {
        /// <summary>凍結或解凍；解凍時恢復凍結前的狀態。</summary>
        void SetFrozen(bool frozen);
    }
}
