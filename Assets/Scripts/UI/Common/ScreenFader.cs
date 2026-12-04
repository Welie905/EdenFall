using System.Collections;
using EdenFall.Core;
using UnityEngine;

namespace EdenFall.UI
{
    /// <summary>
    /// 全螢幕淡入淡出（常駐 Canvas 最上層）。實作 <see cref="IScreenFader"/> 供 SceneFlowController 使用；
    /// 使用 unscaled 時間，暫停中（timeScale = 0）也能播放。啟動時為全黑，由初始流程淡入。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class ScreenFader : MonoBehaviour, IScreenFader
    {
        [SerializeField, Tooltip("淡出（變黑）秒數。")]
        private float fadeOutDuration = 0.35f;

        [SerializeField, Tooltip("淡入（變亮）秒數。")]
        private float fadeInDuration = 0.35f;

        private CanvasGroup _group;

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            SetAlpha(1f);
            CoreServices.Register<IScreenFader>(this);
        }

        private void OnDestroy()
        {
            CoreServices.Unregister<IScreenFader>(this);
        }

        /// <inheritdoc />
        public IEnumerator FadeOut()
        {
            yield return FadeTo(1f, fadeOutDuration);
        }

        /// <inheritdoc />
        public IEnumerator FadeIn()
        {
            yield return FadeTo(0f, fadeInDuration);
        }

        private IEnumerator FadeTo(float target, float duration)
        {
            // 淡出期間就擋住點擊，避免過場中誤點 UI。
            _group.blocksRaycasts = true;
            float start = _group.alpha;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                _group.alpha = Mathf.Lerp(start, target, Mathf.Clamp01(elapsed / duration));
                yield return null;
            }
            SetAlpha(target);
        }

        private void SetAlpha(float alpha)
        {
            _group.alpha = alpha;
            _group.blocksRaycasts = alpha > 0f;
            _group.interactable = false;
        }
    }
}
