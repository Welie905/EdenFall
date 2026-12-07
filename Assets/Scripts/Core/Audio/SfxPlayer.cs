using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace EdenFall.Core
{
    /// <summary>
    /// 音效播放器（Bootstrap 常駐，放在場景根層，不要放在 AudioManager 底下）：
    /// 預建一組 AudioSource 聲道重複使用，全部輸出到 SFX Mixer 群組；聲道滿時搶最早開始的那個。
    /// SoundCue 設了最長播放秒數時，依音檔播放位置淡出並停止（暫停時音檔位置不前進，截短也跟著停）。
    /// 以 <see cref="ISfxPlayer"/> 註冊到 <see cref="CoreServices"/>，各模組透過 <see cref="SoundCue.Play()"/> 使用。
    /// </summary>
    public sealed class SfxPlayer : MonoBehaviour, ISfxPlayer
    {
        [SerializeField, Tooltip("音效輸出群組（MainAudioMixer 的 SFX）；設定頁 SFX 音量透過它生效。")]
        private AudioMixerGroup sfxGroup;

        [SerializeField, Min(1), Tooltip("同時可播放的音效數量（聲道數）。")]
        private int voiceCount = 12;

        private AudioSource[] _voices;
        private float[] _voiceStartTimes;
        private bool[] _voiceBusy;
        private VoiceEnvelope[] _envelopes;
        private readonly Dictionary<SoundCue, CueState> _cueStates = new Dictionary<SoundCue, CueState>();

        private struct VoiceEnvelope
        {
            public float BaseVolume;
            public float MaxDuration;
            public float FadeOutDuration;
        }

        private struct CueState
        {
            public float LastPlayTime;
            public int LastClipIndex;
        }

        private void Awake()
        {
            _voices = new AudioSource[voiceCount];
            _voiceStartTimes = new float[voiceCount];
            _voiceBusy = new bool[voiceCount];
            _envelopes = new VoiceEnvelope[voiceCount];
            for (int i = 0; i < voiceCount; i++)
            {
                var voice = new GameObject($"SfxVoice_{i:00}");
                voice.transform.SetParent(transform, false);
                AudioSource source = voice.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.outputAudioMixerGroup = sfxGroup;
                _voices[i] = source;
            }

#if UNITY_EDITOR || DEBUG
            if (sfxGroup == null) Debug.LogWarning("[SfxPlayer] 未指定 SFX Mixer 群組，設定頁的音效音量將不會影響音效。", this);
#endif
            CoreServices.Register<ISfxPlayer>(this);
        }

        private void OnDestroy()
        {
            CoreServices.Unregister<ISfxPlayer>(this);
        }

        private void Update()
        {
            for (int i = 0; i < _voices.Length; i++)
            {
                VoiceEnvelope envelope = _envelopes[i];
                if (envelope.MaxDuration <= 0f) continue;
                AudioSource source = _voices[i];
                if (!source.isPlaying) continue;

                float clipTime = source.time;
                if (SoundCueRules.ShouldCutOff(clipTime, envelope.MaxDuration))
                {
                    source.Stop();
                    continue;
                }
                source.volume = envelope.BaseVolume *
                                SoundCueRules.EnvelopeGain(clipTime, envelope.MaxDuration, envelope.FadeOutDuration);
            }
        }

        /// <inheritdoc />
        public void Play(SoundCue cue, Vector3? position)
        {
            if (cue == null) return;
            AudioClip[] clips = cue.Clips;
            if (clips == null || clips.Length == 0) return;

            float now = Time.unscaledTime;
            CueState state = _cueStates.TryGetValue(cue, out CueState found)
                ? found
                : new CueState { LastPlayTime = float.NegativeInfinity, LastClipIndex = -1 };
            if (SoundCueRules.IsThrottled(now, state.LastPlayTime, cue.MinInterval)) return;

            int clipIndex = SoundCueRules.PickClipIndex(clips.Length, state.LastClipIndex, Random.value);
            AudioClip clip = clips[clipIndex];
            if (clip == null) return;

            for (int i = 0; i < _voices.Length; i++) _voiceBusy[i] = _voices[i].isPlaying;
            int voiceIndex = SoundCueRules.PickVoice(_voiceBusy, _voiceStartTimes);
            AudioSource source = _voices[voiceIndex];

            source.Stop();
            source.clip = clip;
            source.volume = cue.Volume;
            source.pitch = SoundCueRules.PickPitch(cue.PitchMin, cue.PitchMax, Random.value);
            source.spatialBlend = cue.SpatialBlend;
            if (position.HasValue) source.transform.position = position.Value;
            source.Play();

            _envelopes[voiceIndex] = new VoiceEnvelope
            {
                BaseVolume = cue.Volume,
                MaxDuration = cue.MaxDuration,
                FadeOutDuration = cue.FadeOutDuration
            };
            _voiceStartTimes[voiceIndex] = now;
            _cueStates[cue] = new CueState { LastPlayTime = now, LastClipIndex = clipIndex };
        }
    }
}
