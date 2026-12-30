using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using EdenFall.Combat;
using EdenFall.Core;
using EdenFall.Exploration;
using EdenFall.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EdenFall.EditorTools
{
    /// <summary>
    /// 困難模式實機 PlayMode 端到端驗證工具（僅 Editor，不進發行版）：
    /// 實際進入 Unity Play 模式，走過真實標題 → 難度選擇介面 → 困難新局 → 暫停雙向切換（一般 ↔ 困難）→
    /// 補給點一次性耗盡與戰敗重生還原 → 困難模式組長／汽水怪 Boss 實戰（淋濕 7s、彈反延淋濕、過壓階段、通關結算畫面），
    /// 並拍攝實機截圖與執行全部 EditMode 單元測試。
    /// </summary>
    [InitializeOnLoad]
    public static class DifficultyPlayModeVerifier
    {
        private const string TriggerPath = "Library/EdenFallRunLiveVerify.trigger";
        private const string ActiveFlagKey = "EdenFall_LiveVerify_Active";
        private const string ReportDirKey = "EdenFall_LiveVerify_Dir";
        private const string PrevSceneKey = "EdenFall_LiveVerify_PrevScene";

        private static double _nextTriggerPollTime;

        static DifficultyPlayModeVerifier()
        {
            EditorApplication.delayCall += CheckTrigger;
            EditorApplication.update += PollTrigger;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private static void PollTrigger()
        {
            if (EditorApplication.timeSinceStartup < _nextTriggerPollTime) return;
            _nextTriggerPollTime = EditorApplication.timeSinceStartup + 0.5;
            CheckTrigger();
        }

        private static void CheckTrigger()
        {
            if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!File.Exists(TriggerPath)) return;

            string dir = string.Empty;
            try
            {
                dir = File.ReadAllText(TriggerPath).Trim();
                File.Delete(TriggerPath);
            }
            catch { /* ignore */ }

            if (string.IsNullOrEmpty(dir)) dir = Path.GetFullPath("Library/LiveVerify");
            StartVerification(dir);
        }

        /// <summary>選單入口：啟動實機 PlayMode 全流程驗證。</summary>
        [MenuItem("EdenFall/難度系統/執行實機 PlayMode 全流程驗證")]
        public static void RunFromMenu()
        {
            StartVerification(Path.GetFullPath("Library/LiveVerify"));
        }

        private static void StartVerification(string outputDir)
        {
            Directory.CreateDirectory(outputDir);
            string prevScene = SceneManager.GetActiveScene().path;
            SessionState.SetString(PrevSceneKey, prevScene);
            SessionState.SetString(ReportDirKey, outputDir);
            SessionState.SetBool(ActiveFlagKey, true);

            // 從 Bootstrap 冷啟動進入真實遊戲流程（Bootstrap → Title）
            EditorSceneManager.OpenScene("Assets/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            if (!SessionState.GetBool(ActiveFlagKey, false)) return;

            if (change == PlayModeStateChange.EnteredPlayMode)
            {
                string dir = SessionState.GetString(ReportDirKey, Path.GetFullPath("Library/LiveVerify"));
                var runnerGo = new GameObject("DifficultyLiveVerifyRunner");
                UnityEngine.Object.DontDestroyOnLoad(runnerGo);
                runnerGo.AddComponent<LiveVerifyRunner>().Begin(dir);
            }
            else if (change == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.SetBool(ActiveFlagKey, false);
                string dir = SessionState.GetString(ReportDirKey, Path.GetFullPath("Library/LiveVerify"));
                string prevScene = SessionState.GetString(PrevSceneKey, string.Empty);

                // 還原 runInBackground（避免污染 ProjectSettings）
                PlayerSettings.runInBackground = false;
                if (!string.IsNullOrEmpty(prevScene) && File.Exists(prevScene))
                {
                    EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
                }

                // 接著同步跑全套 EditMode 測試並附加到報告
                AppendEditModeTestSummary(Path.Combine(dir, "live_playmode_report.txt"));
            }
        }

        private static void AppendEditModeTestSummary(string reportPath)
        {
            var collector = new EditModeCollector();
            var api = ScriptableObject.CreateInstance<TestRunnerApi>();
            api.RegisterCallbacks(collector);
            try
            {
                api.Execute(new ExecutionSettings(new Filter { testMode = TestMode.EditMode })
                {
                    runSynchronously = true,
                });
            }
            finally
            {
                api.UnregisterCallbacks(collector);
                UnityEngine.Object.DestroyImmediate(api);
            }

            var sb = new StringBuilder();
            sb.AppendLine();
            sb.AppendLine("=== EDITMODE TEST SUITE ===");
            sb.AppendLine($"TOTAL={collector.PassCount + collector.FailCount + collector.SkipCount} PASS={collector.PassCount} FAIL={collector.FailCount} SKIP={collector.SkipCount}");
            foreach (string f in collector.Failures) sb.AppendLine("FAIL: " + f);
            File.AppendAllText(reportPath, sb.ToString(), Encoding.UTF8);
            Debug.Log($"[LiveVerify] EditMode 測試完成：PASS={collector.PassCount} / FAIL={collector.FailCount}");
        }

        private sealed class EditModeCollector : ICallbacks
        {
            public int PassCount { get; private set; }
            public int FailCount { get; private set; }
            public int SkipCount { get; private set; }
            public readonly List<string> Failures = new List<string>();
            public void RunStarted(ITestAdaptor testsToRun) { }
            public void RunFinished(ITestResultAdaptor result) { PassCount = result.PassCount; FailCount = result.FailCount; SkipCount = result.SkipCount; }
            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor result)
            {
                if (!result.Test.IsSuite && result.TestStatus == TestStatus.Failed) Failures.Add($"{result.FullName}: {result.Message}");
            }
        }

        // ------------------------------------------------------------------ PlayMode 執行體

        private sealed class LiveVerifyRunner : MonoBehaviour
        {
            private readonly StringBuilder _log = new StringBuilder();
            private int _passed;
            private int _failed;
            private string _dir;

            public void Begin(string outputDir)
            {
                _dir = outputDir;
                Application.runInBackground = false;
                Application.runInBackground = true;
                StartCoroutine(RunAllFlows());
            }

            private IEnumerator RunAllFlows()
            {
                _log.AppendLine("=== EDENFALL HARD MODE LIVE PLAYMODE VERIFICATION ===");
                yield return RunFlowSafe("Flow 1: 標題 → 難度選擇面板 → 困難新局", Flow1_TitleAndDifficultySelect());
                yield return RunFlowSafe("Flow 2: 暫停選單雙向切換（困難 ↔ 一般 ↔ 困難）", Flow2_PauseBidirectionalToggle());
                yield return RunFlowSafe("Flow 3: 補給點困難一次性耗盡與組長戰敗重生還原", Flow3_RefillLimitAndDefeatRestore());
                yield return RunFlowSafe("Flow 4: 困難多敵人戰（近戰＋遠程雙軌調度）", Flow4_HardMultiEnemyBattle());
                yield return RunFlowSafe("Flow 5: 汽水怪 Boss 困難實戰（淋濕7s、彈反延淋濕、過壓、結算畫面）", Flow5_HardBossAndEnding());

                _log.AppendLine($"PLAYMODE_SUMMARY: PASS={_passed} FAIL={_failed}");
                FlushReport();
                Debug.Log($"[LiveVerify] PlayMode 實機驗證完成：PASS={_passed} / FAIL={_failed}");
                yield return new WaitForSecondsRealtime(0.2f);
                EditorApplication.isPlaying = false;
            }

            private void FlushReport()
            {
                File.WriteAllText(Path.Combine(_dir, "live_playmode_report.txt"), _log.ToString(), Encoding.UTF8);
            }

            private IEnumerator RunFlowSafe(string title, IEnumerator routine)
            {
                _log.AppendLine($"\n--- {title} ---");
                var guarded = new GuardedRoutine(routine);
                while (guarded.MoveNext()) yield return guarded.Current;
                if (guarded.Failed)
                {
                    Fail(title, guarded.Error.ToString());
                }
            }

            private IEnumerator Flow1_TitleAndDifficultySelect()
            {
                yield return WaitUntilState(GameState.Title, 10f);
                GameStateManager gsm = CoreServices.Get<GameStateManager>();
                Check("進入標題畫面", gsm.CurrentState == GameState.Title);

                DifficultyManager dm = CoreServices.Get<DifficultyManager>();
                Check("Bootstrap 已註冊 DifficultyManager", dm != null);

                DifficultySelectPanel panel = CoreServices.Get<DifficultySelectPanel>();
                Check("Bootstrap 已註冊 DifficultySelectPanel", panel != null);

                TitleMenuController titleMenu = UnityEngine.Object.FindAnyObjectByType<TitleMenuController>();
                Check("找到 TitleMenuController", titleMenu != null);

                // 模擬真實點擊「開始新遊戲」
                Button newGameBtn = FindButtonByField(titleMenu, "newGameButton");
                Check("找到開始新遊戲按鈕", newGameBtn != null);
                newGameBtn.onClick.Invoke();
                yield return WaitFrames(3);

                Check("點擊開始新遊戲後開啟難度選擇面板", panel.IsOpen);
                yield return CaptureShot("01_difficulty_select_panel.png");

                // 模擬真實點擊「挑戰困難模式」
                Button hardBtn = FindButtonByField(panel, "hardButton");
                Check("找到困難模式按鈕", hardBtn != null);
                hardBtn.onClick.Invoke();
                yield return WaitFrames(3);

                // 若已有既有存檔，點確認彈窗的確定按鈕
                if (CoreServices.TryGet(out ConfirmDialog confirm) && confirm.IsOpen)
                {
                    Button okBtn = FindButtonByField(confirm, "confirmButton");
                    if (okBtn != null) okBtn.onClick.Invoke();
                }

                yield return WaitUntilState(GameState.Exploration, 12f);
                Check("新局啟動後進入 Exploration", gsm.CurrentState == GameState.Exploration);
                Check("難度已設為困難模式", dm.Current == GameDifficulty.Hard && dm.IsHard);
            }

            private IEnumerator Flow2_PauseBidirectionalToggle()
            {
                GameStateManager gsm = CoreServices.Get<GameStateManager>();
                DifficultyManager dm = CoreServices.Get<DifficultyManager>();
                PauseMenuController pause = UnityEngine.Object.FindAnyObjectByType<PauseMenuController>(FindObjectsInactive.Include);
                Check("找到 PauseMenuController", pause != null);

                Check("成功進入暫停選單", gsm.TryPause());
                yield return WaitFrames(3);

                Button toggleBtn = FindButtonByField(pause, "difficultyToggleButton");
                TMP_Text toggleLabel = FindField<TMP_Text>(pause, "difficultyToggleLabel");
                Check("暫停選單有難度切換按鈕", toggleBtn != null && toggleBtn.gameObject.activeInHierarchy);
                Check("暫停按鈕顯示困難模式", toggleLabel != null && toggleLabel.text.Contains("困難模式"), toggleLabel != null ? toggleLabel.text : "null");
                yield return CaptureShot("02_pause_menu_hard.png");

                // 困難 → 一般
                toggleBtn.onClick.Invoke();
                yield return WaitFrames(2);
                Check("暫停雙向切換：困難 → 一般", dm.Current == GameDifficulty.Normal && toggleLabel.text.Contains("一般模式"), toggleLabel.text);

                // 一般 → 困難（驗證已拿掉單向鎖定，可自由升回困難！）
                toggleBtn.onClick.Invoke();
                yield return WaitFrames(2);
                Check("暫停雙向切換：一般 → 困難", dm.Current == GameDifficulty.Hard && toggleLabel.text.Contains("困難模式"), toggleLabel.text);

                Check("恢復探索狀態", gsm.TryResume());
                yield return WaitFrames(2);
            }

            private IEnumerator Flow3_RefillLimitAndDefeatRestore()
            {
                SceneFlowController flow = CoreServices.Get<SceneFlowController>();
                GameStateManager gsm = CoreServices.Get<GameStateManager>();
                PlayerStats stats = CoreServices.Get<PlayerStats>();
                DifficultyManager dm = CoreServices.Get<DifficultyManager>();

                // 傳送到 SC004_Checkpoint（有強制戰門前補給點）
                Check("傳送至 SC004_Checkpoint", flow.RequestPortalTransition("SC004_Checkpoint", null, false));
                yield return WaitUntilSceneAndExploration("SC004_Checkpoint", 12f);

                RefillPoint refill = UnityEngine.Object.FindAnyObjectByType<RefillPoint>();
                ExplorationController player = UnityEngine.Object.FindAnyObjectByType<ExplorationController>();
                Check("SC004 找到 RefillPoint", refill != null);

                // 全滿時互動不該用掉唯一一次機會
                InventoryManager inventory = CoreServices.Get<InventoryManager>();
                stats.RestoreFull();
                inventory.RefillPotions();
                inventory.RefillThrowables();
                refill.Interact(player);
                Check("全滿時使用補給點不消耗次數", !refill.IsDepleted);

                // 先扣 30 HP，第 1 次使用補給點應補滿並轉為已耗盡
                stats.TakeDamage(30);
                int hpBeforeFirst = stats.Hp;
                refill.Interact(player);
                yield return WaitFrames(3);

                Check("第 1 次補給成功補血", stats.Hp > hpBeforeFirst, $"before={hpBeforeFirst}, after={stats.Hp}");
                Check("困難模式使用 1 次後補給點變為已耗盡", refill.IsDepleted && refill.Prompt.Contains("耗盡"), refill.Prompt);
                yield return CaptureShot("03_refill_depleted.png");

                // 再扣 25 HP，第 2 次嘗試補給應被拒絕
                stats.TakeDamage(25);
                int hpBeforeSecond = stats.Hp;
                refill.Interact(player);
                yield return WaitFrames(2);
                Check("第 2 次嘗試補給被鎖住（不回血）", stats.Hp == hpBeforeSecond, $"before={hpBeforeSecond}, after={stats.Hp}");

                // 進一場真實組長戰並戰敗，驗證戰敗重生後補給點次數自動還原為 1 次！
                BattleEncounterProfile leaderProfile = AssetDatabase.LoadAssetAtPath<BattleEncounterProfile>("Assets/Data/Encounters/Encounter_RebelLeader.asset");
                Check("載入 Encounter_RebelLeader", leaderProfile != null);
                var ctx = new BattleContext
                {
                    BattleSceneName = "Battle_Edge",
                    EncounterType = EncounterType.Normal,
                    IsForced = true,
                    Snapshot = PreBattleSnapshot.CapturePlayer(),
                }.WithProfile(leaderProfile);

                BattleEvents.RaiseBattleRequested(ctx);
                yield return WaitUntilState(GameState.Combat, 12f);

                // 確認困難模式精英組長實戰生成並能運作數幀
                EliteEnemyAI elite = UnityEngine.Object.FindAnyObjectByType<EliteEnemyAI>();
                Check("困難模式真實進入反叛幫組長戰", elite != null && dm.IsHard);
                yield return new WaitForSeconds(0.8f);

                // 觸發真實戰敗（扣光玩家 HP → CombatStateMachine 走完整戰敗與 ExitBattle(Defeat)）
                CombatStateMachine playerCombat = UnityEngine.Object.FindAnyObjectByType<CombatStateMachine>();
                Check("找到 2D 玩家狀態機", playerCombat != null);
                playerCombat.ReceiveAttack(new AttackInfo(null, 999, false, true));

                yield return WaitUntilState(GameState.Exploration, 15f);
                RefillPoint refillAfterDefeat = UnityEngine.Object.FindAnyObjectByType<RefillPoint>();
                Check("戰敗回到戰前後，剛剛用掉的補給點自動還原成可用 1 次", refillAfterDefeat != null && !refillAfterDefeat.IsDepleted);
            }

            private IEnumerator Flow4_HardMultiEnemyBattle()
            {
                BattleEncounterProfile wildProfile = AssetDatabase.LoadAssetAtPath<BattleEncounterProfile>("Assets/Data/Encounters/Encounter_WildGrunts.asset");
                Check("載入 Encounter_WildGrunts", wildProfile != null);
                var ctx = new BattleContext
                {
                    BattleSceneName = "Battle_Wild",
                    EncounterType = EncounterType.Normal,
                    IsForced = false,
                    Snapshot = PreBattleSnapshot.CapturePlayer(),
                }.WithProfile(wildProfile);

                BattleEvents.RaiseBattleRequested(ctx);
                yield return WaitUntilState(GameState.Combat, 12f);

                BaseEnemyAI[] melees = UnityEngine.Object.FindObjectsByType<BaseEnemyAI>(FindObjectsSortMode.None);
                RangedEnemyAI[] rangeds = UnityEngine.Object.FindObjectsByType<RangedEnemyAI>(FindObjectsSortMode.None);
                Check("困難群戰生成近戰與遠程小怪", melees.Length > 0 && rangeds.Length > 0, $"melee={melees.Length}, ranged={rangeds.Length}");

                // 讓群戰真實跑 1.6 秒驗證 AI、包夾與雙軌調度無任何例外
                yield return new WaitForSeconds(1.6f);

                // 玩家站定不動，近戰怪應能真的穿過玩家形成左右包夾（最多等 12 秒）
                PlayerStats stats = CoreServices.Get<PlayerStats>();
                Transform playerRoot = UnityEngine.Object.FindAnyObjectByType<CombatStateMachine>().transform;
                stats.DebugInvincible = true;
                float startX = playerRoot.position.x;
                bool flanked = false;
                for (float waited = 0f; waited < 12f && !flanked; waited += Time.deltaTime)
                {
                    bool left = false, right = false;
                    foreach (BaseEnemyAI melee in melees)
                    {
                        if (melee == null) continue;
                        if (melee.transform.position.x < playerRoot.position.x - 1f) left = true;
                        if (melee.transform.position.x > playerRoot.position.x + 1f) right = true;
                    }
                    flanked = left && right;
                    yield return null;
                }
                stats.DebugInvincible = false;
                Check("兩隻近戰怪能形成左右包夾", flanked, $"玩家位移 {playerRoot.position.x - startX:F2}m");
                BattleEvents.RaiseRetreatRequested();
                yield return WaitUntilState(GameState.Exploration, 12f);
                Check("群戰安全撤退回探索", CoreServices.Get<GameStateManager>().CurrentState == GameState.Exploration);
            }

            private IEnumerator Flow5_HardBossAndEnding()
            {
                GameStateManager gsm = CoreServices.Get<GameStateManager>();
                BattleEncounterProfile bossProfile = AssetDatabase.LoadAssetAtPath<BattleEncounterProfile>("Assets/Data/Encounters/Encounter_SodaBoss.asset");
                Check("載入 Encounter_SodaBoss", bossProfile != null);

                var ctx = new BattleContext
                {
                    BattleSceneName = "Battle_Boss",
                    EncounterType = EncounterType.Normal,
                    IsForced = true,
                    IsFinalBattle = true,
                    VictoryStoryFlag = StoryFlagKeys.SodaBossDefeated,
                    Snapshot = PreBattleSnapshot.CapturePlayer(),
                }.WithProfile(bossProfile);

                BattleEvents.RaiseBattleRequested(ctx);
                yield return WaitUntilState(GameState.Combat, 12f);
                yield return WaitFrames(5);

                BossController boss = UnityEngine.Object.FindAnyObjectByType<BossController>();
                EnemyCombatant bossBody = boss != null ? boss.GetComponent<EnemyCombatant>() : null;
                WaterValveMechanism valve = UnityEngine.Object.FindAnyObjectByType<WaterValveMechanism>();
                CombatStateMachine playerCombat = UnityEngine.Object.FindAnyObjectByType<CombatStateMachine>();
                Check("Boss 戰單位與水閥門已就位", boss != null && bossBody != null && valve != null && playerCombat != null);

                // 驗證困難模式水閥門有效淋濕為 7.0s
                Check("困難模式水閥門淋濕秒數為 7.0s", Mathf.Approximately(valve.EffectiveWetDuration, HardBossRules.HardWetDurationSeconds), $"{valve.EffectiveWetDuration:F1}s");

                // 施加淋濕並驗證完美彈反延長淋濕 +1.5s
                bossBody.ApplyWet(valve.EffectiveWetDuration);
                yield return new WaitForSeconds(1.2f);
                float wetBeforeParry = bossBody.WetRemaining;
                bossBody.OnParried(playerCombat);
                yield return WaitFrames(2);
                Check("困難模式完美彈反延長 Boss 淋濕 +1.5s", bossBody.WetRemaining > wetBeforeParry + 1.0f, $"before={wetBeforeParry:F2}s, after={bossBody.WetRemaining:F2}s");
                yield return CaptureShot("04_hard_boss_battle.png");

                // 推進到第二階段（HP ≤ 150）→ 再推進到 25% 殘血過壓（HP ≤ 75）
                bossBody.ReceiveAttack(new AttackInfo(playerCombat, 165, false, false)); // 300 → ~141 (轉二階咆哮)
                yield return new WaitForSeconds(1.8f);
                Check("Boss 進入第二階段", boss.Phase == BossPhase.Two, $"phase={boss.Phase}, hp={bossBody.Hp}");

                bossBody.ReceiveAttack(new AttackInfo(playerCombat, 80, false, false)); // 壓進 ≤ 75 HP
                yield return WaitFrames(4);
                Check("Boss 觸發困難 25% 殘血過壓階段", boss.IsOverpressured, $"overpressure={boss.IsOverpressured}, hp={bossBody.Hp}");
                yield return new WaitForSeconds(0.9f);

                // 擊敗 Boss，驗證進入通關結算畫面且顯示「困難模式」
                bossBody.ReceiveAttack(new AttackInfo(playerCombat, 999, false, false));
                yield return WaitUntilState(GameState.Ending, 12f);
                yield return WaitFrames(5);

                EndingScreenController ending = UnityEngine.Object.FindAnyObjectByType<EndingScreenController>(FindObjectsInactive.Include);
                TMP_Text endTitle = FindField<TMP_Text>(ending, "titleText");
                TMP_Text endSummary = FindField<TMP_Text>(ending, "summaryText");
                Check("結算畫面已顯示困難模式標題與摘要",
                    ending != null && ending.IsShown && endTitle != null && endTitle.text.Contains("困難模式") && endSummary != null && endSummary.text.Contains("困難模式"),
                    $"title={endTitle?.text}");
                yield return CaptureShot("05_hard_ending_screen.png");
            }

            // ------------------------------------------------------------------ 小工具

            private IEnumerator WaitUntilState(GameState target, float timeout)
            {
                float end = Time.realtimeSinceStartup + timeout;
                while (Time.realtimeSinceStartup < end)
                {
                    bool stateOk = CoreServices.TryGet(out GameStateManager gsm) && gsm.CurrentState == target;
                    bool flowIdle = !CoreServices.TryGet(out SceneFlowController flow) || !flow.IsBusy;
                    if (stateOk && flowIdle) yield break;
                    yield return null;
                }
            }

            private IEnumerator WaitUntilSceneAndExploration(string sceneName, float timeout)
            {
                float end = Time.realtimeSinceStartup + timeout;
                while (Time.realtimeSinceStartup < end)
                {
                    bool flowIdle = !CoreServices.TryGet(out SceneFlowController flow) || !flow.IsBusy;
                    if (SceneManager.GetActiveScene().name == sceneName &&
                        CoreServices.TryGet(out GameStateManager gsm) && gsm.CurrentState == GameState.Exploration &&
                        flowIdle)
                    {
                        yield return WaitFrames(3);
                        yield break;
                    }
                    yield return null;
                }
            }

            private static IEnumerator WaitFrames(int count)
            {
                for (int i = 0; i < count; i++) yield return null;
            }

            private IEnumerator CaptureShot(string fileName)
            {
                yield return new WaitForEndOfFrame();
                string path = Path.Combine(_dir, fileName);
                ScreenCapture.CaptureScreenshot(path);
                yield return new WaitForSecondsRealtime(0.25f);
            }

            private static Button FindButtonByField(UnityEngine.Object target, string fieldName) => FindField<Button>(target, fieldName);

            private static T FindField<T>(UnityEngine.Object target, string fieldName) where T : UnityEngine.Object
            {
                if (target == null) return null;
                var so = new SerializedObject(target);
                SerializedProperty prop = so.FindProperty(fieldName);
                return prop != null ? prop.objectReferenceValue as T : null;
            }

            private void Check(string name, bool condition, string detail = "")
            {
                if (condition)
                {
                    _passed++;
                    _log.AppendLine($"[PASS] {name}" + (string.IsNullOrEmpty(detail) ? "" : $" ({detail})"));
                }
                else
                {
                    Fail(name, detail);
                }
                FlushReport();
            }

            private void Fail(string name, string detail)
            {
                _failed++;
                _log.AppendLine($"[FAIL] {name}" + (string.IsNullOrEmpty(detail) ? "" : $" ({detail})"));
                Debug.LogError($"[LiveVerify] FAIL: {name} — {detail}");
                FlushReport();
            }
        }
    }
}
