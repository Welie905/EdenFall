using System.Collections;
using EdenFall.Core;
using TMPro;
using UnityEngine;

namespace EdenFall.UI
{
    /// <summary>
    /// 戰敗過場（常駐 Canvas）：顯示「戰敗重整中，正在還原至戰前狀態」約 1.2 秒後收起，
    /// 實作 <see cref="IDefeatOverlay"/> 供 SceneFlowController 在敗北結算前播放。使用 unscaled 時間。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class DefeatOverlay : MonoBehaviour, IDefeatOverlay
    {
        [SerializeField, Tooltip("訊息文字。")]
        private TMP_Text messageText;

        [SerializeField, Tooltip("顯示的訊息。")]
        private string message = "戰敗重整中，正在還原至戰前狀態……";

        [SerializeField, Tooltip("顯示秒數（規格 1～1.5 秒）。")]
        private float holdDuration = 1.2f;

        [SerializeField, Tooltip("淡入淡出秒數。")]
        private float fadeDuration = 0.2f;

        private CanvasGroup _group;

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            UIVisibility.SetVisible(_group, false);
            CoreServices.Register<IDefeatOverlay>(this);
        }

        private void OnDestroy()
        {
            CoreServices.Unregister<IDefeatOverlay>(this);
        }

        /// <inheritdoc />
        public IEnumerator Play()
        {
            if (messageText != null) messageText.text = message;
            _group.blocksRaycasts = true;
            yield return Fade(0f, 1f);
            float elapsed = 0f;
            while (elapsed < holdDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            yield return Fade(1f, 0f);
            UIVisibility.SetVisible(_group, false);
        }

        private IEnumerator Fade(float from, float to)
        {
            float elapsed = 0f;
            while (elapsed < fadeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                _group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / fadeDuration));
                yield return null;
            }
            _group.alpha = to;
        }
    }
}
