using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 以音效呈現的 <see cref="CombatCue"/>：可直接塞進既有的提示欄位（例如 <see cref="HitboxCueDriver"/>、
    /// <see cref="PlayerCombatFeedback"/>），開始顯示或一次性觸發時各播一次 <see cref="SoundCue"/>。
    /// </summary>
    public sealed class AudioCue : CombatCue
    {
        [SerializeField, Tooltip("開始持續顯示（Play）時播一次，例如判定框開啟。留空則不出聲。")]
        private SoundCue playCue;

        [SerializeField, Tooltip("一次性提示（Trigger）時播一次，例如彈反成功。留空則不出聲。")]
        private SoundCue triggerCue;

        [SerializeField, Tooltip("勾選：以本物件位置播放（僅 SoundCue 的 2D／3D 比例大於 0 時有差別）。")]
        private bool useWorldPosition;

        /// <inheritdoc />
        public override void Trigger() => PlayCue(triggerCue);

        /// <inheritdoc />
        protected override void OnPlay() => PlayCue(playCue);

        private void PlayCue(SoundCue cue)
        {
            if (cue == null) return;
            if (useWorldPosition) cue.Play(transform.position);
            else cue.Play();
        }
    }
}
