using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace EdenFall.EditorTools
{
    /// <summary>
    /// 建置後把 Noto Sans TC 的授權檔 OFL.txt 複製到執行檔旁（SIL OFL 1.1 要求隨字型附上授權）。
    /// 任何方式的 Windows 建置都會觸發（選單建置或 Build Profiles 視窗）。
    /// </summary>
    internal sealed class CopyLicenseOnBuild : IPostprocessBuildWithReport
    {
        private const string LicenseSourcePath = "Assets/Art/Fonts/OFL.txt";
        private const string LicenseFileName = "OFL.txt";

        public int callbackOrder => 0;

        public void OnPostprocessBuild(BuildReport report)
        {
            BuildTarget target = report.summary.platform;
            if (target != BuildTarget.StandaloneWindows64 && target != BuildTarget.StandaloneWindows) return;

            string outputDir = Path.GetDirectoryName(report.summary.outputPath);
            if (string.IsNullOrEmpty(outputDir)) return;

            if (!File.Exists(LicenseSourcePath))
            {
                Debug.LogError($"[CopyLicenseOnBuild] 找不到授權檔 {LicenseSourcePath}，發行資料夾缺少 {LicenseFileName}。");
                return;
            }

            string destination = Path.Combine(outputDir, LicenseFileName);
            File.Copy(LicenseSourcePath, destination, overwrite: true);
            Debug.Log($"[CopyLicenseOnBuild] 已複製 {LicenseFileName} → {destination}");
        }
    }
}
