using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace EdenFall.Core
{
    /// <summary>
    /// 音訊總管（Bootstrap 常駐）：持有全遊戲唯一的 <see cref="AudioListener"/> 並跟隨目前啟用的主相機，
    /// 以對數換算控制 AudioMixer 三組音量，播放跨場景 BGM（進出戰鬥不中斷）。
    /// </summary>
    [RequireComponent(typeof(AudioListener))]
    public sealed class AudioManager : MonoBehaviour
    {
        [SerializeField, Tooltip("專案主 AudioMixer（Assets/Settings/MainAudioMixer）。")]
        private AudioMixer mixer;

        [SerializeField, Tooltip("主音量暴露參數名。")]
        private string masterParameter = "MasterVolume";

        [SerializeField, Tooltip("BGM 音量暴露參數名。")]
        private string bgmParameter = "BGMVolume";

        [SerializeField, Tooltip("SFX 音量暴露參數名。")]
        private string sfxParameter = "SFXVolume";

        [SerializeField, Tooltip("播放 BGM 的 AudioSource（2D、Loop，Output 指向 BGM 群組）。")]
        private AudioSource bgmSource;

        private AudioListener _listener;

        private void Awake()
        {
            _listener = GetComponent<AudioListener>();
            CoreServices.Register(this);
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void Start()
        {
            DisableStrayListeners();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            CoreServices.Unregister(this);
        }

        private void LateUpdate()
        {
            // Camera.main 會回傳目前啟用中、Tag 為 MainCamera 的相機（探索或戰鬥相機）。
            Camera active = Camera.main;
            if (active != null)
            {
                transform.SetPositionAndRotation(active.transform.position, active.transform.rotation);
            }
        }

        /// <summary>
        /// 設定音量（0～1 線性）。注意：AudioMixer 在 Awake 內設定無效，需於 Start 之後呼叫。
        /// </summary>
        public void SetVolume(AudioChannel channel, float linear)
        {
            if (mixer == null) return;
            mixer.SetFloat(ParameterFor(channel), VolumeMath.LinearToDecibels(linear));
        }

        /// <summary>播放 BGM；與目前相同則不重播，null 則維持目前 BGM。</summary>
        public void PlayBgm(AudioClip clip)
        {
            if (bgmSource == null || clip == null) return;
            if (bgmSource.clip == clip && bgmSource.isPlaying) return;
            bgmSource.clip = clip;
            bgmSource.loop = true;
            bgmSource.Play();
        }

        /// <summary>停止 BGM（返回標題等）。</summary>
        public void StopBgm()
        {
            if (bgmSource != null) bgmSource.Stop();
        }

        private string ParameterFor(AudioChannel channel)
        {
            switch (channel)
            {
                case AudioChannel.Bgm: return bgmParameter;
                case AudioChannel.Sfx: return sfxParameter;
                default: return masterParameter;
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            DisableStrayListeners();
        }

        // 規範：AudioListener 只能在這裡。其他場景誤放的一律停用並警告，避免雙 Listener。
        private void DisableStrayListeners()
        {
            AudioListener[] listeners = FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude);
            foreach (AudioListener listener in listeners)
            {
                if (listener == _listener) continue;
                Debug.LogWarning($"[AudioManager] 場景 {listener.gameObject.scene.name} 的 {listener.name} 有多餘 AudioListener，已停用。請從該場景移除。", listener);
                listener.enabled = false;
            }
        }
    }
}
