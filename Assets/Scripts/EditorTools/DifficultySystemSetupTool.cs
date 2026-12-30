using System;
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
    /// 難度系統一鍵接線與 EditMode 測試驗證工具（僅 Editor）：
    /// 1) 匯入設定與建立 8 個困難模式 SoundCue 資產（Assets/Data/Audio/）；
    /// 2) 接線 Player2D.prefab（EnemyCombatSfxDriver 7 個困難音效）；
    /// 3) 接線 Bootstrap.unity（DifficultyManager、ExplorationSfxDriver 補給耗盡音、PauseMenu 雙向難度切換按鈕、DifficultySelectPanel 難度選擇面板）；
    /// 4) 執行全專案 EditMode 單元測試並寫出報告。
    /// 全程透過 Unity 官方 EditorSceneManager / PrefabUtility / SerializedObject 操作，不手改 YAML 或 .meta。
    /// </summary>
    [InitializeOnLoad]
    public static class DifficultySystemSetupTool
    {
        private const string TriggerFilePath = "Library/EdenFallRunDifficultySetup.trigger";
        private const string TestOnlyTriggerPath = "Library/EdenFallRunTestsOnly.trigger";
        private const string DefaultReportPath = "Library/EdenFallEditModeTestReport.txt";
        private const string BootstrapScenePath = "Assets/Scenes/Bootstrap.unity";
        private const string Player2DPrefabPath = "Assets/Prefabs/Battle2D/Player2D.prefab";
        private const string AudioArtDir = "Assets/Art/Audio/SFX";
        private const string AudioDataDir = "Assets/Data/Audio";
        private const string MainFontPath = "Assets/Art/Fonts/Font_Main_SDF.asset";

        static DifficultySystemSetupTool()
        {
            EditorApplication.delayCall += CheckAutoTriggers;
        }

        private static void CheckAutoTriggers()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            if (File.Exists(TriggerFilePath))
            {
                string reportPath = ReadReportPathOrDefault(TriggerFilePath);
                try { File.Delete(TriggerFilePath); } catch { /* ignore */ }
                RunSetupAndTests(reportPath);
            }
            else if (File.Exists(TestOnlyTriggerPath))
            {
                string reportPath = ReadReportPathOrDefault(TestOnlyTriggerPath);
                try { File.Delete(TestOnlyTriggerPath); } catch { /* ignore */ }
                RunAllEditModeTests(reportPath);
            }
        }

        private static string ReadReportPathOrDefault(string triggerPath)
        {
            try
            {
                string text = File.ReadAllText(triggerPath).Trim();
                return string.IsNullOrEmpty(text) ? DefaultReportPath : text;
            }
            catch
            {
                return DefaultReportPath;
            }
        }

        /// <summary>選單入口：完成所有難度系統接線並執行全部 EditMode 測試。</summary>
        [MenuItem("EdenFall/難度系統/一鍵接線並執行全部 EditMode 測試")]
        public static void RunSetupAndTestsMenu()
        {
            RunSetupAndTests(DefaultReportPath);
        }

        /// <summary>選單入口：只執行全專案 EditMode 測試。</summary>
        [MenuItem("EdenFall/難度系統/執行全部 EditMode 測試")]
        public static void RunTestsOnlyMenu()
        {
            RunAllEditModeTests(DefaultReportPath);
        }

        private static void RunSetupAndTests(string reportPath)
        {
            Debug.Log("[DifficultySetup] 開始執行難度系統自動化接線...");
            try
            {
                Dictionary<string, SoundCue> cues = CreateOrUpdateHardSoundCues();
                WirePlayer2DPrefab(cues);
                WireBootstrapScene(cues);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[DifficultySetup] 接線完成，開始執行全專案 EditMode 測試...");
                RunAllEditModeTests(reportPath);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                WriteReport(reportPath, $"SETUP_ERROR\n{ex}");
            }
        }

        // ------------------------------------------------------------------ 1. 音效匯入與 SoundCue

        private readonly struct SfxSpec
        {
            public readonly string Name;
            public readonly float Volume;
            public readonly float PitchMin;
            public readonly float PitchMax;
            public readonly float MaxDuration;
            public readonly float SpatialBlend;

            public SfxSpec(string name, float volume, float pitchMin, float pitchMax, float maxDuration, float spatialBlend)
            {
                Name = name;
                Volume = volume;
                PitchMin = pitchMin;
                PitchMax = pitchMax;
                MaxDuration = maxDuration;
                SpatialBlend = spatialBlend;
            }
        }

        private static readonly SfxSpec[] HardSfxSpecs =
        {
            new SfxSpec("SFX_Hard_ComboTelegraph", 0.85f, 0.96f, 1.05f, 0.35f, 0f),
            new SfxSpec("SFX_Hard_RangedBurst", 0.85f, 0.97f, 1.04f, 0.40f, 0f),
            new SfxSpec("SFX_Hard_ShieldBash", 0.95f, 0.95f, 1.02f, 0.55f, 0f),
            new SfxSpec("SFX_Hard_DoubleDash", 0.90f, 0.97f, 1.03f, 0.65f, 0f),
            new SfxSpec("SFX_Hard_BossComboRed", 0.95f, 0.96f, 1.02f, 0.80f, 0f),
            new SfxSpec("SFX_Hard_BossOverpressure", 0.95f, 0.95f, 1.00f, 0.95f, 0f),
            new SfxSpec("SFX_Hard_WetExtended", 0.90f, 0.98f, 1.05f, 0.55f, 0f),
            new SfxSpec("SFX_Explore_RefillDepleted", 0.85f, 0.95f, 1.02f, 0.60f, 0f),
        };

        private static Dictionary<string, SoundCue> CreateOrUpdateHardSoundCues()
        {
            var result = new Dictionary<string, SoundCue>(StringComparer.Ordinal);
            foreach (SfxSpec spec in HardSfxSpecs)
            {
                string wavPath = $"{AudioArtDir}/{spec.Name}.wav";
                if (AssetImporter.GetAtPath(wavPath) is AudioImporter importer)
                {
                    bool dirty = false;
                    if (!importer.forceToMono)
                    {
                        importer.forceToMono = true;
                        dirty = true;
                    }
                    AudioImporterSampleSettings sample = importer.defaultSampleSettings;
                    if (sample.loadType != AudioClipLoadType.DecompressOnLoad)
                    {
                        sample.loadType = AudioClipLoadType.DecompressOnLoad;
                        importer.defaultSampleSettings = sample;
                        dirty = true;
                    }
                    if (dirty) importer.SaveAndReimport();
                }

                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(wavPath);
                if (clip == null)
                {
                    Debug.LogWarning($"[DifficultySetup] 找不到音檔：{wavPath}");
                    continue;
                }

                string cuePath = $"{AudioDataDir}/{spec.Name}.asset";
                SoundCue cue = AssetDatabase.LoadAssetAtPath<SoundCue>(cuePath);
                if (cue == null)
                {
                    cue = ScriptableObject.CreateInstance<SoundCue>();
                    AssetDatabase.CreateAsset(cue, cuePath);
                }

                var so = new SerializedObject(cue);
                SerializedProperty clipsProp = so.FindProperty("clips");
                clipsProp.arraySize = 1;
                clipsProp.GetArrayElementAtIndex(0).objectReferenceValue = clip;
                so.FindProperty("volume").floatValue = spec.Volume;
                so.FindProperty("pitchMin").floatValue = spec.PitchMin;
                so.FindProperty("pitchMax").floatValue = spec.PitchMax;
                so.FindProperty("minInterval").floatValue = 0.05f;
                so.FindProperty("spatialBlend").floatValue = spec.SpatialBlend;
                so.FindProperty("maxDuration").floatValue = spec.MaxDuration;
                so.FindProperty("fadeOutDuration").floatValue = 0.08f;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(cue);

                result[spec.Name] = cue;
            }
            return result;
        }

        // ------------------------------------------------------------------ 2. Player2D.prefab

        private static void WirePlayer2DPrefab(Dictionary<string, SoundCue> cues)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(Player2DPrefabPath);
            if (root == null)
            {
                Debug.LogError($"[DifficultySetup] 無法開啟 Prefab：{Player2DPrefabPath}");
                return;
            }
            try
            {
                EnemyCombatSfxDriver driver = root.GetComponentInChildren<EnemyCombatSfxDriver>(true);
                if (driver == null)
                {
                    Debug.LogWarning("[DifficultySetup] Player2D.prefab 找不到 EnemyCombatSfxDriver。");
                    return;
                }
                var so = new SerializedObject(driver);
                AssignCue(so, "hardComboTelegraphCue", cues, "SFX_Hard_ComboTelegraph");
                AssignCue(so, "hardRangedBurstCue", cues, "SFX_Hard_RangedBurst");
                AssignCue(so, "hardShieldBashCue", cues, "SFX_Hard_ShieldBash");
                AssignCue(so, "hardDoubleDashCue", cues, "SFX_Hard_DoubleDash");
                AssignCue(so, "hardBossComboRedCue", cues, "SFX_Hard_BossComboRed");
                AssignCue(so, "hardBossOverpressureCue", cues, "SFX_Hard_BossOverpressure");
                AssignCue(so, "hardWetExtendedCue", cues, "SFX_Hard_WetExtended");
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, Player2DPrefabPath);
                Debug.Log("[DifficultySetup] 已完成 Player2D.prefab 困難音效接線。");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void AssignCue(SerializedObject so, string propName, Dictionary<string, SoundCue> cues, string cueKey)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null && cues.TryGetValue(cueKey, out SoundCue cue))
            {
                prop.objectReferenceValue = cue;
            }
        }

        // ------------------------------------------------------------------ 3. Bootstrap.unity

        private static void WireBootstrapScene(Dictionary<string, SoundCue> cues)
        {
            Scene bootstrap = SceneManager.GetSceneByPath(BootstrapScenePath);
            bool openedAdditively = false;
            if (!bootstrap.isLoaded)
            {
                bootstrap = EditorSceneManager.OpenScene(BootstrapScenePath, OpenSceneMode.Additive);
                openedAdditively = true;
            }

            // 3a. DifficultyManager（掛在 GameBootstrap 同物件上）
            DifficultyManager difficultyManager = FindInScene<DifficultyManager>(bootstrap);
            if (difficultyManager == null)
            {
                GameBootstrap gameBootstrap = FindInScene<GameBootstrap>(bootstrap);
                if (gameBootstrap != null)
                {
                    difficultyManager = gameBootstrap.gameObject.AddComponent<DifficultyManager>();
                    Debug.Log("[DifficultySetup] 已於 Bootstrap 的 GameBootstrap 加上 DifficultyManager。");
                }
            }

            // 3b. ExplorationSfxDriver 補接 refillDepletedCue
            ExplorationSfxDriver exploreSfx = FindInScene<ExplorationSfxDriver>(bootstrap);
            if (exploreSfx != null && cues.TryGetValue("SFX_Explore_RefillDepleted", out SoundCue depletedCue))
            {
                var so = new SerializedObject(exploreSfx);
                SerializedProperty prop = so.FindProperty("refillDepletedCue");
                if (prop != null)
                {
                    prop.objectReferenceValue = depletedCue;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            SoundCue clickCue = AssetDatabase.LoadAssetAtPath<SoundCue>($"{AudioDataDir}/SFX_UI_Click.asset");
            SoundCue hoverCue = AssetDatabase.LoadAssetAtPath<SoundCue>($"{AudioDataDir}/SFX_UI_Hover.asset");
            TMP_FontAsset mainFont = FindMainFont(bootstrap);

            // 3c. PauseMenuController 加上雙向難度切換按鈕
            PauseMenuController pauseMenu = FindInScene<PauseMenuController>(bootstrap);
            if (pauseMenu != null)
            {
                WirePauseDifficultyButton(pauseMenu, clickCue, hoverCue);
            }

            // 3d. DifficultySelectPanel（建立在與 LoadSavePanel 相同的常駐 Canvas 下）
            DifficultySelectPanel existingPanel = FindInScene<DifficultySelectPanel>(bootstrap);
            if (existingPanel == null)
            {
                LoadSavePanel loadPanel = FindInScene<LoadSavePanel>(bootstrap);
                Transform canvasParent = loadPanel != null ? loadPanel.transform.parent : (pauseMenu != null ? pauseMenu.transform.parent : null);
                if (canvasParent != null)
                {
                    CreateDifficultySelectPanel(canvasParent, mainFont, clickCue, hoverCue);
                    Debug.Log("[DifficultySetup] 已於 Bootstrap 常駐 Canvas 建立 DifficultySelectPanel。");
                }
            }
            else
            {
                // 確保背景遮罩夠實，避免標題按鈕透出
                Image dimImg = existingPanel.GetComponent<Image>();
                if (dimImg != null) dimImg.color = new Color(0.05f, 0.07f, 0.10f, 0.96f);
                Transform boxTr = existingPanel.transform.Find("DialogBox");
                Image boxImg = boxTr != null ? boxTr.GetComponent<Image>() : null;
                if (boxImg != null) boxImg.color = new Color(0.11f, 0.14f, 0.19f, 1.0f);
            }

            EditorSceneManager.MarkSceneDirty(bootstrap);
            EditorSceneManager.SaveScene(bootstrap);
            Debug.Log("[DifficultySetup] 已儲存 Bootstrap.unity。");

            if (openedAdditively)
            {
                EditorSceneManager.CloseScene(bootstrap, true);
            }
        }

        private static void WirePauseDifficultyButton(PauseMenuController pauseMenu, SoundCue clickCue, SoundCue hoverCue)
        {
            var so = new SerializedObject(pauseMenu);
            SerializedProperty diffBtnProp = so.FindProperty("difficultyToggleButton");
            SerializedProperty diffLabelProp = so.FindProperty("difficultyToggleLabel");
            if (diffBtnProp.objectReferenceValue != null) return;

            Button templateBtn = so.FindProperty("settingsButton")?.objectReferenceValue as Button;
            if (templateBtn == null) return;

            GameObject clone = UnityEngine.Object.Instantiate(templateBtn.gameObject, templateBtn.transform.parent);
            clone.name = "DifficultyToggleButton";
            clone.transform.SetSiblingIndex(templateBtn.transform.GetSiblingIndex());

            Button btn = clone.GetComponent<Button>();
            TMP_Text label = clone.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = "難度：一般模式（點擊切換）";
            AttachButtonSfx(clone, clickCue, hoverCue);

            diffBtnProp.objectReferenceValue = btn;
            diffLabelProp.objectReferenceValue = label;
            so.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log("[DifficultySetup] 已於暫停選單建立並接線 DifficultyToggleButton。");
        }

        private static void CreateDifficultySelectPanel(Transform canvasParent, TMP_FontAsset font, SoundCue clickCue, SoundCue hoverCue)
        {
            GameObject root = new GameObject("DifficultySelectPanel", typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(DifficultySelectPanel));
            root.transform.SetParent(canvasParent, false);
            RectTransform rootRect = root.GetComponent<RectTransform>();
            StretchFull(rootRect);
            Image dim = root.GetComponent<Image>();
            dim.color = new Color(0.05f, 0.07f, 0.10f, 0.96f);

            // 中央卡片框
            GameObject box = CreateUiObject("DialogBox", root.transform);
            RectTransform boxRect = box.GetComponent<RectTransform>();
            boxRect.anchorMin = new Vector2(0.5f, 0.5f);
            boxRect.anchorMax = new Vector2(0.5f, 0.5f);
            boxRect.sizeDelta = new Vector2(960f, 560f);
            Image boxBg = box.AddComponent<Image>();
            boxBg.color = new Color(0.11f, 0.14f, 0.19f, 1.0f);

            // 標題
            TMP_Text titleText = CreateText("TitleText", box.transform, font, "選擇難度", 36, TextAlignmentOptions.Center, Color.white);
            RectTransform titleRect = titleText.rectTransform;
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = new Vector2(1f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.anchoredPosition = new Vector2(0f, -26f);
            titleRect.sizeDelta = new Vector2(-40f, 54f);

            // 左卡：一般模式
            CreateDifficultyCard(
                box.transform, "NormalCard", new Vector2(-220f, 10f),
                new Color(0.18f, 0.24f, 0.30f, 1f), new Color(0.24f, 0.34f, 0.42f, 1f),
                "一般模式",
                "原版節奏體驗完整劇情\n敵人依標準招式出招\n探索補給點可無限次使用",
                "選擇一般模式", font, clickCue, hoverCue,
                out Button normalBtn, out TMP_Text normalDesc, out Image normalArt);

            // 右卡：困難模式
            CreateDifficultyCard(
                box.transform, "HardCard", new Vector2(220f, 10f),
                new Color(0.29f, 0.14f, 0.16f, 1f), new Color(0.45f, 0.18f, 0.20f, 1f),
                "困難模式",
                "敵人狀態機升級、會變招與協同壓迫\n敵人傷害提高，玩家數值不變\n每個補給點僅限一次（戰敗重生還原）",
                "挑戰困難模式", font, clickCue, hoverCue,
                out Button hardBtn, out TMP_Text hardDesc, out Image hardArt);

            // 返回按鈕
            Button backBtn = CreateStyledButton("BackButton", box.transform, font, "返回",
                new Vector2(0f, -230f), new Vector2(220f, 48f),
                new Color(0.26f, 0.29f, 0.34f, 1f), Color.white, clickCue, hoverCue);

            // 接線 DifficultySelectPanel
            DifficultySelectPanel panel = root.GetComponent<DifficultySelectPanel>();
            var so = new SerializedObject(panel);
            so.FindProperty("titleText").objectReferenceValue = titleText;
            so.FindProperty("normalButton").objectReferenceValue = normalBtn;
            so.FindProperty("normalDescriptionText").objectReferenceValue = normalDesc;
            so.FindProperty("normalArtworkSlot").objectReferenceValue = normalArt;
            so.FindProperty("hardButton").objectReferenceValue = hardBtn;
            so.FindProperty("hardDescriptionText").objectReferenceValue = hardDesc;
            so.FindProperty("hardArtworkSlot").objectReferenceValue = hardArt;
            so.FindProperty("backButton").objectReferenceValue = backBtn;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateDifficultyCard(
            Transform parent, string cardName, Vector2 anchoredPos,
            Color cardColor, Color buttonColor,
            string header, string description, string buttonLabel,
            TMP_FontAsset font, SoundCue clickCue, SoundCue hoverCue,
            out Button button, out TMP_Text descText, out Image artworkSlot)
        {
            GameObject card = CreateUiObject(cardName, parent);
            RectTransform cardRect = card.GetComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.5f, 0.5f);
            cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            cardRect.anchoredPosition = anchoredPos;
            cardRect.sizeDelta = new Vector2(400f, 360f);
            Image bg = card.AddComponent<Image>();
            bg.color = cardColor;

            // 預留立繪／底圖插槽（供 UI 組替換）
            GameObject artGo = CreateUiObject(cardName + "_ArtworkSlot", card.transform);
            RectTransform artRect = artGo.GetComponent<RectTransform>();
            artRect.anchorMin = new Vector2(0.5f, 1f);
            artRect.anchorMax = new Vector2(0.5f, 1f);
            artRect.pivot = new Vector2(0.5f, 1f);
            artRect.anchoredPosition = new Vector2(0f, -16f);
            artRect.sizeDelta = new Vector2(360f, 92f);
            artworkSlot = artGo.AddComponent<Image>();
            artworkSlot.color = new Color(1f, 1f, 1f, 0.08f);

            TMP_Text headerText = CreateText("Header", artGo.transform, font, header, 30, TextAlignmentOptions.Center, Color.white);
            StretchFull(headerText.rectTransform);

            descText = CreateText("Description", card.transform, font, description, 20, TextAlignmentOptions.TopLeft, new Color(0.92f, 0.94f, 0.97f, 1f));
            RectTransform descRect = descText.rectTransform;
            descRect.anchorMin = new Vector2(0.5f, 0.5f);
            descRect.anchorMax = new Vector2(0.5f, 0.5f);
            descRect.anchoredPosition = new Vector2(0f, -18f);
            descRect.sizeDelta = new Vector2(348f, 148f);

            button = CreateStyledButton(cardName + "_Button", card.transform, font, buttonLabel,
                new Vector2(0f, -138f), new Vector2(320f, 52f), buttonColor, Color.white, clickCue, hoverCue);
        }

        private static Button CreateStyledButton(
            string name, Transform parent, TMP_FontAsset font, string label,
            Vector2 anchoredPos, Vector2 size, Color bgColor, Color textColor,
            SoundCue clickCue, SoundCue hoverCue)
        {
            GameObject go = CreateUiObject(name, parent);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;
            Image img = go.AddComponent<Image>();
            img.color = bgColor;
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = img;

            TMP_Text txt = CreateText("Label", go.transform, font, label, 22, TextAlignmentOptions.Center, textColor);
            StretchFull(txt.rectTransform);
            AttachButtonSfx(go, clickCue, hoverCue);
            return btn;
        }

        private static void AttachButtonSfx(GameObject go, SoundCue clickCue, SoundCue hoverCue)
        {
            UiButtonSfx sfx = go.GetComponent<UiButtonSfx>();
            if (sfx == null) sfx = go.AddComponent<UiButtonSfx>();
            var so = new SerializedObject(sfx);
            if (clickCue != null) so.FindProperty("clickCue").objectReferenceValue = clickCue;
            if (hoverCue != null) so.FindProperty("hoverCue").objectReferenceValue = hoverCue;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static TMP_Text CreateText(string name, Transform parent, TMP_FontAsset font, string content, float fontSize, TextAlignmentOptions align, Color color)
        {
            GameObject go = CreateUiObject(name, parent);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.alignment = align;
            tmp.color = color;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            return tmp;
        }

        private static GameObject CreateUiObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void StretchFull(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static TMP_FontAsset FindMainFont(Scene bootstrap)
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(MainFontPath);
            if (font != null) return font;
            TMP_Text existing = FindInScene<TMP_Text>(bootstrap);
            return existing != null ? existing.font : TMP_Settings.defaultFontAsset;
        }

        private static T FindInScene<T>(Scene scene) where T : Component
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                T found = root.GetComponentInChildren<T>(true);
                if (found != null) return found;
            }
            return null;
        }

        // ------------------------------------------------------------------ 4. 全專案 EditMode 測試

        private static void RunAllEditModeTests(string reportPath)
        {
            var collector = new TestResultCollector();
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

            string report = collector.BuildReport();
            WriteReport(reportPath, report);
            Debug.Log($"[DifficultySetup] EditMode 測試結果：PASS={collector.PassCount} / FAIL={collector.FailCount} / SKIP={collector.SkipCount}");
            if (collector.FailCount > 0) Debug.LogError($"[DifficultySetup] 失敗測試：\n{report}");
        }

        private static void WriteReport(string path, string content)
        {
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(path, content, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[DifficultySetup] 無法寫入測試報告 {path}：{ex.Message}");
            }
        }

        private sealed class TestResultCollector : ICallbacks
        {
            public int PassCount { get; private set; }
            public int FailCount { get; private set; }
            public int SkipCount { get; private set; }
            private readonly List<string> _failures = new List<string>();

            public void RunStarted(ITestAdaptor testsToRun) { }

            public void RunFinished(ITestResultAdaptor result)
            {
                PassCount = result.PassCount;
                FailCount = result.FailCount;
                SkipCount = result.SkipCount;
            }

            public void TestStarted(ITestAdaptor test) { }

            public void TestFinished(ITestResultAdaptor result)
            {
                if (!result.Test.IsSuite && result.TestStatus == TestStatus.Failed)
                {
                    _failures.Add($"{result.FullName}: {result.Message}");
                }
            }

            public string BuildReport()
            {
                var sb = new StringBuilder();
                sb.AppendLine($"TOTAL={PassCount + FailCount + SkipCount} PASS={PassCount} FAIL={FailCount} SKIP={SkipCount}");
                foreach (string f in _failures) sb.AppendLine("FAIL: " + f);
                return sb.ToString();
            }
        }
    }
}
