using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>主角探索動畫的 5 個繪製方向；名稱帶 Side 者圖片一律朝右，朝左時水平翻轉。</summary>
    public enum MapSpriteDirection
    {
        Back = 0,
        BackSide = 1,
        Side = 2,
        FrontSide = 3,
        Front = 4
    }

    /// <summary>
    /// 探索地圖 2D 逐幀角色的選圖規則（純邏輯，供 EditMode 測試）。
    /// </summary>
    public static class MapSpriteRules
    {
        /// <summary>
        /// 依角色朝向與鏡頭朝向（只看水平分量）決定用哪個方向的圖，以及是否水平翻轉。
        /// </summary>
        /// <param name="facing">角色在世界中的朝向。</param>
        /// <param name="cameraForward">鏡頭朝向。</param>
        /// <param name="mirrored">是否要水平翻轉（角色朝畫面左側）。</param>
        public static MapSpriteDirection Resolve(Vector3 facing, Vector3 cameraForward, out bool mirrored)
        {
            facing.y = 0f;
            cameraForward.y = 0f;
            float angle = Vector3.SignedAngle(cameraForward, facing, Vector3.up);
            var direction = (MapSpriteDirection)Mathf.RoundToInt(Mathf.Abs(angle) / 45f);
            // 正面與背面不翻轉：角度在正負 180 度附近正負號會跳動，翻轉會造成閃動。
            mirrored = angle < 0f && direction != MapSpriteDirection.Back && direction != MapSpriteDirection.Front;
            return direction;
        }

        /// <summary>
        /// 投影用圖片的水平朝向：正對光線方向，影子才會是完整人形，不會因光從側面來而變成一條線。
        /// 光線朝鏡頭照來時取反方向，避免影子的左右與畫面上的角色相反。
        /// </summary>
        /// <param name="lightForward">光線行進方向。</param>
        /// <param name="cameraForward">鏡頭朝向。</param>
        public static Quaternion ShadowRotation(Vector3 lightForward, Vector3 cameraForward)
        {
            lightForward.y = 0f;
            cameraForward.y = 0f;
            if (lightForward.sqrMagnitude < 0.0001f) lightForward = cameraForward;
            if (Vector3.Dot(lightForward, cameraForward) < 0f) lightForward = -lightForward;
            return Quaternion.LookRotation(lightForward, Vector3.up);
        }

        /// <summary>計算橫向連續圖中某一格的貼圖縮放與位移（xy＝縮放、zw＝位移）。</summary>
        /// <param name="frame">第幾格（從 0 起，超過格數會循環）。</param>
        /// <param name="frameCount">總格數。</param>
        /// <param name="mirrored">是否水平翻轉。</param>
        public static Vector4 FrameScaleOffset(int frame, int frameCount, bool mirrored)
        {
            float width = 1f / frameCount;
            int index = frame % frameCount;
            return mirrored
                ? new Vector4(-width, 1f, (index + 1) * width, 0f)
                : new Vector4(width, 1f, index * width, 0f);
        }
    }
}
