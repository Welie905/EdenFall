using System;
using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 玩家戰鬥手感參數（docs/02 §6、§6.1 起始值）。由 CombatStateMachine 以 [SerializeField] 持有，
    /// 實機調整後回填文件。所有時間以秒計、受 timeScale 影響。
    /// </summary>
    [Serializable]
    public class PlayerCombatTuning
    {
        [Header("格擋")]
        [Tooltip("按下 RMB 起算的完美格擋窗口。")]
        public float perfectParryWindow = 0.20f;
        [Tooltip("普通格擋承受傷害倍率（0.5 = 減傷 50%）。")]
        public float normalBlockDamageMultiplier = 0.50f;
        [Tooltip("普通格擋受擊硬直（不可移動，可被閃避／跳躍中斷）。")]
        public float blockStunDuration = 0.15f;
        [Tooltip("完美格擋後可反擊的時間。")]
        public float parryCounterWindow = 0.50f;

        [Header("閃避")]
        [Tooltip("閃避冷卻。")]
        public float dodgeCooldown = 1.00f;
        [Tooltip("閃避無敵與穿身期間（也是閃避動作長度）。")]
        public float dodgeInvincibleDuration = 0.30f;
        [Tooltip("穿身結束仍重疊時延後恢復碰撞的上限，超時微推開。")]
        public float overlapRecoveryTimeout = 0.30f;

        [Header("輸入")]
        [Tooltip("長按 LMB 轉蓄力門檻（0 延遲先出輕擊）。")]
        public float chargeThreshold = 0.25f;
        [Tooltip("不可取消期間按鍵緩衝保留時間。")]
        public float inputBufferWindow = 0.15f;

        [Header("地面普攻")]
        [Tooltip("地面普攻連段數；最後一段結束後回 IdleMove。")]
        public int lightComboCount = 3;
        [Tooltip("普攻前搖。")]
        public float lightStartup = 0.08f;
        [Tooltip("普攻判定。")]
        public float lightActive = 0.08f;
        [Tooltip("第 1、2 段後搖。")]
        public float lightRecovery = 0.20f;
        [Tooltip("最後一段後搖。")]
        public float lightFinisherRecovery = 0.35f;

        [Header("空中普攻")]
        [Tooltip("空中普攻前搖。")]
        public float airStartup = 0.08f;
        [Tooltip("空中普攻判定。")]
        public float airActive = 0.10f;
        [Tooltip("空中普攻後搖（落地立即取消）。")]
        public float airRecovery = 0.15f;

        [Header("蓄力重擊")]
        [Tooltip("從轉入蓄力起算到蓄滿；未蓄滿放開＝取消蓄力不出招。")]
        public float chargeFullTime = 0.50f;
        [Tooltip("蓄力重擊前搖。")]
        public float heavyStartup = 0.10f;
        [Tooltip("蓄力重擊判定。")]
        public float heavyActive = 0.10f;
        [Tooltip("蓄力重擊後搖。")]
        public float heavyRecovery = 0.40f;

        [Header("其他")]
        [Tooltip("戰鬥中飲用補品時間（完成才扣道具）。")]
        public float healDuration = 1.00f;
        [Tooltip("玩家受擊硬直。")]
        public float hitstunDuration = 0.35f;
        [Tooltip("敵先碰到玩家時的開場硬直。")]
        public float openingStaggerDuration = 1.00f;
        [Tooltip("受擊擊退距離（公尺）。")]
        public float knockbackDistance = 1.0f;
    }
}
