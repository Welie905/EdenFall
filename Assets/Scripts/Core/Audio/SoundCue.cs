using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>
    /// 一個音效事件的設定資產（例如 SFX_Parry_Perfect）：可放多個音檔隨機輪替，並調整音量、音高範圍、最短重播間隔與 2D／3D 比例。
    /// 呼叫 <see cref="Play()"/> 即可播放；音檔欄位留空或 Bootstrap 沒有 <see cref="SfxPlayer"/> 時安靜略過。
    /// </summary>
    [CreateAssetMenu(menuName = "EdenFall/Audio/Sound Cue", fileName = "SFX_New")]
    public sealed class SoundCue : ScriptableObject
    {
        [SerializeField, Tooltip("候選音檔；多於一個時每次隨機挑選，且不會連續播同一個。")]
        private AudioClip[] clips = new AudioClip[0];

        [SerializeField, Range(0f, 1f), Tooltip("音量（0～1，之後再經 SFX Mixer 群組與設定頁音量）。")]
        private float volume = 1f;

        [SerializeField, Range(0.1f, 3f), Tooltip("音高隨機下限（1 = 原音高）。")]
        private float pitchMin = 1f;

        [SerializeField, Range(0.1f, 3f), Tooltip("音高隨機上限（與下限相同則不隨機）。")]
        private float pitchMax = 1f;

        [SerializeField, Min(0f), Tooltip("同一音效的最短重播間隔（秒）；群戰同幀多次命中時避免疊音爆音。")]
        private float minInterval = 0.05f;

        [SerializeField, Range(0f, 1f), Tooltip("0 = 2D（不分左右遠近，戰鬥與 UI 用）；1 = 完全 3D 定位。")]
        private float spatialBlend;

        [SerializeField, Min(0f), Tooltip("最長播放秒數（以音檔時間計）；0 = 播完整個音檔。用來讓音效長度對齊動作，避免動作結束了聲音還在拖。")]
        private float maxDuration;

        [SerializeField, Min(0f), Tooltip("截短時，在最長秒數之前的淡出長度（秒）；只在最長播放秒數大於 0 時有作用。")]
        private float fadeOutDuration = 0.1f;

        /// <summary>候選音檔。</summary>
        public AudioClip[] Clips => clips;
        /// <summary>音量（0～1）。</summary>
        public float Volume => volume;
        /// <summary>音高隨機下限。</summary>
        public float PitchMin => pitchMin;
        /// <summary>音高隨機上限。</summary>
        public float PitchMax => pitchMax;
        /// <summary>最短重播間隔（秒）。</summary>
        public float MinInterval => minInterval;
        /// <summary>2D／3D 比例。</summary>
        public float SpatialBlend => spatialBlend;
        /// <summary>最長播放秒數（0 = 不截短）。</summary>
        public float MaxDuration => maxDuration;
        /// <summary>截短前的淡出長度（秒）。</summary>
        public float FadeOutDuration => fadeOutDuration;

        /// <summary>播放（不指定位置）。</summary>
        public void Play()
        {
            if (CoreServices.TryGet(out ISfxPlayer player)) player.Play(this, null);
        }

        /// <summary>在世界座標 <paramref name="position"/> 播放（僅 <see cref="SpatialBlend"/> 大於 0 時位置有意義）。</summary>
        public void Play(Vector3 position)
        {
            if (CoreServices.TryGet(out ISfxPlayer player)) player.Play(this, position);
        }
    }
}
