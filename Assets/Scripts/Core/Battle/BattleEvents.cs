using System;
using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>
    /// 跨模組戰鬥事件匯流排（Exploration ↔ Combat ↔ UI）。
    /// 所有 static 事件在 SubsystemRegistration 清空（Domain Reload 關閉）。
    /// </summary>
    public static class BattleEvents
    {
        /// <summary>3D 端請求開戰。</summary>
        public static event Action<BattleContext> BattleRequested;
        /// <summary>2D 戰場已載入、戰鬥正式開始。</summary>
        public static event Action<BattleContext> BattleStarted;
        /// <summary>戰鬥結算（勝利／撤退／敗北）。</summary>
        public static event Action<BattleOutcome, BattleContext> BattleEnded;
        /// <summary>戰鬥被強制中止（讀檔或返回標題）：不結算、不發掉落。</summary>
        public static event Action<BattleContext> BattleAborted;
        /// <summary>暫停選單請求撤退。</summary>
        public static event Action RetreatRequested;
        /// <summary>勝利掉落已發放（實際發放數, 因上限未發放數）。</summary>
        public static event Action<int, int> LootGranted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            LootGranted = null;
            BattleRequested = null;
            BattleStarted = null;
            BattleEnded = null;
            BattleAborted = null;
            RetreatRequested = null;
        }

        /// <summary>發布開戰請求。</summary>
        public static void RaiseBattleRequested(BattleContext context) => BattleRequested?.Invoke(context);

        /// <summary>發布戰鬥開始。</summary>
        public static void RaiseBattleStarted(BattleContext context) => BattleStarted?.Invoke(context);

        /// <summary>發布戰鬥結算。</summary>
        public static void RaiseBattleEnded(BattleOutcome outcome, BattleContext context) => BattleEnded?.Invoke(outcome, context);

        /// <summary>發布強制中止。</summary>
        public static void RaiseBattleAborted(BattleContext context) => BattleAborted?.Invoke(context);

        /// <summary>發布撤退請求。</summary>
        public static void RaiseRetreatRequested() => RetreatRequested?.Invoke();

        /// <summary>發布掉落結果。</summary>
        public static void RaiseLootGranted(int granted, int overflow) => LootGranted?.Invoke(granted, overflow);
    }
}
