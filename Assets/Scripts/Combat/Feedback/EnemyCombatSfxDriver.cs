using System.Collections.Generic;
using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 敵人側音效驅動（掛在 Player2D Root，每場戰鬥一份）：只監聽 <see cref="BattleEvents.EnemyStatusChanged"/>、
    /// <see cref="BattleEvents.BossPhaseChanged"/> 與 <see cref="BattleEvents.EnemyCueTriggered"/>，
    /// 決定播哪個 <see cref="SoundCue"/>；不改變任何戰鬥邏輯。欄位留空則不出聲。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyCombatSfxDriver : MonoBehaviour
    {
        [Header("一般戰鬥事件")]
        [SerializeField, Tooltip("敵人受傷（仍存活）。")]
        private SoundCue hurtCue;

        [SerializeField, Tooltip("敵人被破甲。")]
        private SoundCue armorBreakCue;

        [SerializeField, Tooltip("敵人開始淋濕（水閥門）。")]
        private SoundCue wetCue;

        [SerializeField, Tooltip("一般／精英敵人死亡。")]
        private SoundCue deathCue;

        [SerializeField, Tooltip("Boss 死亡；留空則改播一般死亡音效。")]
        private SoundCue bossDeathCue;

        [SerializeField, Tooltip("Boss 轉階段咆哮。")]
        private SoundCue bossRoarCue;

        [Header("困難模式進階警示與獎賞")]
        [SerializeField, Tooltip("困難模式：近戰二段變招或蓄力反制墊步警示音。")]
        private SoundCue hardComboTelegraphCue;

        [SerializeField, Tooltip("困難模式：遠程小怪兩連發節奏彈警示音。")]
        private SoundCue hardRangedBurstCue;

        [SerializeField, Tooltip("困難模式：精英正面舉盾反擊金屬震響。")]
        private SoundCue hardShieldBashCue;

        [SerializeField, Tooltip("困難模式：精英半血折返二段紅光衝刺警示音。")]
        private SoundCue hardDoubleDashCue;

        [SerializeField, Tooltip("困難模式：汽水怪 Boss 紅光衝撞接氣泡爆裂雙段警報。")]
        private SoundCue hardBossComboRedCue;

        [SerializeField, Tooltip("困難模式：汽水怪 Boss 殘血 25% 過壓短咆哮。")]
        private SoundCue hardBossOverpressureCue;

        [SerializeField, Tooltip("困難模式：完美格擋或反彈命中延長 Boss 淋濕的正向獎賞音。")]
        private SoundCue hardWetExtendedCue;

        private readonly Dictionary<int, EnemyHudStatus> _lastStatus = new Dictionary<int, EnemyHudStatus>();

        private void OnEnable()
        {
            BattleEvents.EnemyStatusChanged += HandleEnemyStatusChanged;
            BattleEvents.BossPhaseChanged += HandleBossPhaseChanged;
            BattleEvents.EnemyCueTriggered += HandleEnemyCueTriggered;
        }

        private void OnDisable()
        {
            BattleEvents.EnemyStatusChanged -= HandleEnemyStatusChanged;
            BattleEvents.BossPhaseChanged -= HandleBossPhaseChanged;
            BattleEvents.EnemyCueTriggered -= HandleEnemyCueTriggered;
            _lastStatus.Clear();
        }

        private void HandleEnemyStatusChanged(EnemyHudStatus status)
        {
            bool hasPrevious = _lastStatus.TryGetValue(status.EnemyId, out EnemyHudStatus previous);
            _lastStatus[status.EnemyId] = status;

            EnemySoundEvent events = EnemyStatusDiff.Compare(hasPrevious, previous, status);
            if (events == EnemySoundEvent.None) return;

            if ((events & EnemySoundEvent.Died) != 0)
            {
                Play(status.IsBoss && bossDeathCue != null ? bossDeathCue : deathCue);
                return;
            }
            if ((events & EnemySoundEvent.Hurt) != 0) Play(hurtCue);
            if ((events & EnemySoundEvent.ArmorBroken) != 0) Play(armorBreakCue);
            if ((events & EnemySoundEvent.WetStarted) != 0) Play(wetCue);
        }

        private void HandleBossPhaseChanged(int enemyId, BossHudPhase phase)
        {
            if (phase == BossHudPhase.Roar) Play(bossRoarCue);
        }

        private void HandleEnemyCueTriggered(EnemyCueEvent cueEvent)
        {
            switch (cueEvent)
            {
                case EnemyCueEvent.HardComboTelegraph:
                    Play(hardComboTelegraphCue);
                    break;
                case EnemyCueEvent.HardRangedBurst:
                    Play(hardRangedBurstCue);
                    break;
                case EnemyCueEvent.HardShieldBash:
                    Play(hardShieldBashCue);
                    break;
                case EnemyCueEvent.HardDoubleDash:
                    Play(hardDoubleDashCue);
                    break;
                case EnemyCueEvent.HardBossComboRed:
                    Play(hardBossComboRedCue);
                    break;
                case EnemyCueEvent.HardBossOverpressure:
                    Play(hardBossOverpressureCue != null ? hardBossOverpressureCue : bossRoarCue);
                    break;
                case EnemyCueEvent.HardWetExtended:
                    Play(hardWetExtendedCue != null ? hardWetExtendedCue : wetCue);
                    break;
            }
        }

        private static void Play(SoundCue cue)
        {
            if (cue != null) cue.Play();
        }
    }
}
