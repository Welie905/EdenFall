using System;
using EdenFall.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EdenFall.UI
{
    /// <summary>
    /// 難度選擇面板（常駐 Canvas，註冊至 CoreServices）：
    /// 標題畫面按「開始新遊戲」後開啟，呈現「一般模式」與「困難模式」卡片與差異說明，
    /// 並預留立繪／底圖 <see cref="Image"/> 欄位供 UI 美術替換。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class DifficultySelectPanel : MonoBehaviour
    {
        [Header("標題與按鈕")]
        [SerializeField, Tooltip("面板標題文字。")]
        private TMP_Text titleText;

        [SerializeField, Tooltip("選擇一般模式按鈕。")]
        private Button normalButton;

        [SerializeField, Tooltip("一般模式說明文字。")]
        private TMP_Text normalDescriptionText;

        [SerializeField, Tooltip("一般模式預留美術插槽（可留空，供 UI 組替換）。")]
        private Image normalArtworkSlot;

        [SerializeField, Tooltip("選擇困難模式按鈕。")]
        private Button hardButton;

        [SerializeField, Tooltip("困難模式說明文字。")]
        private TMP_Text hardDescriptionText;

        [SerializeField, Tooltip("困難模式預留美術插槽（可留空，供 UI 組替換）。")]
        private Image hardArtworkSlot;

        [SerializeField, Tooltip("返回按鈕。")]
        private Button backButton;

        [Header("預設文案")]
        [SerializeField, Tooltip("面板標題內容。")]
        private string panelTitle = "選擇難度";

        [SerializeField, TextArea, Tooltip("一般模式說明。")]
        private string normalDescription = "原版節奏體驗完整劇情\n敵人依標準招式出招\n探索補給點可無限次使用";

        [SerializeField, TextArea, Tooltip("困難模式說明。")]
        private string hardDescription = "敵人狀態機升級、會變招與協同壓迫\n敵人傷害提高，玩家數值不變\n每個補給點僅限一次（戰敗重生還原）";

        private CanvasGroup _group;
        private Action<GameDifficulty> _onSelected;
        private Action _onClosed;

        /// <summary>面板是否開啟中。</summary>
        public bool IsOpen { get; private set; }

        /// <summary>一般模式美術插槽（供 Editor 工具與 UI 檢查）。</summary>
        public Image NormalArtworkSlot => normalArtworkSlot;

        /// <summary>困難模式美術插槽（供 Editor 工具與 UI 檢查）。</summary>
        public Image HardArtworkSlot => hardArtworkSlot;

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            UIVisibility.SetVisible(_group, false);
            if (normalButton != null) normalButton.onClick.AddListener(() => Select(GameDifficulty.Normal));
            if (hardButton != null) hardButton.onClick.AddListener(() => Select(GameDifficulty.Hard));
            if (backButton != null) backButton.onClick.AddListener(Close);
            ApplyLabels();
            CoreServices.Register(this);
        }

        private void OnDestroy()
        {
            CoreServices.Unregister(this);
        }

        /// <summary>開啟難度選擇面板；選定難度後先隱藏再呼叫 <paramref name="onSelected"/>。</summary>
        public void Open(Action<GameDifficulty> onSelected, Action onClosed = null)
        {
            _onSelected = onSelected;
            _onClosed = onClosed;
            IsOpen = true;
            ApplyLabels();
            UIVisibility.SetVisible(_group, true);
            transform.SetAsLastSibling();
            UIVisibility.Select(normalButton != null ? normalButton : backButton);
        }

        /// <summary>取消並關閉面板（返回按鈕或 ESC）。</summary>
        public void Close()
        {
            if (!IsOpen) return;
            Action callback = _onClosed;
            Hide();
            callback?.Invoke();
        }

        /// <summary>直接隱藏，不呼叫回呼。</summary>
        public void Hide()
        {
            IsOpen = false;
            _onSelected = null;
            _onClosed = null;
            UIVisibility.SetVisible(_group, false);
        }

        private void Select(GameDifficulty difficulty)
        {
            if (!IsOpen) return;
            Action<GameDifficulty> callback = _onSelected;
            Hide();
            callback?.Invoke(difficulty);
        }

        private void ApplyLabels()
        {
            if (titleText != null) titleText.text = panelTitle;
            if (normalDescriptionText != null) normalDescriptionText.text = normalDescription;
            if (hardDescriptionText != null) hardDescriptionText.text = hardDescription;
        }
    }
}
