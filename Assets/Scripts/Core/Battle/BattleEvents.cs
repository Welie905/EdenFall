using System;
using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>困難模式敵人特殊招式與獎賞音效事件（純資料，供 EnemyCombatSfxDriver 播對應 SoundCue）。</summary>
    public enum EnemyCueEvent
    {
        /// <summary>近戰二段變招或蓄力反制墊步警示音。</summary>
        HardComboTelegraph,
        /// <summary>遠程小怪兩連發節奏彈警示音。</summary>
        HardRangedBurst,
        /// <summary>精英正面舉盾反擊金屬震響。</summary>
        HardShieldBash,
        /// <summary>精英半血折返二段紅光衝刺警示音。</summary>
        HardDoubleDash,
        /// <summary>汽水怪 Boss 紅光連攜技（衝撞接氣泡爆裂）雙段警報。</summary>
        HardBossComboRed,
        /// <summary>汽水怪 Boss 殘血 25% 過壓短咆哮。</summary>
        HardBossOverpressure,
        /// <summary>完美彈反或反彈噴吐命中 Boss 時延長淋濕的正向獎賞音。</summary>
        HardWetExtended,
    }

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
        /// <summary>敵方 HUD 狀態變化（生成、受傷、破甲、淋濕開始／重置／變乾、死亡）。純資料，供 BattleHUD 使用。</summary>
        public static event Action<EnemyHudStatus> EnemyStatusChanged;
        /// <summary>Boss 階段變化（敵人編號, 新階段）。Boss 生成時以 <see cref="BossHudPhase.One"/> 發布一次。</summary>
        public static event Action<int, BossHudPhase> BossPhaseChanged;
        /// <summary>攻擊權持有者變化（持有者敵人編號；0 = 沒有人持有）。供 Debug 面板顯示 Token 狀態。</summary>
        public static event Action<int> AttackTokenChanged;
        /// <summary>困難模式敵人特殊動作或獎賞音效事件（純資料，供音效驅動播放）。</summary>
        public static event Action<EnemyCueEvent> EnemyCueTriggered;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            LootGranted = null;
            EnemyStatusChanged = null;
            BossPhaseChanged = null;
            AttackTokenChanged = null;
            EnemyCueTriggered = null;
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

        /// <summary>發布敵方 HUD 狀態。</summary>
        public static void RaiseEnemyStatusChanged(in EnemyHudStatus status) => EnemyStatusChanged?.Invoke(status);

        /// <summary>發布 Boss 階段變化。</summary>
        public static void RaiseBossPhaseChanged(int enemyId, BossHudPhase phase) => BossPhaseChanged?.Invoke(enemyId, phase);

        /// <summary>發布攻擊權持有者變化。</summary>
        public static void RaiseAttackTokenChanged(int holderEnemyId) => AttackTokenChanged?.Invoke(holderEnemyId);

        /// <summary>發布困難模式敵人特殊音效事件。</summary>
        public static void RaiseEnemyCue(EnemyCueEvent cueEvent) => EnemyCueTriggered?.Invoke(cueEvent);
    }
}
