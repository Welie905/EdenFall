using EdenFall.Core;
using UnityEngine;

namespace EdenFall.UI
{
    /// <summary>
    /// 把探索提示（<see cref="ExplorationEvents.NotificationRequested"/>）與勝利掉落（<see cref="BattleEvents.LootGranted"/>）
    /// 轉成 Toast 訊息。常駐 Canvas。
    /// </summary>
    public sealed class GameNotificationPresenter : MonoBehaviour
    {
        [SerializeField, Tooltip("提示訊息元件。")]
        private ToastNotifier toast;

        [SerializeField, Tooltip("掉落提示格式（{0} = 取得數）。")]
        private string lootFormat = "獲得補品 ×{0}";

        [SerializeField, Tooltip("掉落因上限未發放時的提示。")]
        private string lootFullMessage = "補品已滿";

        private void OnEnable()
        {
            ExplorationEvents.NotificationRequested += Show;
            BattleEvents.LootGranted += HandleLoot;
        }

        private void OnDisable()
        {
            ExplorationEvents.NotificationRequested -= Show;
            BattleEvents.LootGranted -= HandleLoot;
        }

        private void Show(string message)
        {
            if (toast != null) toast.Show(message);
        }

        private void HandleLoot(int granted, int overflow)
        {
            if (granted > 0 && overflow > 0) Show($"{string.Format(lootFormat, granted)}（{lootFullMessage}）");
            else if (granted > 0) Show(string.Format(lootFormat, granted));
            else if (overflow > 0) Show(lootFullMessage);
        }
    }
}
