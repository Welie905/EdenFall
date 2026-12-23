using System.IO;
using System.Linq;
using EdenFall.Core;
using EdenFall.Exploration;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace EdenFall.EditorTools
{
    /// <summary>
    /// 俯拍目前開啟的探索場景，存成小地圖底圖並寫入 Minimap_Main：補上新的傳送門圖示、更新同名圖示的座標；
    /// 任務指引與顯示條件維持原設定。場景地形或傳送門位置改動後執行一次即可。
    /// </summary>
    internal static class MinimapCapture
    {
        private const string DataPath = "Assets/Data/World/Minimap_Main.asset";
        private const string ImageFolder = "Assets/Art/UI/Minimap";
        private const int ImageSize = 1024;

        [MenuItem("EdenFall/擷取目前場景的小地圖")]
        private static void Capture()
        {
            Scene scene = SceneManager.GetActiveScene();
            MinimapData data = AssetDatabase.LoadAssetAtPath<MinimapData>(DataPath);
            Renderer[] renderers = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude);
            // 傳送門、互動物、敵人由圖示表示（或刻意不顯示），不畫進底圖。
            Renderer[] hidden = renderers.Where(r => r.enabled && (r.GetComponentInParent<Portal>() != null
                || r.GetComponentInParent<Interactable>() != null || r.GetComponentInParent<ExplorationEnemy>() != null)).ToArray();
            Renderer[] shown = renderers.Except(hidden).ToArray();
            if (EditorApplication.isPlaying || data == null || SceneInfo.FindIn(scene) == null || shown.Length == 0)
            {
                Debug.LogError($"[MinimapCapture] 請在非 Play 模式開啟一個探索場景（需有 SceneInfo 與地形），並確認 {DataPath} 存在。");
                return;
            }

            string path = $"{ImageFolder}/UI_Minimap_{scene.name}.png";
            if (File.Exists(path) && !EditorUtility.DisplayDialog("擷取小地圖", $"會覆蓋現有底圖：\n{path}\n若美術已換成手繪圖，請先備份。", "覆蓋", "取消")) return;

            Bounds bounds = shown[0].bounds;
            foreach (Renderer r in shown) bounds.Encapsulate(r.bounds);
            float size = Mathf.Max(bounds.size.x, bounds.size.z);

            foreach (Renderer r in hidden) r.enabled = false;
            byte[] png;
            try { png = Render(bounds, size); }
            finally { foreach (Renderer r in hidden) r.enabled = true; }

            Directory.CreateDirectory(ImageFolder);
            File.WriteAllBytes(path, png);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = ImageSize;
            importer.SaveAndReimport();

            MinimapScene entry = data.GetOrAdd(scene.name);
            entry.image = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            entry.center = new Vector2(bounds.center.x, bounds.center.z);
            entry.size = size;
            foreach (Portal portal in Object.FindObjectsByType<Portal>(FindObjectsInactive.Include))
            {
                if (entry.icons.All(i => i.objectName != portal.name))
                    entry.icons.Add(new MinimapIcon { objectName = portal.name, kind = MinimapIconKind.Portal });
            }
            Transform[] all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include);
            foreach (MinimapIcon icon in entry.icons)
            {
                Transform target = all.FirstOrDefault(t => t.name == icon.objectName);
                if (target != null) icon.position = new Vector2(target.position.x, target.position.z);
                else Debug.LogWarning($"[MinimapCapture] {scene.name} 找不到圖示對應的物件「{icon.objectName}」，座標未更新。");
            }
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
            Debug.Log($"[MinimapCapture] {scene.name}：{size:0.#} 公尺見方，圖示 {entry.icons.Count} 個，存到 {path}");
        }

        private static byte[] Render(Bounds bounds, float size)
        {
            var target = new RenderTexture(ImageSize, ImageSize, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var go = new GameObject("MinimapCaptureCamera") { hideFlags = HideFlags.HideAndDontSave };
            RenderTexture previous = RenderTexture.active;
            try
            {
                Camera camera = go.AddComponent<Camera>();
                camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
                camera.orthographic = true;
                camera.orthographicSize = size * 0.5f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.12f, 0.12f, 0.12f, 1f);
                camera.transform.SetPositionAndRotation(new Vector3(bounds.center.x, bounds.max.y + 10f, bounds.center.z), Quaternion.Euler(90f, 0f, 0f));
                camera.farClipPlane = bounds.size.y + 20f;
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                var image = new Texture2D(ImageSize, ImageSize, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, ImageSize, ImageSize), 0, 0);
                byte[] png = image.EncodeToPNG();
                Object.DestroyImmediate(image);
                return png;
            }
            finally
            {
                RenderTexture.active = previous;
                Object.DestroyImmediate(go);
                target.Release();
                Object.DestroyImmediate(target);
            }
        }
    }
}