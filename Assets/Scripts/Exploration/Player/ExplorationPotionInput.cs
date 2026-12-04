using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Exploration
{
    /// <summary>
    /// 掛在 Player3DRoot：探索中按 Q 立即飲用補品（與戰鬥共用 PlayerStats.TryDrinkPotion）；
    /// HP 已滿或沒有補品時經 ExplorationEvents 提示。
    /// </summary>
    [RequireComponent(typeof(ExplorationController))]
    [DisallowMultipleComponent]
    public sealed class ExplorationPotionInput : MonoBehaviour
    {
        [SerializeField, Tooltip("HP 已滿時的提示。")]
        private string hpFullMessage = "HP 已滿";

        [SerializeField, Tooltip("沒有補品時的提示。")]
        private string noPotionMessage = "沒有補品";

        [SerializeField, Tooltip("飲用成功的提示（{0} = 回復量）。")]
        private string drankMessage = "回復 {0} HP";

        private ExplorationController _player;
        private InputReader _input;
        private GameStateManager _state;

        private void Awake()
        {
            _player = GetComponent<ExplorationController>();
        }

        private void Start()
        {
            CoreServices.WhenReady(Bind);
        }

        private void OnDestroy()
        {
            if (_input != null) _input.ExplorationPotionPressed -= HandlePotion;
        }

        private void Bind()
        {
            if (this == null) return;
            CoreServices.TryGet(out _state);
            if (CoreServices.TryGet(out _input)) _input.ExplorationPotionPressed += HandlePotion;
        }

        private void HandlePotion()
        {
            if (_state == null || _state.CurrentState != GameState.Exploration || !_player.IsActiveInWorld) return;
            if (!CoreServices.TryGet(out PlayerStats stats)) return;
            switch (stats.TryDrinkPotion())
            {
                case PotionUseResult.Ok:
                    ExplorationEvents.RaiseNotification(string.Format(drankMessage, stats.PotionHealAmount));
                    break;
                case PotionUseResult.HpFull:
                    ExplorationEvents.RaiseNotification(hpFullMessage);
                    break;
                case PotionUseResult.NoPotion:
                    ExplorationEvents.RaiseNotification(noPotionMessage);
                    break;
            }
        }
    }
}
