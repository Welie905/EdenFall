using System.Collections.Generic;
using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Exploration
{
    /// <summary>
    /// 依 StoryFlags／InventoryManager 條件啟用或停用物件（例：SC004 出境門在 RebelLeaderDefeated 後開啟）。
    /// 於 Start() 之後判定，並訂閱變化即時更新。本元件所在物件本身不會被停用，請把它放在目標物件之外。
    /// </summary>
    public sealed class FlagGatedObject : MonoBehaviour
    {
        [SerializeField, Tooltip("全部成立時視為「條件成立」。")]
        private List<StateCondition> conditions = new List<StateCondition>();

        [SerializeField, Tooltip("條件成立時啟用、不成立時停用（例：Portal_D）。")]
        private List<GameObject> activeWhenMet = new List<GameObject>();

        [SerializeField, Tooltip("條件不成立時啟用、成立時停用（例：擋路的柵門）。")]
        private List<GameObject> activeWhenNotMet = new List<GameObject>();

        private StoryFlags _flags;
        private InventoryManager _inventory;

        private void Start()
        {
            CoreServices.WhenReady(Bind);
        }

        private void OnDestroy()
        {
            if (_flags != null) _flags.Changed -= Refresh;
            if (_inventory != null) _inventory.Changed -= Refresh;
        }

        private void Bind()
        {
            if (this == null) return;
            if (CoreServices.TryGet(out _flags)) _flags.Changed += Refresh;
            if (CoreServices.TryGet(out _inventory)) _inventory.Changed += Refresh;
            Refresh();
        }

        /// <summary>重新判定並套用。</summary>
        public void Refresh()
        {
            if (this == null) return;
            bool met = StateConditionEvaluator.AllMet(conditions);
            foreach (GameObject target in activeWhenMet)
            {
                if (target != null && target.activeSelf != met) target.SetActive(met);
            }
            foreach (GameObject target in activeWhenNotMet)
            {
                if (target != null && target.activeSelf == met) target.SetActive(!met);
            }
        }
    }
}
