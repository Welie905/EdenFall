using System;
using System.Collections.Generic;
using EdenFall.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EdenFall.Dialogue
{
    /// <summary>
    /// Phase 4 標準對話框（屬 Dialogue 模組自有）：說話者名稱、逐字台詞、立繪槽、操作提示與選項清單。
    /// 立繪為空時顯示內建佔位底圖；連佔位圖都沒有時以純色方塊代替。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class DialogueBoxView : DialogueViewBase
    {
        [SerializeField, Tooltip("說話者名稱文字。")]
        private TMP_Text speakerText;

        [SerializeField, Tooltip("台詞文字。")]
        private TMP_Text lineText;

        [SerializeField, Tooltip("台詞的逐字顯示元件（掛在台詞文字上；可空：整句立即顯示）。")]
        private TypewriterText typewriter;

        [SerializeField, Tooltip("立繪 Image。")]
        private Image portraitImage;

        [SerializeField, Tooltip("立繪為空時使用的佔位底圖（可空：改用純色方塊）。")]
        private Sprite placeholderPortrait;

        [SerializeField, Tooltip("沒有佔位底圖時，立繪槽的純色。")]
        private Color placeholderColor = new Color(0.55f, 0.6f, 0.7f, 1f);

        [SerializeField, Tooltip("角落的操作提示文字。")]
        private TMP_Text hintText;

        [SerializeField, Tooltip("一般台詞的操作提示。")]
        private string continueHintText = "Space / Enter / 左鍵 繼續";

        [SerializeField, Tooltip("出現選項時的操作提示。")]
        private string choiceHintText = "↑↓ 選擇　Enter / 左鍵 確認";

        [SerializeField, Tooltip("選項清單。")]
        private DialogueChoiceList choiceList;

        private CanvasGroup _group;

        /// <inheritdoc />
        public override bool IsRevealing => typewriter != null && typewriter.IsRevealing;

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            SetVisible(false);
        }

        /// <inheritdoc />
        public override void SetVisible(bool visible)
        {
            if (_group == null) _group = GetComponent<CanvasGroup>();
            _group.alpha = visible ? 1f : 0f;
            _group.interactable = visible;
            _group.blocksRaycasts = visible;
            if (!visible) HideChoices();
        }

        /// <inheritdoc />
        public override void ShowLine(DialogueLine line)
        {
            HideChoices();
            SpeakerData speaker = line != null ? line.speaker : null;
            string speakerName = speaker != null ? speaker.displayName : string.Empty;
            if (speakerText != null)
            {
                speakerText.text = speakerName;
                speakerText.gameObject.SetActive(!string.IsNullOrEmpty(speakerName));
            }

            string content = line != null ? line.text : string.Empty;
            if (typewriter != null) typewriter.Play(content);
            else if (lineText != null) lineText.text = content;

            ShowPortrait(speaker);
            SetHint(continueHintText);
        }

        /// <inheritdoc />
        public override void CompleteReveal()
        {
            if (typewriter != null) typewriter.Complete();
        }

        /// <inheritdoc />
        public override void ShowChoices(IReadOnlyList<DialogueChoiceOption> options, Action<int> onChosen)
        {
            if (choiceList != null) choiceList.Show(options, onChosen);
            SetHint(choiceHintText);
        }

        /// <inheritdoc />
        public override void HideChoices()
        {
            if (choiceList != null) choiceList.Hide();
        }

        private void SetHint(string text)
        {
            if (hintText != null) hintText.text = text;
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
