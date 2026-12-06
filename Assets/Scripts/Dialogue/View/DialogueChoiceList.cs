using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace EdenFall.Dialogue
{
    /// <summary>
    /// 對話選項清單：以場景中的範本按鈕產生選項（數量不設上限），支援滑鼠點擊與鍵盤上下選擇＋確認。
    /// 選項剛出現的短時間內忽略點擊，避免推進台詞的同一次按鍵直接選中。
    /// </summary>
    public sealed class DialogueChoiceList : MonoBehaviour
    {
        [SerializeField, Tooltip("選項按鈕的父物件（建議掛 VerticalLayoutGroup）。")]
        private RectTransform container;

        [SerializeField, Tooltip("選項按鈕範本（場景中保持停用，執行時複製）。子物件需有 TMP_Text 當選項文字。")]
        private Button buttonTemplate;

        [SerializeField, Tooltip("選項出現後忽略點擊的秒數（unscaled）。")]
        private float inputGuardSeconds = 0.15f;

        [SerializeField, Tooltip("在選項文字前加上編號（1. 2. 3.）。")]
        private bool showNumbers = true;

        [SerializeField, Tooltip("不可選選項的文字顏色。")]
        private Color unavailableTextColor = new Color(1f, 1f, 1f, 0.35f);

        private readonly List<Button> _spawned = new List<Button>();
        private Action<int> _onChosen;
        private float _guardUntil;

        /// <summary>是否正在顯示選項。</summary>
        public bool IsShowing => _spawned.Count > 0;

        private void Awake()
        {
            if (buttonTemplate != null) buttonTemplate.gameObject.SetActive(false);
            if (container != null) container.gameObject.SetActive(false);
        }

        /// <summary>顯示選項並選取第一個可選項（鍵盤操作用）。</summary>
        public void Show(IReadOnlyList<DialogueChoiceOption> options, Action<int> onChosen)
        {
            Hide();
            if (container == null || buttonTemplate == null || options == null) return;

            _onChosen = onChosen;
            _guardUntil = Time.unscaledTime + inputGuardSeconds;
            container.gameObject.SetActive(true);

            Button firstAvailable = null;
            for (int i = 0; i < options.Count; i++)
            {
                DialogueChoiceOption option = options[i];
                Button button = Instantiate(buttonTemplate, container);
                button.name = $"Choice_{i}";
                button.gameObject.SetActive(true);
                button.interactable = option.Available;

                TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
                if (label != null)
                {
                    label.text = showNumbers ? $"{i + 1}. {option.Text}" : option.Text;
                    if (!option.Available) label.color = unavailableTextColor;
                }

                int index = i;
                button.onClick.AddListener(() => HandleClick(index));
                _spawned.Add(button);
                if (firstAvailable == null && option.Available) firstAvailable = button;
            }

            if (firstAvailable != null && EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(firstAvailable.gameObject);
            }
        }

        /// <summary>收起並銷毀所有選項按鈕。</summary>
        public void Hide()
        {
            _onChosen = null;
            foreach (Button button in _spawned)
            {
                if (button == null) continue;
                if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == button.gameObject)
                {
                    EventSystem.current.SetSelectedGameObject(null);
                }
                Destroy(button.gameObject);
            }
            _spawned.Clear();
            if (container != null) container.gameObject.SetActive(false);
        }

        private void HandleClick(int index)
        {
            if (Time.unscaledTime < _guardUntil) return;
            Action<int> callback = _onChosen;
            callback?.Invoke(index);
        }
    }
}
