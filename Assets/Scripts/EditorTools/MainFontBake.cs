using System.Collections.Generic;
using System.IO;
using System.Linq;
using EdenFall.Core;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace EdenFall.EditorTools
{
    /// <summary>
    /// 主字型烘焙選單：掃描專案文字，把新出現的字併入 Charset_Main.txt，
    /// 再把 Font_Main_SDF 重建為 Static 字圖（同一個資產、GUID 不變），並確保掛著 Dynamic 備援字型。
    /// 正式文本進來、或漏字測試失敗時執行一次即可。
    /// </summary>
    internal static class MainFontBake
    {
        private const string MainPath = "Assets/Art/Fonts/Font_Main_SDF.asset";
        private const string FallbackPath = "Assets/Art/Fonts/Font_Main_SDF_Fallback.asset";
        private const string CharsetPath = "Assets/Art/Fonts/Charset/Charset_Main.txt";
        private const int PointSize = 40;
        private const int Padding = 5;
        private const int AtlasSize = 4096;

        [MenuItem("EdenFall/重新烘焙主字型")]
        private static void Bake()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[MainFontBake] Play 模式中不能烘焙。");
                return;
            }

            var used = new HashSet<char>();
            foreach (string root in CharsetRules.ScanRoots.Where(Directory.Exists))
            foreach (string file in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories))
            {
                if (!CharsetRules.ScanExtensions.Contains(Path.GetExtension(file))) continue;
                used.UnionWith(CharsetRules.ExtractNonAscii(File.ReadAllText(file)));
            }

            string charset = File.Exists(CharsetPath) ? File.ReadAllText(CharsetPath) : string.Empty;
            string added = CharsetRules.Missing(used, charset);
            charset = CharsetRules.Merge(charset, used);
            File.WriteAllText(CharsetPath, charset);

            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(MainPath);
            if (font == null)
            {
                Debug.LogError($"[MainFontBake] 找不到 {MainPath}。");
                return;
            }

            // Static 字型會清掉來源字型引用（發行版不帶原始字型檔），只留 GUID，從 GUID 找回。
            var so = new SerializedObject(font);
            Font source = font.sourceFontFile;
            if (source == null)
                source = AssetDatabase.LoadAssetAtPath<Font>(AssetDatabase.GUIDToAssetPath(so.FindProperty("m_SourceFontFileGUID").stringValue));
            if (source == null)
            {
                Debug.LogError($"[MainFontBake] {MainPath} 找不到來源字型檔。");
                return;
            }

            FontEngine.InitializeFontEngine();
            FontEngine.LoadFontFace(source, PointSize);
            font.faceInfo = FontEngine.GetFaceInfo();
            so.Update();
            so.FindProperty("m_SourceFontFile").objectReferenceValue = source;

            so.FindProperty("m_AtlasWidth").intValue = AtlasSize;
            so.FindProperty("m_AtlasHeight").intValue = AtlasSize;
            so.FindProperty("m_AtlasPadding").intValue = Padding;
            so.FindProperty("m_IsMultiAtlasTexturesEnabled").boolValue = true;
            so.FindProperty("m_ClearDynamicDataOnBuild").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();

            font.atlasPopulationMode = AtlasPopulationMode.Dynamic;
            font.ClearFontAssetData(false);
            font.TryAddCharacters(charset, out string notInFont);
            font.atlasPopulationMode = AtlasPopulationMode.Static;

            Material mat = font.material;
            mat.SetFloat(ShaderUtilities.ID_GradientScale, Padding + 1);
            mat.SetFloat(ShaderUtilities.ID_TextureWidth, AtlasSize);
            mat.SetFloat(ShaderUtilities.ID_TextureHeight, AtlasSize);

            var fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FallbackPath);
            if (fallback != null && (font.fallbackFontAssetTable == null || !font.fallbackFontAssetTable.Contains(fallback)))
                font.fallbackFontAssetTable = new List<TMP_FontAsset> { fallback };

            EditorUtility.SetDirty(mat);
            foreach (Texture2D tex in font.atlasTextures) EditorUtility.SetDirty(tex);
            EditorUtility.SetDirty(font);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(CharsetPath);

            Debug.Log($"[MainFontBake] 完成：{font.characterTable.Count} 字、{font.atlasTextures.Length} 張字圖；" +
                      $"新增 {added.Length} 字「{added}」；來源字型沒有的字 {(notInFont ?? string.Empty).Length} 個「{notInFont}」。");
        }
    }
}
