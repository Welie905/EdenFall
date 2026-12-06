using System;
using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>一種震動的幅度與持續時間（Inspector 可調）。</summary>
    [Serializable]
    public struct ShakePreset
    {
        [Tooltip("最大位移（世界單位）。")]
        public float amplitude;

        [Tooltip("持續秒數。")]
        public float duration;

        /// <summary>建立震動預設。</summary>
        public ShakePreset(float amplitude, float duration)
        {
            this.amplitude = amplitude;
            this.duration = duration;
        }

        /// <summary>乘上倍率後的震動（只放大幅度）。</summary>
        public ShakePreset Scaled(float multiplier) => new ShakePreset(amplitude * multiplier, duration);
    }

    /// <summary>
    /// 依受擊結果挑選震動（純函式，供 EditMode 測試）：彈反最輕、格擋次之、受擊最重；
    /// 攻擊來自 Boss 或屬於紅光（不可格擋）招式時放大幅度。
    /// </summary>
    public static class CameraShakeRules
    {
        /// <summary>挑選震動；<see cref="HitOutcome.Ignored"/> 回傳幅度 0。</summary>
        public static ShakePreset Pick(HitOutcome outcome, bool heavySource, ShakePreset parry, ShakePreset block, ShakePreset hit, float heavyMultiplier)
        {
            ShakePreset preset;
            switch (outcome)
            {
                case HitOutcome.Parried: preset = parry; break;
                case HitOutcome.Blocked: preset = block; break;
                case HitOutcome.Hit: preset = hit; break;
                default: return new ShakePreset(0f, 0f);
            }
            return heavySource ? preset.Scaled(Mathf.Max(1f, heavyMultiplier)) : preset;
        }
    }

    /// <summary>
    /// 戰鬥鏡頭震動的觸發端（掛在 Player2D Root）：玩家彈反、格擋、受擊時，以及 Boss 進入咆哮時震動
    /// <see cref="BattleCamera2D"/>。每次觸發前讀 Core 的 <see cref="SettingsManager.ScreenShakeEnabled"/>，
    /// 設定頁關閉「螢幕震動」後立即不再震動。不改變任何戰鬥邏輯。
    /// </summary>
    [RequireComponent(typeof(CombatStateMachine))]
    [DisallowMultipleComponent]
    public sealed class CameraShakeDriver : MonoBehaviour
    {
        [SerializeField, Tooltip("戰鬥相機；留空時於 Start 自動尋找場景中的 BattleCamera2D。")]
        private BattleCamera2D battleCamera;

        [SerializeField, Tooltip("完美格擋（彈反）成功的震動。")]
        private ShakePreset parryShake = new ShakePreset(0.08f, 0.12f);

        [SerializeField, Tooltip("普通格擋擋下攻擊的震動。")]
        private ShakePreset blockShake = new ShakePreset(0.12f, 0.15f);

        [SerializeField, Tooltip("玩家受擊的震動。")]
        private ShakePreset hitShake = new ShakePreset(0.22f, 0.25f);

        [SerializeField, Tooltip("攻擊來自 Boss 或為紅光招式時的幅度倍率。")]
        private float heavyMultiplier = 1.6f;

        [SerializeField, Tooltip("Boss 進入咆哮（轉二階段）時的震動。")]
        private ShakePreset bossRoarShake = new ShakePreset(0.3f, 1.0f);

        private CombatStateMachine _machine;

        private void Awake()
        {
            _machine = GetComponent<CombatStateMachine>();
            _machine.HitResolved += HandleHitResolved;
            BattleEvents.BossPhaseChanged += HandleBossPhaseChanged;
        }

        private void Start()
        {
            if (battleCamera == null) battleCamera = FindAnyObjectByType<BattleCamera2D>();
        }

        private void OnDestroy()
        {
            if (_machine != null) _machine.HitResolved -= HandleHitResolved;
            BattleEvents.BossPhaseChanged -= HandleBossPhaseChanged;
        }

        private void HandleHitResolved(HitOutcome outcome, AttackInfo info)
        {
            bool heavySource = info.Unblockable || (info.Source is EnemyCombatant enemy && enemy.HasSuperArmor);
            Request(outcome.ToString(), CameraShakeRules.Pick(outcome, heavySource, parryShake, blockShake, hitShake, heavyMultiplier));
        }

        private void HandleBossPhaseChanged(int enemyId, BossHudPhase phase)
        {
            if (phase == BossHudPhase.Roar) Request("BossRoar", bossRoarShake);
        }

        private void Request(string reason, ShakePreset preset)
        {
            if (battleCamera == null || preset.amplitude <= 0f) return;
            bool enabledBySettings = !CoreServices.TryGet(out SettingsManager settings) || settings.ScreenShakeEnabled;
#if UNITY_EDITOR || DEBUG
            Debug.Log(enabledBySettings
                ? $"[CameraShake] {reason} 幅度 {preset.amplitude:F2} 持續 {preset.duration:F2}s"
                : $"[CameraShake] {reason} 略過（設定已關閉螢幕震動）");
#endif
            if (enabledBySettings) battleCamera.Shake(preset.amplitude, preset.duration);
        }
    }
}
