using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EdenFall.Core
{
    /// <summary>
    /// 場景流程總管（Bootstrap 常駐）：Portal 7 步傳送、開新局、讀檔取代、返回標題的拆除流程，
    /// 以及 2D 戰場 Additive 載卸。所有流程同一時間只跑一個（<see cref="IsBusy"/>）。
    /// 規格見 docs/00_ARCHITECTURE.md §3、docs/01_WORLD_AND_FLOW.md §3。
    /// </summary>
    public sealed class SceneFlowController : MonoBehaviour
    {
        [SerializeField, Tooltip("標題場景名。")]
        private string titleSceneName = "Title";

        [SerializeField, Tooltip("開新局進入的第一個探索場景。")]
        private string newGameSceneName = "SC001_Home";

        [SerializeField, Tooltip("2D 戰場場景名前綴（直啟判定用）。")]
        private string battleScenePrefix = "Battle_";

        [SerializeField, Tooltip("最終戰勝利但沒有註冊結算畫面（IEndingScreen）時，停在 Ending 幾秒後自動返回標題（防卡死）。")]
        private float endingFallbackDelay = 3f;

        private bool _busy;
        private Scene _battleScene;

        /// <summary>新探索場景啟用、玩家已對齊後觸發（鏡頭邊界綁定用；參數可能為 null）。</summary>
        public event Action<SceneInfo> ExplorationSceneActivated;

        /// <summary>是否有流程進行中。</summary>
        public bool IsBusy => _busy;

        /// <summary>目前是否載入著 2D 戰場。</summary>
        public bool HasBattleScene => _battleScene.IsValid() && _battleScene.isLoaded;

        private GameStateManager State => CoreServices.Get<GameStateManager>();
        private GameBootstrap Bootstrap => CoreServices.Get<GameBootstrap>();
        private BattleSession Session => CoreServices.Get<BattleSession>();

        private void Awake()
        {
            CoreServices.Register(this);
        }

        private void OnDestroy()
        {
            CoreServices.Unregister(this);
        }

        // ------------------------------------------------------------------ 對外 API

        /// <summary>
        /// Portal 傳送：只在 Exploration 狀態接受。<paramref name="autosaveOnArrival"/> 由出發端 Portal 設定。
        /// </summary>
        public bool RequestPortalTransition(string targetScene, string targetSpawnId, bool autosaveOnArrival)
        {
            if (IsBusy || State.CurrentState != GameState.Exploration) return false;
            if (!CanLoad(targetScene)) return false;
            if (!State.TryChangeState(GameState.Transitioning)) return false;
            Run(PortalRoutine(targetScene, targetSpawnId, autosaveOnArrival));
            return true;
        }

        /// <summary>開始新遊戲（標題畫面）：Session 重置後進入第一個探索場景。</summary>
        public bool StartNewGame()
        {
            if (IsBusy || State.CurrentState != GameState.Title) return false;
            if (!CanLoad(newGameSceneName)) return false;
            if (!State.TryChangeState(GameState.Transitioning)) return false;
            Run(NewGameRoutine());
            return true;
        }

        /// <summary>以指定難度開始新遊戲（標題畫面難度選擇面板呼叫）。</summary>
        public bool StartNewGame(GameDifficulty difficulty)
        {
            if (IsBusy || State.CurrentState != GameState.Title) return false;
            if (!CanLoad(newGameSceneName)) return false;
            if (CoreServices.TryGet(out DifficultyManager difficultyManager))
            {
                difficultyManager.SetNextNewGameDifficulty(difficulty);
            }
            if (!State.TryChangeState(GameState.Transitioning)) return false;
            Run(NewGameRoutine());
            return true;
        }

        /// <summary>讀檔取代（標題或暫停選單）：拆除目前內容後套用存檔並進入存檔場景。</summary>
        public bool LoadGame(SaveData data)
        {
            if (IsBusy || data == null) return false;
            GameState current = State.CurrentState;
            if (current != GameState.Title && current != GameState.Paused) return false;
            if (!CanLoad(data.sceneName)) return false;
            if (!State.TryChangeState(GameState.Transitioning)) return false;
            Run(LoadGameRoutine(data));
            return true;
        }

        /// <summary>返回標題（暫停選單或通關結算）。</summary>
        public bool ReturnToTitle()
        {
            if (IsBusy) return false;
            GameState current = State.CurrentState;
            if (current != GameState.Paused && current != GameState.Ending) return false;
            if (!State.TryChangeState(GameState.Transitioning)) return false;
            Run(ReturnToTitleRoutine());
            return true;
        }

        /// <summary>
        /// 進入戰鬥：Additive 載入 <see cref="BattleContext.BattleSceneName"/>（不切 ActiveScene），
        /// 發布 <see cref="BattleEvents.BattleStarted"/> 後切 Combat。
        /// </summary>
        public bool EnterBattle(BattleContext context)
        {
            if (IsBusy || context == null || HasBattleScene) return false;
            GameState current = State.CurrentState;
            if (current != GameState.Exploration && current != GameState.Dialogue) return false;
            if (!CanLoad(context.BattleSceneName, allowEditorOnly: true)) return false;
            if (!Session.Begin(context)) return false;
            if (!State.TryChangeState(GameState.Transitioning))
            {
                Session.End();
                return false;
            }
            Run(EnterBattleRoutine(context));
            return true;
        }

        /// <summary>結束戰鬥：卸載戰場、發布結算事件後回到 Exploration。</summary>
        public bool ExitBattle(BattleOutcome outcome)
        {
            if (IsBusy || !HasBattleScene || !Session.IsActive) return false;
            GameState current = State.CurrentState;
            bool fromCombat = current == GameState.Combat || (current == GameState.Paused && State.PausedFrom == GameState.Combat);
            if (!fromCombat) return false;
            if (!State.TryChangeState(GameState.Transitioning)) return false;
            Run(ExitBattleRoutine(outcome));
            return true;
        }

        /// <summary>由 GameBootstrap 於初始化完成後呼叫，依直啟場景決定初始流程。</summary>
        internal void BeginStartup(string startupSceneName)
        {
            if (IsBusy) return;
            Run(StartupRoutine(startupSceneName));
        }

        // ------------------------------------------------------------------ 流程

        private IEnumerator StartupRoutine(string startupSceneName)
        {
            Scene bootstrapScene = gameObject.scene;
            Scene startup = SceneManager.GetSceneByName(startupSceneName);

            if (!startup.IsValid() || startup == bootstrapScene)
            {
                // 冷啟動（Build Index 0）：載入標題。
                SetAvatarParked(true);
                yield return LoadAndActivate(titleSceneName);
                State.TryChangeState(GameState.Title);
            }
            else if (startupSceneName == titleSceneName)
            {
                SceneManager.SetActiveScene(startup);
                SetAvatarParked(true);
                State.TryChangeState(GameState.Title);
            }
            else if (startupSceneName.StartsWith(battleScenePrefix, StringComparison.Ordinal))
            {
#if UNITY_EDITOR || DEBUG
                // 直啟戰場：以 Debug 用預設 BattleContext 開戰。
                SetAvatarParked(true);
                var context = new BattleContext { BattleSceneName = startupSceneName };
                Session.Begin(context);
                _battleScene = startup;
                BattleEvents.RaiseBattleStarted(context);
                State.TryChangeState(GameState.Combat);
#else
                Debug.LogError($"[SceneFlowController] 發行版不支援直啟戰場 {startupSceneName}。");
#endif
            }
            else
            {
                // 直啟探索場景：視同新局，對齊預設出生點。
                SceneManager.SetActiveScene(startup);
                ActivateExploration(startup, null, null);
                State.TryChangeState(GameState.Exploration);
            }

            yield return FadeIn();
        }

        private IEnumerator PortalRoutine(string targetScene, string targetSpawnId, bool autosaveOnArrival)
        {
            // 1. 已切 Transitioning（輸入停用）。
            yield return FadeOut();
            // 2. 置換場景、3. 設為 ActiveScene。
            yield return UnloadContentScenes();
            yield return LoadAndActivate(targetScene);
            Scene scene = SceneManager.GetActiveScene();
            // 4. 物理對齊、5. 鏡頭瞬移與邊界綁定。
            string usedSpawnId = ActivateExploration(scene, targetSpawnId, null);
            // 6. 正向抵達自動存檔。
            if (autosaveOnArrival && CoreServices.TryGet(out SaveSystem save))
            {
                save.TrySaveAuto(scene, usedSpawnId);
            }
            yield return FadeIn();
            // 7. 恢復控制。
            State.TryChangeState(GameState.Exploration);
        }

        private IEnumerator NewGameRoutine()
        {
            yield return FadeOut();
            yield return UnloadContentScenes();
            Bootstrap.ResetSession();
            yield return LoadAndActivate(newGameSceneName);
            ActivateExploration(SceneManager.GetActiveScene(), null, null);
            yield return FadeIn();
            State.TryChangeState(GameState.Exploration);
        }

        private IEnumerator LoadGameRoutine(SaveData data)
        {
            yield return FadeOut();
            AbortBattleIfAny();
            yield return UnloadContentScenes();
            Bootstrap.ApplySaveData(data);
            yield return LoadAndActivate(data.sceneName);
            ActivateExploration(SceneManager.GetActiveScene(), data.UsesSpawnPoint ? data.spawnPointId : null, data.UsesSpawnPoint ? null : data);
            yield return FadeIn();
            State.TryChangeState(GameState.Exploration);
        }

        private IEnumerator ReturnToTitleRoutine()
        {
            yield return FadeOut();
            AbortBattleIfAny();
            yield return UnloadContentScenes();
            SetAvatarParked(true);
            if (CoreServices.TryGet(out AudioManager audioManager)) audioManager.StopBgm();
            yield return LoadAndActivate(titleSceneName);
            State.TryChangeState(GameState.Title);
            yield return FadeIn();
        }

        private IEnumerator EnterBattleRoutine(BattleContext context)
        {
            yield return FadeOut();
            AsyncOperation op = LoadBattleSceneAsync(context.BattleSceneName);
            while (!op.isDone) yield return null;
            // ActiveScene 維持指向 3D 探索場景（docs/00 §4.1）。
            _battleScene = SceneManager.GetSceneByName(context.BattleSceneName);
            BattleEvents.RaiseBattleStarted(context);
            yield return FadeIn();
            State.TryChangeState(GameState.Combat);
        }

        private IEnumerator ExitBattleRoutine(BattleOutcome outcome)
        {
            BattleContext context = Session.Current;
            if (outcome == BattleOutcome.Defeat && CoreServices.TryGet(out IDefeatOverlay defeatOverlay))
            {
                yield return defeatOverlay.Play();
            }
            yield return FadeOut();
            yield return UnloadScene(_battleScene);
            _battleScene = default;
            BattleEvents.RaiseBattleEnded(outcome, context);
            Session.End();
            if (outcome == BattleOutcome.Victory && context != null && context.IsFinalBattle)
            {
                yield return EndingRoutine(context);
                yield break;
            }
            yield return FadeIn();
            State.TryChangeState(GameState.Exploration);
        }

        // 最終戰勝利（docs/00 §3 第 6 點、§6.1）：戰場已卸載；停放 3D 玩家、切 Ending（鎖 ESC 與存檔）後交給結算畫面。不寫存檔。
        private IEnumerator EndingRoutine(BattleContext context)
        {
            SetAvatarParked(true);
            State.TryChangeState(GameState.Ending);
#if UNITY_EDITOR || DEBUG
            Debug.Log("[SceneFlowController] 最終戰勝利 → Ending（不寫存檔）");
#endif
            if (CoreServices.TryGet(out IEndingScreen ending))
            {
                ending.Show(context);
                yield return FadeIn();
                yield break;
            }

            Debug.LogWarning($"[SceneFlowController] 沒有註冊 IEndingScreen（結算畫面尚未實作），{endingFallbackDelay:F0} 秒後自動返回標題。");
            yield return FadeIn();
            yield return new WaitForSecondsRealtime(Mathf.Max(0f, endingFallbackDelay));
            if (State.CurrentState == GameState.Ending && State.TryChangeState(GameState.Transitioning))
            {
                yield return ReturnToTitleRoutine();
            }
        }

        // ------------------------------------------------------------------ 共用步驟

        private void Run(IEnumerator routine)
        {
            _busy = true;
            StartCoroutine(Guard(routine));
        }

        // 流程（含巢狀步驟）拋例外時：記錄錯誤、退回標題畫面並解除 IsBusy，避免黑畫面＋輸入停用的卡死。
        private IEnumerator Guard(IEnumerator routine)
        {
            var guarded = new GuardedRoutine(routine);
            while (guarded.MoveNext()) yield return guarded.Current;

            if (guarded.Failed)
            {
                Debug.LogException(guarded.Error);
                Debug.LogError("[SceneFlowController] 場景流程中斷，改為返回標題畫面以避免卡死。");

                var recovery = new GuardedRoutine(RecoverToTitleRoutine());
                while (recovery.MoveNext()) yield return recovery.Current;

                if (recovery.Failed)
                {
                    Debug.LogException(recovery.Error);
                    // 最後手段：至少把畫面淡入，讓玩家看得到狀態。
                    var fade = new GuardedRoutine(FadeIn());
                    while (fade.MoveNext()) yield return fade.Current;
                }
            }
            _busy = false;
        }

        // 錯誤保底：中止戰鬥、拆除所有內容場景後載入標題。
        private IEnumerator RecoverToTitleRoutine()
        {
            if (State.CurrentState != GameState.Transitioning) State.TryChangeState(GameState.Transitioning);
            AbortBattleIfAny();
            yield return UnloadContentScenes();
            SetAvatarParked(true);
            if (CoreServices.TryGet(out AudioManager audioManager)) audioManager.StopBgm();
            yield return LoadAndActivate(titleSceneName);
            State.TryChangeState(GameState.Title);
            yield return FadeIn();
        }

        // allowEditorOnly：只開放給戰場載入，讓 Editor 能載入已移出 Build Settings 的測試戰場（F9 的 Battle_Test）。
        private bool CanLoad(string sceneName, bool allowEditorOnly = false)
        {
            if (!string.IsNullOrEmpty(sceneName) && Application.CanStreamedLevelBeLoaded(sceneName)) return true;
#if UNITY_EDITOR
            if (allowEditorOnly && EditorOnlySceneLoader.TryFindScenePath(sceneName, out _)) return true;
#endif
            Debug.LogError($"[SceneFlowController] 場景 \"{sceneName}\" 不在 Build Settings 中，無法載入。");
            return false;
        }

        private static AsyncOperation LoadBattleSceneAsync(string sceneName)
        {
#if UNITY_EDITOR
            if (!Application.CanStreamedLevelBeLoaded(sceneName) && EditorOnlySceneLoader.TryFindScenePath(sceneName, out string path))
            {
                Debug.LogWarning($"[SceneFlowController] 戰場 \"{sceneName}\" 不在 Build Settings，改用 Editor 專用方式載入（建置版無法載入）。");
                return EditorOnlySceneLoader.LoadAdditive(path);
            }
#endif
            return SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
        }

        private IEnumerator LoadAndActivate(string sceneName)
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            while (!op.isDone) yield return null;
            SceneManager.SetActiveScene(SceneManager.GetSceneByName(sceneName));
        }

        // 卸載 Bootstrap 以外的所有場景（探索、標題、戰場）。
        private IEnumerator UnloadContentScenes()
        {
            Scene bootstrapScene = gameObject.scene;
            SceneManager.SetActiveScene(bootstrapScene);

            var toUnload = new List<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene != bootstrapScene && scene.isLoaded) toUnload.Add(scene);
            }
            foreach (Scene scene in toUnload)
            {
                yield return UnloadScene(scene);
            }
            _battleScene = default;
        }

        private static IEnumerator UnloadScene(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) yield break;
            AsyncOperation op = SceneManager.UnloadSceneAsync(scene);
            if (op == null) yield break;
            while (!op.isDone) yield return null;
        }

        // 讀檔或回標題時若戰場仍在：發布強制中止（不結算、不發掉落），由 UnloadContentScenes 卸載。
        private void AbortBattleIfAny()
        {
            BattleSession session = Session;
            if (!session.IsActive && !HasBattleScene) return;
            BattleEvents.RaiseBattleAborted(session.Current);
            session.End();
        }

        /// <summary>對齊玩家並發布場景啟用事件；回傳實際使用的出生點 ID（以座標還原時為空）。</summary>
        private string ActivateExploration(Scene scene, string spawnId, SaveData poseSource)
        {
            string usedSpawnId = string.Empty;
            if (CoreServices.TryGet(out IPlayerAvatar avatar))
            {
                if (poseSource != null)
                {
                    avatar.WarpTo(poseSource.playerPosition, poseSource.playerYaw);
                }
                else
                {
                    ISpawnPoint spawn = FindSpawnPoint(scene, spawnId);
                    if (spawn != null)
                    {
                        avatar.WarpTo(spawn.Position, spawn.Yaw);
                        usedSpawnId = spawn.SpawnId;
                    }
                }
                avatar.SetParked(false);
            }
            else
            {
                Debug.LogError("[SceneFlowController] 找不到 IPlayerAvatar（Bootstrap 缺少 3D 玩家）。");
            }

            SceneInfo info = SceneInfo.FindIn(scene);
            if (info != null && CoreServices.TryGet(out AudioManager audioManager)) audioManager.PlayBgm(info.Bgm);
            ExplorationSceneActivated?.Invoke(info);
            return usedSpawnId;
        }

        /// <summary>依 ID 找出生點；找不到時退回預設出生點（並警告）。</summary>
        private static ISpawnPoint FindSpawnPoint(Scene scene, string spawnId)
        {
            ISpawnPoint fallback = null;
            int defaultCount = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (ISpawnPoint spawn in root.GetComponentsInChildren<ISpawnPoint>(true))
                {
                    if (!string.IsNullOrEmpty(spawnId) && spawn.SpawnId == spawnId) return spawn;
                    if (spawn.IsDefault)
                    {
                        defaultCount++;
                        if (fallback == null) fallback = spawn;
                    }
                }
            }

            if (defaultCount != 1)
            {
                Debug.LogWarning($"[SceneFlowController] 場景 {scene.name} 的預設 SpawnPoint 有 {defaultCount} 個（規範為恰好 1 個）。");
            }
            if (!string.IsNullOrEmpty(spawnId))
            {
                Debug.LogWarning($"[SceneFlowController] 場景 {scene.name} 找不到 SpawnPoint \"{spawnId}\"，改用預設出生點。");
            }
            return fallback;
        }

        private static void SetAvatarParked(bool parked)
        {
            if (CoreServices.TryGet(out IPlayerAvatar avatar)) avatar.SetParked(parked);
        }

        private static IEnumerator FadeOut()
        {
            if (CoreServices.TryGet(out IScreenFader fader)) yield return fader.FadeOut();
        }

        private static IEnumerator FadeIn()
        {
            if (CoreServices.TryGet(out IScreenFader fader)) yield return fader.FadeIn();
        }
    }
}
