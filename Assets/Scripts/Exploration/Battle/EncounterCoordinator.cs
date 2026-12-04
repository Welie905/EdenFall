using EdenFall.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EdenFall.Exploration
{
    /// <summary>
    /// 3D 端戰後結算（Bootstrap 常駐）：訂閱 <see cref="BattleEvents.BattleEnded"/>（docs/01 §5.3）。
    /// 勝利：登記該組 PersistentId、銷毀 3D 敵人、寫入 BattleContext 指定旗標。
    /// 撤退：3D 敵人維持滿編並 3 秒無敵閃爍（玩家損耗的 HP／補品保留）。
    /// 敗北：依 PreBattleSnapshot 還原玩家 HP／補品／投擲物與座標（強制戰退到安全點），敵人回戰前座標，雙方 3 秒無敵。
    /// 強制中止（讀檔、回標題）不做任何結算。
    /// </summary>
    public sealed class EncounterCoordinator : MonoBehaviour
    {
        [SerializeField, Tooltip("玩家身上的 EncounterTrigger（敗北後給予無敵）。")]
        private EncounterTrigger playerTrigger;

        [SerializeField, Tooltip("撤退或敗北還原後的 3D 無敵秒數（PostBattleInvincibleDuration）。")]
        private float postBattleInvincibleDuration = 3f;

        private void OnEnable()
        {
            BattleEvents.BattleEnded += HandleBattleEnded;
        }

        private void OnDisable()
        {
            BattleEvents.BattleEnded -= HandleBattleEnded;
        }

        private void HandleBattleEnded(BattleOutcome outcome, BattleContext context)
        {
            if (context == null) return;
            ExplorationEnemy enemy = FindEnemy(context.LinkedPersistentId);
            switch (outcome)
            {
                case BattleOutcome.Victory:
                    HandleVictory(context, enemy);
                    break;
                case BattleOutcome.Retreat:
                    if (enemy != null) enemy.GrantInvincibility(postBattleInvincibleDuration);
                    break;
                case BattleOutcome.Defeat:
                    HandleDefeat(context, enemy);
                    break;
            }
        }

        private static void HandleVictory(BattleContext context, ExplorationEnemy enemy)
        {
            if (!string.IsNullOrEmpty(context.LinkedPersistentId) && CoreServices.TryGet(out WorldStateRegistry registry))
            {
                registry.Register(context.LinkedPersistentId);
            }
            if (enemy != null) Destroy(enemy.gameObject);
            if (!string.IsNullOrEmpty(context.VictoryStoryFlag) && CoreServices.TryGet(out StoryFlags flags))
            {
                flags.Set(context.VictoryStoryFlag);
            }
        }

        private void HandleDefeat(BattleContext context, ExplorationEnemy enemy)
        {
            PreBattleSnapshot snapshot = context.Snapshot;
            if (snapshot == null) return;
            snapshot.RestoreResources();

            if (CoreServices.TryGet(out IPlayerAvatar avatar))
            {
                ISpawnPoint safe = FindSpawnPoint(context.DefeatSafeSpawnPointId);
                if (safe != null) avatar.WarpTo(safe.Position, safe.Yaw);
                else avatar.WarpTo(snapshot.PlayerPosition, snapshot.PlayerYaw);
            }
            if (playerTrigger != null) playerTrigger.GrantInvincibility(postBattleInvincibleDuration);

            if (enemy != null)
            {
                enemy.ResetTo(snapshot.EnemyPosition, snapshot.EnemyYaw);
                enemy.GrantInvincibility(postBattleInvincibleDuration);
            }
        }

        private static ExplorationEnemy FindEnemy(string persistentId)
        {
            if (string.IsNullOrEmpty(persistentId)) return null;
            foreach (ExplorationEnemy enemy in FindObjectsByType<ExplorationEnemy>(FindObjectsInactive.Include))
            {
                if (enemy.Id == persistentId) return enemy;
            }
            return null;
        }

        private static ISpawnPoint FindSpawnPoint(string spawnId)
        {
            if (string.IsNullOrEmpty(spawnId)) return null;
            Scene scene = SceneManager.GetActiveScene();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (ISpawnPoint spawn in root.GetComponentsInChildren<ISpawnPoint>(true))
                {
                    if (spawn.SpawnId == spawnId) return spawn;
                }
            }
            Debug.LogWarning($"[EncounterCoordinator] 場景 {scene.name} 找不到敗北安全點 \"{spawnId}\"，改回戰前座標。");
            return null;
        }
    }
}
