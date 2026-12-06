using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace EdenFall.EditorTools
{
    /// <summary>
    /// 發行版建置選單：固定以「非 Development Build」建出 Windows 64-bit 執行檔，
    /// 不受本機 Build Profiles 視窗勾選狀態影響（該勾選存在 Library/，不進 Git）。
    /// 輸出到專案根目錄 Builds/Release/EdenFall_&lt;版本號&gt;/（已在 .gitignore）。
    /// </summary>
    internal static class ReleaseBuild
    {
        private const string OutputRoot = "Builds/Release";

        [MenuItem("EdenFall/建置發行版（Windows 64-bit）")]
        private static void BuildWindowsRelease()
        {
            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                Debug.LogError("[ReleaseBuild] Build Settings 沒有啟用的場景，取消建置。");
                return;
            }

            ScriptingImplementation backend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone);
            if (backend != ScriptingImplementation.Mono2x)
            {
                Debug.LogWarning($"[ReleaseBuild] 目前 Standalone 編譯後端為 {backend}，與 docs 決定的 Mono 不同（只提醒，不自動修改）。");
            }

            string folder = $"{OutputRoot}/{PlayerSettings.productName}_{PlayerSettings.bundleVersion}";
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = $"{folder}/{PlayerSettings.productName}.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[ReleaseBuild] 建置成功：{summary.outputPath}（{summary.totalSize / (1024f * 1024f):F1} MB，{summary.totalTime.TotalSeconds:F0} 秒，場景 {scenes.Length} 個）");
                EditorUtility.RevealInFinder(Path.GetFullPath(summary.outputPath));
            }
            else
            {
                Debug.LogError($"[ReleaseBuild] 建置結果 {summary.result}，錯誤 {summary.totalErrors} 個；詳見 Console。");
            }
        }
    }
}
