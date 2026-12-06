using EdenFall.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace EdenFall.UI
{
    /// <summary>
    /// 按鈕音效（掛在 uGUI Button 上）：點擊播 click 音；滑鼠移入或鍵盤方向鍵選到時播 hover 音。
    /// 選單開啟時程式自動選取第一個按鈕不出聲；按鈕不可互動時不出聲。欄位留空則不出聲。
    /// </summary>
    [RequireComponent(typeof(UnityEngine.UI.Button))]
    [DisallowMultipleComponent]
    public sealed class UiButtonSfx : MonoBehaviour, IPointerEnterHandler, ISelectHandler
    {
        [SerializeField, Tooltip("按下按鈕時。")]
        private SoundCue clickCue;

        [SerializeField, Tooltip("滑鼠移入或用鍵盤方向鍵選到時。")]
        private SoundCue hoverCue;

        private UnityEngine.UI.Button _button;

        private void Awake()
        {
            _button = GetComponent<UnityEngine.UI.Button>();
        }

        private void OnEnable()
        {
            _button.onClick.AddListener(HandleClick);
        }

        private void OnDisable()
        {
            _button.onClick.RemoveListener(HandleClick);
        }

        /// <summary>滑鼠移入。</summary>
        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_button.IsInteractable()) Play(hoverCue);
        }

        /// <summary>被選取：只有鍵盤方向鍵導覽（AxisEventData）才出聲，避免開選單時的自動選取與滑鼠點擊重複出聲。</summary>
        public void OnSelect(BaseEventData eventData)
        {
            if (eventData is AxisEventData && _button.IsInteractable()) Play(hoverCue);
        }

        private void HandleClick() => Play(clickCue);

        private static void Play(SoundCue cue)
        {
            if (cue != null) cue.Play();
        }
    }
}
