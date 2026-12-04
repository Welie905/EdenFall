using System;
using System.Collections.Generic;
using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Exploration
{
    /// <summary>
    /// 可對話的 NPC：依條件由上而下選出第一個成立的 <see cref="DialogueData"/>，交給 <see cref="IDialogueService"/> 播放。
    /// 條件查詢道具與旗標的唯一歸屬（InventoryManager、StoryFlags），不另存狀態。
    /// </summary>
    public sealed class DialogueInteractable : Interactable
    {
        /// <summary>一組「條件 → 對話」。</summary>
        [Serializable]
        public class Entry
        {
            [Tooltip("全部成立才選用此對話；空清單代表無條件（放在最後當預設）。")]
            public List<StateCondition> conditions = new List<StateCondition>();

            [Tooltip("要播放的對話。")]
            public DialogueData dialogue;
        }

        [SerializeField, Tooltip("由上而下檢查，選第一個條件成立的對話。")]
        private List<Entry> entries = new List<Entry>();

        /// <inheritdoc />
        public override void Interact(ExplorationController player)
        {
            DialogueData dialogue = Select();
            if (dialogue == null) return;
            if (CoreServices.TryGet(out IDialogueService service)) service.StartDialogue(dialogue, this);
        }

        private DialogueData Select()
        {
            foreach (Entry entry in entries)
            {
                if (entry == null || entry.dialogue == null) continue;
                if (StateConditionEvaluator.AllMet(entry.conditions)) return entry.dialogue;
            }
            return null;
        }
    }
}
