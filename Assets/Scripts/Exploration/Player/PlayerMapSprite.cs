using System;
using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Exploration
{
    /// <summary>
    /// 主角探索外觀：在 Quad 上播放 8 方向 2D 逐幀動畫。掛在 Player3DRoot/Visuals 底下的 Quad，
    /// 只讀取玩家的朝向與速度來選圖，不影響移動與碰撞。
    /// Quad 保持直立、只跟著鏡頭水平轉，再依俯角拉高抵銷視覺壓縮；若像 NPC 那樣整片後仰，靠牆時頭會插進牆裡。
    /// </summary>
    [RequireComponent(typeof(MeshRenderer))]
    [DisallowMultipleComponent]
    public sealed class PlayerMapSprite : MonoBehaviour
    {
        /// <summary>同一動作的 5 個方向連續圖。</summary>
        [Serializable]
        private struct DirectionSet
        {
            [Tooltip("背面（往畫面上方走）。")] public Texture2D back;
            [Tooltip("斜後（往畫面右上走）。")] public Texture2D backSide;
            [Tooltip("側面（往畫面右方走）。")] public Texture2D side;
            [Tooltip("斜前（往畫面右下走）。")] public Texture2D frontSide;
            [Tooltip("正面（往畫面下方走）。")] public Texture2D front;

            public Texture2D Get(MapSpriteDirection direction)
            {
                switch (direction)
                {
                    case MapSpriteDirection.Back: return back;
                    case MapSpriteDirection.BackSide: return backSide;
                    case MapSpriteDirection.Side: return side;
                    case MapSpriteDirection.FrontSide: return frontSide;
                    default: return front;
                }
            }
        }

        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int BaseMapStId = Shader.PropertyToID("_BaseMap_ST");

        [SerializeField, Tooltip("玩家的 Rigidbody（朝向與速度來源）。")]
        private Rigidbody body;

        [SerializeField, Tooltip("只投影、不顯示的 Quad；用角色當下那格圖投出人形影子。")]
        private MeshRenderer shadowCaster;

        [SerializeField, Tooltip("待機動畫。")]
        private DirectionSet idle;

        [SerializeField, Tooltip("跑步動畫。")]
        private DirectionSet run;

        [SerializeField, Min(1), Tooltip("每張連續圖的格數。")]
        private int frameCount = 9;

        [SerializeField, Min(0.1f), Tooltip("每秒播放幾格。")]
        private float framesPerSecond = 10f;

        [SerializeField, Min(0f), Tooltip("水平速度高於此值（公尺／秒）才播跑步。")]
        private float minRunSpeed = 0.5f;

        [SerializeField, Tooltip("一格圖在世界中的寬高（公尺，含透明留白）。")]
        private Vector2 cellSize = new Vector2(1.707f, 2.133f);

        [SerializeField, Range(0f, 1f), Tooltip("腳底在一格圖中的高度比例（16 / 320 = 0.05）。")]
        private float footLine = 0.05f;

        private MeshRenderer _renderer;
        private MaterialPropertyBlock _block;
        private ExplorationController _player;
        private Light _sun;
        private float _time;
        private bool _running;

        private void Awake()
        {
            _renderer = GetComponent<MeshRenderer>();
            _block = new MaterialPropertyBlock();
            _player = body.GetComponent<ExplorationController>();
        }

        private void LateUpdate()
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            Vector3 velocity = body.linearVelocity;
            velocity.y = 0f;
            // 空中先用待機圖，等跳躍動畫交件後再補。
            bool running = _player.IsGrounded && velocity.sqrMagnitude > minRunSpeed * minRunSpeed;
            _time = running == _running ? _time + Time.deltaTime : 0f;
            _running = running;

            FaceCamera(cam.transform.eulerAngles);

            MapSpriteDirection direction = MapSpriteRules.Resolve(body.transform.forward, cam.transform.forward, out bool mirrored);
            Texture2D sheet = (running ? run : idle).Get(direction);
            if (sheet == null) return;
            _block.SetTexture(BaseMapId, sheet);
            _block.SetVector(BaseMapStId, MapSpriteRules.FrameScaleOffset((int)(_time * framesPerSecond), frameCount, mirrored));
            _renderer.SetPropertyBlock(_block);
            shadowCaster.SetPropertyBlock(_block);
            FaceShadowToSun(cam.transform.forward);
        }

        private void FaceCamera(Vector3 cameraAngles)
        {
            float height = cellSize.y / Mathf.Max(0.1f, Mathf.Cos(cameraAngles.x * Mathf.Deg2Rad));
            transform.localScale = new Vector3(cellSize.x, height, 1f);
            transform.SetPositionAndRotation(
                body.transform.position + Vector3.up * ((0.5f - footLine) * height),
                Quaternion.Euler(0f, cameraAngles.y, 0f));
        }

        private void FaceShadowToSun(Vector3 cameraForward)
        {
            // 換關時舊場景的光會被銷毀，這裡就重新找。
            if (_sun == null) _sun = FindSun();
            Transform shadow = shadowCaster.transform;
            shadow.localScale = new Vector3(cellSize.x, cellSize.y, 1f);
            shadow.SetPositionAndRotation(
                body.transform.position + Vector3.up * ((0.5f - footLine) * cellSize.y),
                MapSpriteRules.ShadowRotation(_sun != null ? _sun.transform.forward : cameraForward, cameraForward));
        }

        private static Light FindSun()
        {
            foreach (Light candidate in FindObjectsByType<Light>())
                if (candidate.type == LightType.Directional) return candidate;
            return null;
        }
    }
}
