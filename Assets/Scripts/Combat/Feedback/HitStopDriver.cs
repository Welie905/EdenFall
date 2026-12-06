using System.Collections.Generic;
using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 頓幀觸發端（掛在 Player2D Root，每場戰鬥一份）：只監聽 <see cref="CombatStateMachine.HitResolved"/>（玩家彈反、格擋、受擊）
    /// 與 <see cref="BattleEvents.EnemyStatusChanged"/>（敵人受傷、破甲、死亡），向 Core 的 <see cref="IHitStopService"/> 請求頓幀；
    /// 不改變任何戰鬥邏輯。時長設為 0 的情況不頓幀；Bootstrap 沒有頓幀服務時安靜略過。
    /// </summary>
    [RequireComponent(typeof(CombatStateMachine))]
    [DisallowMultipleComponent]
    public sealed class HitStopDriver : MonoBehaviour
    {
        [SerializeField, Tooltip("各打擊情況的頓幀時長（真實秒數；0 = 不頓幀）。")]
        private HitStopDurations durations = HitStopDurations.Default;

        [SerializeField, Range(0f, 1f), Tooltip("頓幀期間的時間倍率（0.05 = 放慢到 5%）。不建議設 0，以免與 ESC 暫停混淆。")]
        private float timeScale = 0.05f;

        private CombatStateMachine _machine;
        private readonly Dictionary<int, EnemyHudStatus> _lastStatus = new Dictionary<int, EnemyHudStatus>();

        private void Awake()
        {
            _machine = GetComponent<CombatStateMachine>();
            _machine.HitResolved += HandleHitResolved;
        }

        private void OnDestroy()
        {
            if (_machine != null) _machine.HitResolved -= HandleHitResolved;
        }

        private void OnEnable()
        {
            BattleEvents.EnemyStatusChanged += HandleEnemyStatusChanged;
        }

        private void OnDisable()
        {
            BattleEvents.EnemyStatusChanged -= HandleEnemyStatusChanged;
            _lastStatus.Clear();
        }

        private void HandleHitResolved(HitOutcome outcome, AttackInfo info)
        {
            Request(HitStopSelection.ForPlayerOutcome(outcome, durations));
        }

        private void HandleEnemyStatusChanged(EnemyHudStatus status)
        {
            bool hasPrevious = _lastStatus.TryGetValue(status.EnemyId, out EnemyHudStatus previous);
            _lastStatus[status.EnemyId] = status;

            EnemySoundEvent events = EnemyStatusDiff.Compare(hasPrevious, previous, status);
            if (events == EnemySoundEvent.None) return;
            Request(HitStopSelection.ForEnemyEvents(events, status.IsBoss, durations));
        }

        private void Request(float duration)
        {
            if (duration <= 0f) return;
            if (CoreServices.TryGet(out IHitStopService hitStop)) hitStop.Request(duration, timeScale);
        }
    }
}
