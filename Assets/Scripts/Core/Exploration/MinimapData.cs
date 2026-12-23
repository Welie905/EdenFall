using System;
using System.Collections.Generic;
using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>小地圖圖示種類。</summary>
    public enum MinimapIconKind
    {
        /// <summary>傳送門。</summary>
        Portal,
        /// <summary>調查點。</summary>
        Investigate,
        /// <summary>平常不顯示，只在成為目前目標時出現（NPC、Boss）。</summary>
        ObjectiveOnly,
    }

    /// <summary>小地圖上的一個圖示。</summary>
    [Serializable]
    public class MinimapIcon
    {
        [Tooltip("對應的場景物件名；擷取小地圖時依此名稱更新座標。")]
        public string objectName = string.Empty;

        [Tooltip("圖示種類。")]
        public MinimapIconKind kind;

        [Tooltip("世界座標（X, Z）。")]
        public Vector2 position;

        [Tooltip("這些任務步驟（ObjectiveStep.id）進行中時，改以「目前目標」圖示顯示。")]
        public List<string> objectiveIds = new List<string>();

        [Tooltip("全部成立才顯示；空清單代表一律顯示。")]
        public List<StateCondition> visibleWhen = new List<StateCondition>();
    }

    /// <summary>一張探索地圖的小地圖資料。</summary>
    [Serializable]
    public class MinimapScene
    {
        [Tooltip("探索場景名（例：SC002_AntiqueYard）。")]
        public string sceneName = string.Empty;

        [Tooltip("俯視底圖（正方形，上方為世界 +Z）。美術可直接替換 PNG。")]
        public Texture2D image;

        [Tooltip("底圖中心的世界座標（X, Z）。")]
        public Vector2 center;

        [Tooltip("底圖邊長對應的世界公尺數。")]
        public float size = 40f;

        [Tooltip("圖示清單。")]
        public List<MinimapIcon> icons = new List<MinimapIcon>();
    }

    /// <summary>
    /// 全部探索地圖的小地圖資料。集中在一份資產，不必在各場景加元件；
    /// 地形改動後用選單「EdenFall/擷取目前場景的小地圖」更新底圖與座標。
    /// </summary>
    [CreateAssetMenu(fileName = "Minimap_", menuName = "EdenFall/Minimap Data")]
    public sealed class MinimapData : ScriptableObject
    {
        [SerializeField, Tooltip("每張探索地圖一筆。")]
        private List<MinimapScene> scenes = new List<MinimapScene>();

        /// <summary>依場景名找資料；沒有時回傳 null。</summary>
        public MinimapScene Find(string sceneName) => scenes.Find(s => s.sceneName == sceneName);

        /// <summary>世界平面座標（X, Z）換算成以 <paramref name="origin"/> 為中心的地圖像素；東在右、北在上。</summary>
        public static Vector2 WorldToMap(Vector2 world, Vector2 origin, float pixelsPerMeter) => (world - origin) * pixelsPerMeter;

#if UNITY_EDITOR
        /// <summary>取得或新增場景資料（僅供編輯器擷取工具）。</summary>
        public MinimapScene GetOrAdd(string sceneName)
        {
            MinimapScene scene = Find(sceneName);
            if (scene == null) scenes.Add(scene = new MinimapScene { sceneName = sceneName });
            return scene;
        }
#endif
    }
}