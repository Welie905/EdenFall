using EdenFall.Core;
using UnityEngine.SceneManagement;

namespace EdenFall.Exploration
{
    /// <summary>
    /// 3D 端組裝 <see cref="BattleContext"/> 與 <see cref="PreBattleSnapshot"/> 並發布開戰請求的共用入口
    /// （EncounterTrigger、ThrowableProjectile、ScriptedEncounter 共用）。只在 Exploration／Dialogue 狀態發出。
    /// </summary>
    public static class EncounterRequests
    {
        /// <summary>3D 敵人編隊開戰（碰撞或投擲命中）；成功開始流程時回傳 true。</summary>
        public static bool RequestEnemyEncounter(ExplorationEnemy enemy, EncounterType type)
        {
            if (enemy == null || enemy.Profile == null || !CanRequest(GameState.Exploration)) return false;

            PreBattleSnapshot snapshot = PreBattleSnapshot.CapturePlayer();
            snapshot.EnemyPersistentId = enemy.Id;
            snapshot.EnemyPosition = enemy.transform.position;
            snapshot.EnemyYaw = enemy.transform.eulerAngles.y;

            var context = new BattleContext
            {
                EncounterType = type,
                BattleSceneName = ResolveBattleScene(enemy.Profile),
                LinkedPersistentId = enemy.Id,
            }.WithProfile(enemy.Profile);
            context.Snapshot = snapshot;
            return Raise(context);
        }

        /// <summary>劇情強制戰（例：SC004 組長戰）；成功開始流程時回傳 true。</summary>
        public static bool RequestScriptedEncounter(BattleEncounterProfile profile, bool isForced, bool isFinalBattle,
            string victoryStoryFlag, string defeatSafeSpawnPointId)
        {
            if (profile == null) return false;
            // 對話結束事件在狀態切回 Exploration 之前發布，因此 Dialogue 狀態也可請求。
            if (!CanRequest(GameState.Exploration) && !CanRequest(GameState.Dialogue)) return false;

            var context = new BattleContext
            {
                EncounterType = EncounterType.Normal,
                IsForced = isForced,
                IsFinalBattle = isFinalBattle,
                VictoryStoryFlag = victoryStoryFlag ?? string.Empty,
                BattleSceneName = ResolveBattleScene(profile),
                DefeatSafeSpawnPointId = defeatSafeSpawnPointId ?? string.Empty,
            }.WithProfile(profile);
            context.Snapshot = PreBattleSnapshot.CapturePlayer();
            return Raise(context);
        }

        private static bool CanRequest(GameState required)
        {
            if (!CoreServices.TryGet(out GameStateManager state) || state.CurrentState != required) return false;
            if (CoreServices.TryGet(out SceneFlowController flow) && flow.IsBusy) return false;
            return !CoreServices.TryGet(out BattleSession session) || !session.IsActive;
        }

        private static bool Raise(BattleContext context)
        {
            BattleEvents.RaiseBattleRequested(context);
            return CoreServices.TryGet(out BattleSession session) && session.Current == context;
        }

        private static string ResolveBattleScene(BattleEncounterProfile profile)
        {
            if (!string.IsNullOrEmpty(profile.BattleSceneName)) return profile.BattleSceneName;
            SceneInfo info = SceneInfo.FindIn(SceneManager.GetActiveScene());
            return info != null ? info.BattleSceneName : string.Empty;
        }
    }
}
