using System.Collections.Generic;
using EdenFall.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EdenFall.Combat
{
    /// <summary>
    /// 每個 Battle_* 場景一份（掛在戰場根物件）：玩家與敵人出生點、場地左右邊界與 2D 戰鬥相機。
    /// 戰鬥中生成的物件一律放在此物件底下（留在戰場場景，隨戰場卸載）。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BattleArena : MonoBehaviour
    {
        [SerializeField, Tooltip("2D 玩家出生點。")]
        private Transform playerSpawn;

        [SerializeField, Tooltip("敵人出生點（依編隊順序使用，最多 3 個）。")]
        private List<Transform> enemySpawns = new List<Transform>();

        [SerializeField, Tooltip("2D 戰鬥相機。")]
        private BattleCamera2D battleCamera;

        [SerializeField, Tooltip("直啟本戰場（Debug，BattleContext 沒有敵群）時使用的編隊；留空則用 BattleTransitionManager 的通用 Debug 編隊。僅 Editor／Development Build 生效。")]
        private BattleEncounterProfile debugEncounterProfile;

        /// <summary>玩家出生點。</summary>
        public Transform PlayerSpawn => playerSpawn != null ? playerSpawn : transform;
        /// <summary>2D 戰鬥相機。</summary>
        public BattleCamera2D BattleCamera => battleCamera;
        /// <summary>直啟本戰場時的 Debug 編隊（可為 null）。</summary>
        public BattleEncounterProfile DebugEncounterProfile => debugEncounterProfile;

        /// <summary>第 <paramref name="index"/> 隻敵人的出生點（不足時沿用最後一個並錯開）。</summary>
        public Vector3 EnemySpawnPosition(int index)
        {
            if (enemySpawns.Count == 0) return PlayerSpawn.position + new Vector3(4f + index * 1.5f, 0f, 0f);
            int clamped = Mathf.Clamp(index, 0, enemySpawns.Count - 1);
            Vector3 position = enemySpawns[clamped] != null ? enemySpawns[clamped].position : transform.position;
            if (index > clamped) position += new Vector3((index - clamped) * 1.5f, 0f, 0f);
            return position;
        }

        /// <summary>在指定場景根物件中尋找 BattleArena；沒有時回傳 null。</summary>
        public static BattleArena FindIn(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                BattleArena arena = root.GetComponentInChildren<BattleArena>(true);
                if (arena != null) return arena;
            }
            return null;
        }
    }
}
