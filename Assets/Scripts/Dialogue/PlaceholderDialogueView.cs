using EdenFall.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EdenFall.Dialogue
{
    /// <summary>
    /// 暫代對話框畫面（屬 Dialogue 模組自有，不放在 UI 模組）：說話者名稱、台詞、立繪槽與「繼續」提示。
    /// 立繪為空時顯示內建佔位底圖；連佔位圖都沒有時以純色方塊代替，確保美術進場前就能驗證立繪顯示與切換。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class PlaceholderDialogueView : MonoBehaviour
    {
        [SerializeField, Tooltip("說話者名稱文字。")]
        private TMP_Text speakerText;

        [SerializeField, Tooltip("台詞文字。")]
        private TMP_Text lineText;

        [SerializeField, Tooltip("立繪 Image。")]
        private Image portraitImage;

        [SerializeField, Tooltip("立繪為空時使用的佔位底圖（可空：改用純色方塊）。")]
        private Sprite placeholderPortrait;

        [SerializeField, Tooltip("沒有佔位底圖時，立繪槽的純色。")]
        private Color placeholderColor = new Color(0.55f, 0.6f, 0.7f, 1f);

        [SerializeField, Tooltip("角落的操作提示文字。")]
        private TMP_Text continueHint;

        [SerializeField, Tooltip("操作提示內容。")]
        private string continueHintText = "Space / Enter / 左鍵 繼續";

        private CanvasGroup _group;

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            SetVisible(false);
        }

        /// <summary>顯示或隱藏對話框。</summary>
        public void SetVisible(bool visible)
        {
            if (_group == null) _group = GetComponent<CanvasGroup>();
            _group.alpha = visible ? 1f : 0f;
            _group.interactable = false;
            _group.blocksRaycasts = visible;
            if (visible && continueHint != null) continueHint.text = continueHintText;
        }

        /// <summary>顯示一句台詞（含說話者與立繪）。</summary>
        public void ShowLine(DialogueLine line)
        {
            SpeakerData speaker = line != null ? line.speaker : null;
            string speakerName = speaker != null ? speaker.displayName : string.Empty;
            if (speakerText != null)
            {
                speakerText.text = speakerName;
                speakerText.gameObject.SetActive(!string.IsNullOrEmpty(speakerName));
            }
            if (lineText != null) lineText.text = line != null ? line.text : string.Empty;
            ShowPortrait(speaker);
        }

        private void ShowPortrait(SpeakerData speaker)
        {
            if (portraitImage == null) return;
            Sprite sprite = speaker != null && speaker.portrait != null ? speaker.portrait : placeholderPortrait;
            portraitImage.sprite = sprite;
            portraitImage.color = sprite != null ? Color.white : placeholderColor;
            portraitImage.preserveAspect = true;
            // 沒有說話者（旁白）時隱藏立繪槽。
            portraitImage.gameObject.SetActive(speaker != null && !string.IsNullOrEmpty(speaker.displayName));
        }
    }
}
