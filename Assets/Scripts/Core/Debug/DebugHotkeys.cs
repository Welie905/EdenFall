using UnityEngine;
#if UNITY_EDITOR || DEBUG
using UnityEngine.InputSystem;
#endif

namespace EdenFall.Core
{
    /// <summary>
    /// 開發用熱鍵（Bootstrap 常駐）。邏輯只在 Editor／Development Build 編譯，發行版此元件不做任何事。
    /// F9：探索中載入 Spike 戰場／戰鬥中撤退返回；F7／F8：主音量 -10%／+10%（寫入 settings.json）；
    /// F6：取得全部隱藏房裝備（滿裝 +3/+3，Boss 平衡驗證用）。
    /// </summary>
    public sealed class DebugHotkeys : MonoBehaviour
    {
        [SerializeField, Tooltip("F9 載入的 Spike 戰場場景名。可不在 Build Settings（只在 Editor 可載入，Development Build 會載入失敗）。")]
        private string spikeBattleScene = "Battle_Test";

        [SerializeField, Tooltip("F7／F8 每次調整的主音量幅度（0～1）。")]
        private float volumeStep = 0.1f;

#if UNITY_EDITOR || DEBUG
        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || !CoreServices.IsReady) return;

            if (keyboard.f9Key.wasPressedThisFrame) ToggleSpikeBattle();
            if (keyboard.f7Key.wasPressedThisFrame) StepMasterVolume(-volumeStep);
            if (keyboard.f8Key.wasPressedThisFrame) StepMasterVolume(volumeStep);
            if (keyboard.f6Key.wasPressedThisFrame && CoreServices.TryGet(out PlayerStats stats)) stats.DebugCollectAllEquipment();
        }

        private void ToggleSpikeBattle()
        {
            if (!CoreServices.TryGet(out SceneFlowController flow) || !CoreServices.TryGet(out GameStateManager state)) return;

            if (state.CurrentState == GameState.Exploration)
            {
                flow.EnterBattle(new BattleContext { BattleSceneName = spikeBattleScene });
            }
            else if (state.CurrentState == GameState.Combat)
            {
                flow.ExitBattle(BattleOutcome.Retreat);
            }
        }

        private static void StepMasterVolume(float delta)
        {
            if (!CoreServices.TryGet(out SettingsManager settings)) return;
            float next = Mathf.Clamp01(settings.GetVolume(AudioChannel.Master) + delta);
            settings.SetVolume(AudioChannel.Master, next);
            Debug.Log($"[DebugHotkeys] 主音量 = {next:P0}");
        }
#endif
    }
}
