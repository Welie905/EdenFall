using System;
using EdenFall.Core;
using TMPro;
using UnityEngine;

namespace EdenFall.UI
{
    /// <summary>
    /// 存檔選擇面板（常駐 Canvas，Title 與暫停選單共用）：固定顯示自動槽與手動槽兩張卡片，
    /// 顯示區域名稱、存檔時間與 HP；空槽或損毀槽禁用點擊。註冊至 CoreServices 供 Title 場景取得。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class LoadSavePanel : MonoBehaviour
    {
        /// <summary>一張槽位卡片的 UI 參考。</summary>
        [Serializable]
        public class SlotCard
        {
            [Tooltip("卡片按鈕（點擊即選擇此槽）。")]
            public UnityEngine.UI.Button button;

            [Tooltip("卡片內容文字。")]
            public TMP_Text detailText;
        }

        [SerializeField, Tooltip("自動存檔槽卡片。")]
        private SlotCard autoCard = new SlotCard();

        [SerializeField, Tooltip("手動存檔槽卡片。")]
        private SlotCard manualCard = new SlotCard();

        [SerializeField, Tooltip("返回按鈕。")]
        private UnityEngine.UI.Button backButton;

        [SerializeField, Tooltip("卡片內容格式：{0}=區域名稱、{1}=存檔時間、{2}=HP。")]
        private string cardFormat = "{0}\n{1}\nHP {2}";

        [SerializeField, Tooltip("空槽顯示文字。")]
        private string emptyText = "尚無紀錄";

        [SerializeField, Tooltip("損毀或版本不相容時的顯示文字。")]
        private string corruptText = "存檔損毀或版本不相容";

        private CanvasGroup _group;
        private SaveSystem _saveSystem;
        private Action<SaveSlot, SaveData> _onChosen;
        private Action _onClosed;

        /// <summary>面板是否開啟中。</summary>
        public bool IsOpen { get; private set; }

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            UIVisibility.SetVisible(_group, false);
            if (autoCard.button != null) autoCard.button.onClick.AddListener(() => Choose(SaveSlot.Auto));
            if (manualCard.button != null) manualCard.button.onClick.AddListener(() => Choose(SaveSlot.Manual));
            if (backButton != null) backButton.onClick.AddListener(Close);
            CoreServices.Register(this);
        }

        private void Start()
        {
            CoreServices.WhenReady(() =>
            {
                if (this == null || !CoreServices.TryGet(out _saveSystem)) return;
                _saveSystem.Saved += HandleSaved;
            });
        }

        private void OnDestroy()
        {
            if (_saveSystem != null) _saveSystem.Saved -= HandleSaved;
            CoreServices.Unregister(this);
        }

        /// <summary>
        /// 開啟面板。玩家選了有效槽位時呼叫 <paramref name="onChosen"/>（面板會先關閉）；按返回時呼叫 <paramref name="onClosed"/>。
        /// </summary>
        public void Open(Action<SaveSlot, SaveData> onChosen, Action onClosed = null)
        {
            _onChosen = onChosen;
            _onClosed = onClosed;
            IsOpen = true;
            Refresh();
            UIVisibility.SetVisible(_group, true);
            transform.SetAsLastSibling();
            UIVisibility.Select(backButton);
        }

        /// <summary>關閉面板並呼叫關閉回呼（返回按鈕或 ESC）。</summary>
        public void Close()
        {
            if (!IsOpen) return;
            Action callback = _onClosed;
            Hide();
            callback?.Invoke();
        }

        /// <summary>直接隱藏，不呼叫回呼（離開暫停等情況清場用）。</summary>
        public void Hide()
        {
            IsOpen = false;
            _onChosen = null;
            _onClosed = null;
            UIVisibility.SetVisible(_group, false);
        }

        /// <summary>重新讀取兩個槽位並更新卡片。</summary>
        public void Refresh()
        {
            RefreshCard(autoCard, SaveSlot.Auto);
            RefreshCard(manualCard, SaveSlot.Manual);
        }

        private void RefreshCard(SlotCard card, SaveSlot slot)
        {
            if (card == null || card.detailText == null) return;
            if (_saveSystem == null && !CoreServices.TryGet(out _saveSystem))
            {
                card.detailText.text = emptyText;
                if (card.button != null) card.button.interactable = false;
                return;
            }

            SaveReadResult result = _saveSystem.Read(slot);
            bool ok = result.IsOk;
            switch (result.Status)
            {
                case SaveReadStatus.Ok:
                    card.detailText.text = string.Format(cardFormat, result.Data.sceneDisplayName, result.Data.displayTimestamp, result.Data.playerHp);
                    break;
                case SaveReadStatus.Missing:
                    card.detailText.text = emptyText;
                    break;
                default:
                    card.detailText.text = corruptText;
                    break;
            }
            if (card.button != null) card.button.interactable = ok;
        }

        private void Choose(SaveSlot slot)
        {
            if (!IsOpen || _saveSystem == null) return;
            SaveReadResult result = _saveSystem.Read(slot);
            if (!result.IsOk)
            {
                Refresh();
                return;
            }
            Action<SaveSlot, SaveData> callback = _onChosen;
            Hide();
            callback?.Invoke(slot, result.Data);
        }

        private void HandleSaved(SaveSlot slot)
        {
            if (IsOpen) Refresh();
        }
    }
}
