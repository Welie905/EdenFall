using System.Collections.Generic;
using EdenFall.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EdenFall.Exploration
{
    /// <summary>
    /// 3D 端戰鬥凍結：訂閱 <see cref="BattleEvents"/>，戰鬥開始時凍結 3D 玩家（停控制、isKinematic、隱藏 Visuals、
    /// 探索相機隨之停用）與目前載入的探索場景中所有 <see cref="IFreezable"/>（敵人、飛行中的投擲物、機關），
    /// 結束或中止時解凍。不使用 timeScale。
    /// </summary>
    public sealed class ExplorationFreezer : MonoBehaviour
    {
        [SerializeField, Tooltip("3D 玩家控制器。")]
        private ExplorationController player;

        private readonly List<IFreezable> _frozen = new List<IFreezable>();

        private void OnEnable()
        {
            BattleEvents.BattleStarted += HandleBattleStarted;
            BattleEvents.BattleEnded += HandleBattleEnded;
            BattleEvents.BattleAborted += HandleBattleAborted;
        }

        private void OnDisable()
        {
            BattleEvents.BattleStarted -= HandleBattleStarted;
            BattleEvents.BattleEnded -= HandleBattleEnded;
            BattleEvents.BattleAborted -= HandleBattleAborted;
        }

        private void HandleBattleStarted(BattleContext context)
        {
            if (player != null) player.SetFrozen(true);
            FreezeWorld();
        }

        private void HandleBattleEnded(BattleOutcome outcome, BattleContext context)
        {
            if (player != null) player.SetFrozen(false);
            UnfreezeWorld();
        }

        private void HandleBattleAborted(BattleContext context)
        {
            if (player != null) player.SetFrozen(false);
            UnfreezeWorld();
        }

        private void FreezeWorld()
        {
            UnfreezeWorld();
            Scene own = gameObject.scene;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded || scene == own || BattleSceneContains(scene)) continue;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (IFreezable freezable in root.GetComponentsInChildren<IFreezable>(true))
                    {
                        freezable.SetFrozen(true);
                        _frozen.Add(freezable);
                    }
                }
            }
        }

        private void UnfreezeWorld()
        {
            foreach (IFreezable freezable in _frozen)
            {
                // 已被銷毀的 UnityEngine.Object 需用 Unity 的 == 判斷。
                if (freezable is Object unityObject && unityObject == null) continue;
                freezable.SetFrozen(false);
            }
            _frozen.Clear();
        }

        // 戰場場景不屬於 3D 世界，不凍結。
        private static bool BattleSceneContains(Scene scene)
        {
            return CoreServices.TryGet(out BattleSession session)
                && session.Current != null
                && scene.name == session.Current.BattleSceneName;
        }
    }
}
