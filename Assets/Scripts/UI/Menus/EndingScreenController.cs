using EdenFall.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EdenFall.UI
{
    /// <summary>
    /// 通關結算畫面（常駐 Canvas）：實作 <see cref="IEndingScreen"/>，於 Awake 註冊至 CoreServices。
    /// 最終戰勝利後由 SceneFlowController 在 <see cref="GameState.Ending"/> 狀態呼叫 <see cref="Show"/>；
    /// 顯示通關祝賀與摘要（擊敗對象、遊玩時間、剩餘 HP），「返回標題」呼叫 <see cref="SceneFlowController.ReturnToTitle"/>，
    /// 「退出至桌面」直接結束程式（docs/01 §3 通關結算）。不寫存檔；畫面在回到 Title 後收起。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class EndingScreenController : MonoBehaviour, IEndingScreen
    {
        [SerializeField, Tooltip("標題文字。")]
        private TMP_Text titleText;

        [SerializeField, Tooltip("摘要文字。")]
        private TMP_Text summaryText;

        [SerializeField, Tooltip("「返回標題」按鈕。")]
        private Button returnToTitleButton;

        [SerializeField, Tooltip("「退出至桌面」按鈕（可留空）。")]
        private Button quitButton;

        [SerializeField, Tooltip("標題內容。")]
        private string title = "通關！";

        [SerializeField, TextArea, Tooltip("摘要格式（{0} = 擊敗對象, {1} = 遊玩時間, {2} = 剩餘 HP, {3} = 最大 HP）。")]
        private string summaryFormat = "成功擊敗了{0}！\n遊玩時間　{1}\n剩餘 HP　{2}/{3}\n\n（通關不寫入存檔；從標題「繼續遊戲」可回到 Boss 戰之前再挑戰）";

        [SerializeField, Tooltip("無法取得敵人名稱時顯示的擊敗對象。")]
        private string fallbackDefeatedName = "汽水怪";

        private CanvasGroup _group;
        private GameStateManager _state;
        private bool _shown;
        private bool _leaving;

        /// <summary>結算畫面是否顯示中。</summary>
        public bool IsShown => _shown;

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            UIVisibility.SetVisible(_group, false);
            if (returnToTitleButton != null) returnToTitleButton.onClick.AddListener(HandleReturnToTitle);
            if (quitButton != null) quitButton.onClick.AddListener(HandleQuit);
            CoreServices.Register<IEndingScreen>(this);
        }

        private void Start()
        {
            CoreServices.WhenReady(Bind);
        }

        private void OnDestroy()
        {
            CoreServices.Unregister<IEndingScreen>(this);
            if (_state != null) _state.StateChanged -= HandleStateChanged;
        }

        private void Bind()
        {
            if (this == null) return;
            if (CoreServices.TryGet(out _state)) _state.StateChanged += HandleStateChanged;
        }

        /// <inheritdoc />
        public void Show(BattleContext finalBattle)
        {
            GameDifficulty difficulty = DifficultyManager.CurrentOrDefault;
            if (titleText != null) titleText.text = EndingSummaryFormatter.FormatTitle(title, difficulty);
            if (summaryText != null) summaryText.text = BuildSummary(finalBattle, difficulty);
            _shown = true;
            _leaving = false;
            UIVisibility.SetVisible(_group, true);
            UIVisibility.Select(returnToTitleButton);
#if UNITY_EDITOR || DEBUG
            Debug.Log($"[EndingScreen] 顯示通關結算畫面（{DifficultyRules.DisplayName(difficulty)}）");
#endif
        }

        private string BuildSummary(BattleContext finalBattle, GameDifficulty difficulty)
        {
            string defeated = EndingSummaryFormatter.DefeatedName(finalBattle, fallbackDefeatedName);
            float playTime = CoreServices.TryGet(out PlayTimeTracker tracker) ? tracker.PlayTimeSeconds : 0f;
            int hp = 0;
            int maxHp = 0;
            if (CoreServices.TryGet(out PlayerStats stats))
            {
                hp = stats.Hp;
                maxHp = stats.MaxHp;
            }
            string body = string.Format(summaryFormat, defeated, EndingSummaryFormatter.FormatPlayTime(playTime), hp, maxHp);
            return EndingSummaryFormatter.PrependDifficulty(body, difficulty);
        }

        private void HandleReturnToTitle()
        {
            if (!_shown || _leaving) return;
            if (!CoreServices.TryGet(out SceneFlowController flow) || !flow.ReturnToTitle()) return;
            // 返回流程開始：保留畫面直到淡出完成（避免露出底下的場景），但不再接受點擊。
            _leaving = true;
            _group.interactable = false;
#if UNITY_EDITOR || DEBUG
            Debug.Log("[EndingScreen] 返回標題");
#endif
        }

        private void HandleQuit()
        {
            if (!_shown || _leaving) return;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.ExitPlaymode();
#else
            Application.Quit();
#endif
        }

        // Ending → Transitioning（淡出中）保持顯示；進入其他狀態（Title 等）時收起。
        private void HandleStateChanged(GameState from, GameState to)
        {
            if (!_shown || to == GameState.Ending || to == GameState.Transitioning) return;
            _shown = false;
            _leaving = false;
            UIVisibility.SetVisible(_group, false);
        }
    }

    /// <summary>結算畫面摘要的純邏輯（供 EditMode 測試）。</summary>
    internal static class EndingSummaryFormatter
    {
        /// <summary>結算標題（附加難度徽章）。</summary>
        public static string FormatTitle(string baseTitle, GameDifficulty difficulty)
        {
            return $"{baseTitle}（{DifficultyRules.DisplayName(difficulty)}）";
        }

        /// <summary>於摘要頂端加上難度列，保留原有摘要格式相容性。</summary>
        public static string PrependDifficulty(string summaryBody, GameDifficulty difficulty)
        {
            return $"難度　{DifficultyRules.DisplayName(difficulty)}\n{summaryBody}";
        }

        /// <summary>遊玩時間格式：未滿 1 小時為 mm:ss，否則 h:mm:ss；負值視為 0。</summary>
        public static string FormatPlayTime(float seconds)
        {
            int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
            int h = total / 3600;
            int m = total / 60 % 60;
            int s = total % 60;
            return h > 0 ? $"{h}:{m:00}:{s:00}" : $"{m:00}:{s:00}";
        }

        /// <summary>擊敗對象名稱：優先取編隊中的 Boss，其次第一隻敵人；都沒有時用 <paramref name="fallback"/>。</summary>
        public static string DefeatedName(BattleContext context, string fallback)
        {
            if (context == null || context.Enemies == null || context.Enemies.Count == 0) return fallback;
            EnemyData first = null;
            foreach (EnemyData enemy in context.Enemies)
            {
                if (enemy == null) continue;
                if (enemy.Tier == EnemyTier.Boss) return enemy.DisplayName;
                if (first == null) first = enemy;
            }
            return first != null ? first.DisplayName : fallback;
        }
    }
}
