using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 紅光預警統一驅動（docs/02 §3-3）：任何敵人（精英、Boss）出紅光招前呼叫 <see cref="Begin"/>，
    /// 預警期間驅動提示閃爍（進度越高閃越快、滿了常亮）並播放預警音效；出招或被打斷時呼叫 <see cref="End"/>。
    /// 外觀由 <see cref="CombatCue"/> 決定：目前用色塊佔位（<see cref="BlockCue"/> Blink），正式特效上線後換掉 Cue 即可，AI 不需改。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TelegraphController : MonoBehaviour
    {
        [SerializeField, Tooltip("預警期間顯示的提示（可多個，例如頭頂紅色色塊＋身體染色）。")]
        private CombatCue[] cues = new CombatCue[0];

        [SerializeField, Tooltip("預警音效播放器（可留空）。")]
        private AudioSource audioSource;

        [SerializeField, Tooltip("預警音效（可留空）。")]
        private AudioClip warningClip;

        [SerializeField, Tooltip("出招後提示多停留的秒數（讓判定期間仍看得到紅光）。")]
        private float lingerAfterEnd = 0f;

        private float _duration;
        private float _elapsed;
        private float _lingerLeft;

        /// <summary>是否預警中。</summary>
        public bool IsActive { get; private set; }

        /// <summary>預警進度（0～1）。</summary>
        public float Progress01 => _duration <= 0f ? 1f : Mathf.Clamp01(_elapsed / _duration);

        /// <summary>開始紅光預警（<paramref name="duration"/> 秒後進度滿；不會自動結束，需呼叫 <see cref="End"/>）。</summary>
        public void Begin(float duration)
        {
            _duration = Mathf.Max(0f, duration);
            _elapsed = 0f;
            _lingerLeft = 0f;
            IsActive = true;
            foreach (CombatCue cue in cues)
            {
                if (cue == null) continue;
                cue.Stop();
                cue.Play();
                cue.SetProgress(0f);
            }
            if (audioSource != null && warningClip != null) audioSource.PlayOneShot(warningClip);
        }

        /// <summary>結束預警（出招或被打斷）；<paramref name="immediate"/> 為 true 時不停留。</summary>
        public void End(bool immediate = false)
        {
            if (!IsActive && _lingerLeft <= 0f) return;
            IsActive = false;
            _lingerLeft = immediate ? 0f : lingerAfterEnd;
            if (_lingerLeft <= 0f) StopCues();
        }

        private void Update()
        {
            if (IsActive)
            {
                _elapsed += Time.deltaTime;
                float progress = Progress01;
                foreach (CombatCue cue in cues)
                {
                    if (cue != null) cue.SetProgress(progress);
                }
                return;
            }

            if (_lingerLeft <= 0f) return;
            _lingerLeft -= Time.deltaTime;
            if (_lingerLeft <= 0f) StopCues();
        }

        private void OnDisable()
        {
            IsActive = false;
            _lingerLeft = 0f;
            StopCues();
        }

        private void StopCues()
        {
            foreach (CombatCue cue in cues)
            {
                if (cue != null) cue.Stop();
            }
        }
    }
}
