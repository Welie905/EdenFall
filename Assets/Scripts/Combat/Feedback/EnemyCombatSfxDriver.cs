using System.Collections.Generic;
using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 敵人側音效驅動（掛在 Player2D Root，每場戰鬥一份）：只監聽 <see cref="BattleEvents.EnemyStatusChanged"/>
    /// 與 <see cref="BattleEvents.BossPhaseChanged"/>，比對前後快照決定播哪個 <see cref="SoundCue"/>；不改變任何戰鬥邏輯。
    /// 欄位留空則不出聲。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyCombatSfxDriver : MonoBehaviour
    {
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

        private readonly Dictionary<int, EnemyHudStatus> _lastStatus = new Dictionary<int, EnemyHudStatus>();

        private void OnEnable()
        {
            BattleEvents.EnemyStatusChanged += HandleEnemyStatusChanged;
            BattleEvents.BossPhaseChanged += HandleBossPhaseChanged;
        }

        private void OnDisable()
        {
            BattleEvents.EnemyStatusChanged -= HandleEnemyStatusChanged;
            BattleEvents.BossPhaseChanged -= HandleBossPhaseChanged;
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

        private static void Play(SoundCue cue)
        {
            if (cue != null) cue.Play();
        }
    }
}
