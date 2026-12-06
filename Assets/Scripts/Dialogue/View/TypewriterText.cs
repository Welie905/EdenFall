using TMPro;
using UnityEngine;

namespace EdenFall.Dialogue
{
    /// <summary>
    /// 逐字顯示效果：以 TMP 的 maxVisibleCharacters 控制可見字數（支援富文字標籤）。
    /// 使用 unscaled 時間，不受暫停或慢動作影響。
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public sealed class TypewriterText : MonoBehaviour
    {
        [SerializeField, Tooltip("每秒顯示的字數；0 以下代表整句立即顯示。")]
        private float charactersPerSecond = 40f;

        private TMP_Text _text;
        private float _visible;
        private int _total;
        private bool _revealing;

        /// <summary>是否仍在逐字顯示中。</summary>
        public bool IsRevealing => _revealing;

        private void Awake()
        {
            _text = GetComponent<TMP_Text>();
        }

        /// <summary>設定文字並從第一個字開始逐字顯示。</summary>
        public void Play(string content)
        {
            if (_text == null) _text = GetComponent<TMP_Text>();
            _text.text = content ?? string.Empty;
            _text.ForceMeshUpdate();
            _total = _text.textInfo.characterCount;
            _visible = 0f;
            _revealing = charactersPerSecond > 0f && _total > 0;
            _text.maxVisibleCharacters = _revealing ? 0 : int.MaxValue;
        }

        /// <summary>立即顯示整句。</summary>
        public void Complete()
        {
            _revealing = false;
            if (_text != null) _text.maxVisibleCharacters = int.MaxValue;
        }

        private void Update()
        {
            if (!_revealing) return;
            _visible += charactersPerSecond * Time.unscaledDeltaTime;
            int count = Mathf.Min(Mathf.FloorToInt(_visible), _total);
            _text.maxVisibleCharacters = count;
            if (count >= _total) Complete();
        }
    }
}
