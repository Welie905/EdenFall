#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EdenFall.Core
{
    /// <summary>
    /// Editor 專用：載入「不在 Build Settings」的場景（例：F9 的 <c>Battle_Test</c>）。
    /// 整個類別只在 Editor 編譯，發行版與 Development Build 都沒有這條路徑。
    /// </summary>
    internal static class EditorOnlySceneLoader
    {
        /// <summary>依場景名在 Assets/ 下找出場景路徑；找不到或名稱為空時回傳 false。</summary>
        public static bool TryFindScenePath(string sceneName, out string path)
        {
            path = null;
            if (string.IsNullOrEmpty(sceneName)) return false;

            foreach (string guid in AssetDatabase.FindAssets($"t:Scene {sceneName}", new[] { "Assets" }))
            {
                string candidate = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(candidate) == sceneName)
                {
                    path = candidate;
                    return true;
                }
            }
            return false;
        }

        /// <summary>在 Play 模式中以 Additive 載入指定路徑的場景。</summary>
        public static AsyncOperation LoadAdditive(string path)
        {
            return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
        }
    }
}
#endif
