using System;
using System.Collections.Generic;
using EdenFall.Core;
using UnityEngine;
using UnityEngine.UI;

namespace EdenFall.UI
{
    /// <summary>
    /// 圓形小地圖（探索 HUD 內）：主角固定在中心、北方朝上，底圖與圖示隨主角位置移動。
    /// 目前任務目標超出範圍時貼在圓邊指出方向；不顯示敵人。沒有資料的場景自動隱藏。
    /// </summary>
    public sealed class MinimapController : MonoBehaviour
    {
        /// <summary>一種圖示的外觀。</summary>
        [Serializable]
        private struct IconStyle
        {
            [Tooltip("圖示圖片。")]
            public Sprite sprite;
            [Tooltip("顏色。")]
            public Color color;
            [Tooltip("大小（畫面像素，參考解析度 1920×1080）。")]
            public float size;
        }

        [SerializeField, Tooltip("小地圖資料。")]
        private MinimapData data;

        [SerializeField, Tooltip("整個小地圖的顯示根物件（不可是本物件）。")]
        private GameObject root;

        [SerializeField, Tooltip("底圖（錨點與軸心置中，放在圓形遮罩底下）。")]
        private RawImage mapImage;

        [SerializeField, Tooltip("圖示的父物件（錨點與軸心置中，放在圓形遮罩底下）。")]
        private RectTransform iconRoot;

        [SerializeField, Tooltip("中央的主角箭頭（圖片朝上代表面向北方）。")]
        private RectTransform playerArrow;

        [SerializeField, Tooltip("圓形半徑（畫面像素）。")]
        private float radius = 110f;

        [SerializeField, Tooltip("從中心到圓邊看得到的世界距離（公尺）。")]
        private float viewRadiusMeters = 14f;

        [SerializeField, Tooltip("傳送門圖示。")]
        private IconStyle portalStyle;

        [SerializeField, Tooltip("調查點圖示。")]
        private IconStyle investigateStyle;

        [SerializeField, Tooltip("目前任務目標圖示。")]
        private IconStyle objectiveStyle;

        private struct IconView
        {
            public RectTransform rect;
            public Vector2 world;
            public bool isObjective;
        }

        private readonly List<IconView> _views = new List<IconView>();
        private ObjectiveTracker _tracker;
        private IPlayerAvatar _avatar;
        private MinimapScene _scene;

        private float PixelsPerMeter => radius / viewRadiusMeters;

        private void Start()
        {
            CoreServices.WhenReady(Bind);
        }

        private void OnDestroy()
        {
            if (_tracker != null) _tracker.Changed -= Rebuild;
        }

        private void Bind()
        {
            if (this == null) return;
            CoreServices.TryGet(out _avatar);
            if (CoreServices.TryGet(out _tracker)) _tracker.Changed += Rebuild;
            Rebuild();
        }

        private void Rebuild()
        {
            foreach (IconView view in _views) Destroy(view.rect.gameObject);
            _views.Clear();

            _scene = _tracker != null && _avatar != null ? data.Find(_tracker.SceneName) : null;
            root.SetActive(_scene != null);
            if (_scene == null) return;

            mapImage.texture = _scene.image;
            mapImage.rectTransform.sizeDelta = Vector2.one * (_scene.size * PixelsPerMeter);

            string objectiveId = _tracker.Current != null ? _tracker.Current.id : null;
            foreach (MinimapIcon icon in _scene.icons)
            {
                bool isObjective = objectiveId != null && icon.objectiveIds.Contains(objectiveId);
                if (!isObjective && icon.kind == MinimapIconKind.ObjectiveOnly) continue;
                if (!StateConditionEvaluator.AllMet(icon.visibleWhen)) continue;
                AddIcon(icon, isObjective);
            }
            // 目標畫在最上層，不被其他圖示蓋住。
            foreach (IconView view in _views) if (view.isObjective) view.rect.SetAsLastSibling();
        }

        private void AddIcon(MinimapIcon icon, bool isObjective)
        {
            IconStyle style = isObjective ? objectiveStyle : icon.kind == MinimapIconKind.Portal ? portalStyle : investigateStyle;
            var image = new GameObject(icon.objectName, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.sprite = style.sprite;
            image.color = style.color;
            image.raycastTarget = false;
            RectTransform rect = image.rectTransform;
            rect.SetParent(iconRoot, false);
            rect.sizeDelta = Vector2.one * style.size;
            _views.Add(new IconView { rect = rect, world = icon.position, isObjective = isObjective });
        }

        private void LateUpdate()
        {
            if (_scene == null) return;
            Vector3 position = _avatar.Position;
            var player = new Vector2(position.x, position.z);
            mapImage.rectTransform.anchoredPosition = MinimapData.WorldToMap(_scene.center, player, PixelsPerMeter);
            playerArrow.localEulerAngles = new Vector3(0f, 0f, -_avatar.Yaw);
            foreach (IconView view in _views)
            {
                Vector2 offset = MinimapData.WorldToMap(view.world, player, PixelsPerMeter);
                view.rect.anchoredPosition = view.isObjective ? Vector2.ClampMagnitude(offset, radius - objectiveStyle.size * 0.5f) : offset;
            }
        }
    }
}