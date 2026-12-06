using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>
    /// 音效播放服務（Bootstrap 常駐的 <see cref="SfxPlayer"/> 實作並註冊到 <see cref="CoreServices"/>）。
    /// 各模組不直接呼叫本介面，改用 <see cref="SoundCue.Play()"/>。
    /// </summary>
    public interface ISfxPlayer
    {
        /// <summary>播放一次音效；<paramref name="position"/> 為 null 時不設定位置（2D 音效）。</summary>
        void Play(SoundCue cue, Vector3? position);
    }
}
