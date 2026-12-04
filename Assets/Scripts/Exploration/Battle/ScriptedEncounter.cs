using System.Collections.Generic;
using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Exploration
{
    /// <summary>
    /// 掛在劇情 NPC：訂閱 <see cref="IDialogueService.DialogueEnded"/>，當本 NPC 發起的對話以指定結果代碼結束、
    /// 且條件成立時組裝強制戰 <see cref="BattleContext"/>（例：SC004 交出出境簽證後組長攔下單挑）。
    /// 對話模組本身不發起戰鬥。條件以「未持有出境簽證且組長未擊敗」設定，即可在戰敗後重新對話再觸發。
    /// </summary>
    public sealed class ScriptedEncounter : MonoBehaviour
    {
        [SerializeField, Tooltip("只接受此互動元件發起的對話；留空則接受任何發起者。")]
        private DialogueInteractable dialogueSource;

        [SerializeField, Tooltip("觸發開戰的對話結果代碼（DialogueData.ResultCode）。")]
        private string triggerResultCode = "StartLeaderBattle";

        [SerializeField, Tooltip("開戰條件（全部成立才開戰）。")]
        private List<StateCondition> conditions = new List<StateCondition>();

        [SerializeField, Tooltip("編隊設定。")]
        private BattleEncounterProfile profile;

        [SerializeField, Tooltip("不可撤退（強制戰）。")]
        private bool isForced = true;

        [SerializeField, Tooltip("最終戰（勝利後進 Ending，Phase 3）。")]
        private bool isFinalBattle;

        [SerializeField, Tooltip("勝利後設定的 StoryFlags 鍵（例：RebelLeaderDefeated）。")]
        private string victoryStoryFlag = StoryFlagKeys.RebelLeaderDefeated;

        [SerializeField, Tooltip("敗北還原安全點的 SpawnPoint ID（強制戰必填，需在對話觸發範圍外）。")]
        private string defeatSafeSpawnPointId = string.Empty;

        private IDialogueService _dialogue;

        private void Start()
        {
            CoreServices.WhenReady(Bind);
        }

        private void OnDestroy()
        {
            if (_dialogue != null) _dialogue.DialogueEnded -= HandleDialogueEnded;
        }

        private void Bind()
        {
            if (this == null) return;
            if (CoreServices.TryGet(out _dialogue)) _dialogue.DialogueEnded += HandleDialogueEnded;
        }

        private void HandleDialogueEnded(DialogueResult result)
        {
            if (!result.Completed || result.ResultCode != triggerResultCode) return;
            if (dialogueSource != null && result.Initiator != dialogueSource) return;
            if (!StateConditionEvaluator.AllMet(conditions)) return;
            EncounterRequests.RequestScriptedEncounter(profile, isForced, isFinalBattle, victoryStoryFlag, defeatSafeSpawnPointId);
        }
    }
}
