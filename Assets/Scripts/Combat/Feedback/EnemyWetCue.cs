using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 敵人【淋濕】狀態的表現：淋濕期間播放 <see cref="CombatCue"/>，進度 = 剩餘秒數比例（1 → 0）。
    /// 只讀 <see cref="EnemyCombatant"/> 的公開狀態，不影響戰鬥邏輯；正式特效上線後換掉 Cue 即可。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyWetCue : MonoBehaviour
    {
        [SerializeField, Tooltip("要顯示淋濕狀態的敵人（留空則自父物件尋找）。")]
        private EnemyCombatant combatant;

        [SerializeField, Tooltip("淋濕期間播放的提示（例如頭頂藍色色塊，Fill 樣式顯示剩餘時間）。")]
        private CombatCue cue;

        private float _shownMax;

        private void Awake()
        {
            if (combatant == null) combatant = GetComponentInParent<EnemyCombatant>();
        }

        private void LateUpdate()
        {
            if (combatant == null || cue == null) return;
            float remaining = combatant.WetRemaining;
            if (remaining <= 0f)
            {
                _shownMax = 0f;
                cue.Stop();
                return;
            }
            // 重觸發會把剩餘秒數拉回上限，以最近一次的最大值當分母。
            if (remaining > _shownMax) _shownMax = remaining;
            cue.Play();
            cue.SetProgress(remaining / _shownMax);
        }
    }
}
