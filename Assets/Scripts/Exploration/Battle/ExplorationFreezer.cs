using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Exploration
{
    /// <summary>
    /// 3D 端戰鬥凍結（Phase 1 最小版，供 3D↔2D Spike）：訂閱 <see cref="BattleEvents"/>，
    /// 戰鬥開始凍結 3D 玩家（停控制、isKinematic、隱藏 Visuals、探索相機隨之停用），結束或中止時恢復。
    /// 不使用 timeScale。Phase 2 擴充為凍結所有 IFreezable。
    /// </summary>
    public sealed class ExplorationFreezer : MonoBehaviour
    {
        [SerializeField, Tooltip("3D 玩家控制器。")]
        private ExplorationController player;

        private void OnEnable()
        {
            BattleEvents.BattleStarted += HandleBattleStarted;
            BattleEvents.BattleEnded += HandleBattleEnded;
            BattleEvents.BattleAborted += HandleBattleAborted;
        }

        private void OnDisable()
        {
            BattleEvents.BattleStarted -= HandleBattleStarted;
            BattleEvents.BattleEnded -= HandleBattleEnded;
            BattleEvents.BattleAborted -= HandleBattleAborted;
        }

        private void HandleBattleStarted(BattleContext context)
        {
            if (player != null) player.SetFrozen(true);
        }

        private void HandleBattleEnded(BattleOutcome outcome, BattleContext context)
        {
            if (player != null) player.SetFrozen(false);
        }

        private void HandleBattleAborted(BattleContext context)
        {
            if (player != null) player.SetFrozen(false);
        }
    }
}
