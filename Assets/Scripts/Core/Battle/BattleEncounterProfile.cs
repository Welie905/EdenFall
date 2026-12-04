using System.Collections.Generic;
using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>
    /// 編隊設定（1 個 3D 敵人實體或劇情戰 = 1 組編隊）：敵群 1～3 隻、戰場場景名、固定掉落。
    /// 由 ExplorationEnemy 或 ScriptedEncounter 引用。
    /// </summary>
    [CreateAssetMenu(fileName = "Encounter_", menuName = "EdenFall/Battle Encounter Profile")]
    public sealed class BattleEncounterProfile : ScriptableObject
    {
        /// <summary>編隊敵人上限。</summary>
        public const int MaxEnemies = 3;

        [SerializeField, Tooltip("編隊敵人（1～3 隻，依序生成；第 1 隻吃投擲先制暈眩）。")]
        private List<EnemyData> enemies = new List<EnemyData>();

        [SerializeField, Tooltip("2D 戰場場景名；留空則使用所在探索場景 SceneInfo 的設定。")]
        private string battleSceneName = string.Empty;

        [SerializeField, Tooltip("勝利時固定掉落的補品數（組長戰、Boss 戰為 0）。")]
        private int potionDrop = 1;

        /// <summary>敵人清單（最多 3 隻，空項略過）。</summary>
        public IReadOnlyList<EnemyData> Enemies => enemies;
        /// <summary>指定的戰場場景名（可空）。</summary>
        public string BattleSceneName => battleSceneName;
        /// <summary>勝利掉落補品數。</summary>
        public int PotionDrop => Mathf.Max(0, potionDrop);

        private void OnValidate()
        {
            if (enemies.Count > MaxEnemies)
            {
                Debug.LogWarning($"[BattleEncounterProfile] {name} 敵人超過 {MaxEnemies} 隻，多出的不會生成。", this);
            }
        }
    }
}
