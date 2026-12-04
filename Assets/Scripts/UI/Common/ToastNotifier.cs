using System.Collections;
using TMPro;
using UnityEngine;

namespace EdenFall.UI
{
    /// <summary>
    /// 短暫提示訊息（例：「存檔成功」）。使用 unscaled 時間，暫停中也會顯示與消失；新訊息會取代舊訊息。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class ToastNotifier : MonoBehaviour
    {
        [SerializeField, Tooltip("顯示訊息的文字元件。")]
        private TMP_Text messageText;

        [SerializeField, Tooltip("預設顯示秒數。")]
        private float defaultDuration = 2f;

        [SerializeField, Tooltip("淡出秒數。")]
        private float fadeDuration = 0.3f;

        private CanvasGroup _group;
        private Coroutine _routine;

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;
        }

        /// <summary>顯示訊息；<paramref name="duration"/> 小於等於 0 時使用預設秒數。</summary>
        public void Show(string message, float duration = 0f)
        {
            if (messageText != null) messageText.text = message;
            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(ShowRoutine(duration > 0f ? duration : defaultDuration));
        }

        private IEnumerator ShowRoutine(float duration)
        {
            _group.alpha = 1f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            elapsed = 0f;
            while (elapsed < fadeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                _group.alpha = 1f - Mathf.Clamp01(elapsed / fadeDuration);
                yield return null;
            }
            _group.alpha = 0f;
            _routine = null;
        }
    }
}
