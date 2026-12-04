using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 2D 戰鬥相機取景純邏輯（不依賴場景物件，供 EditMode 測試）：
    /// 讓場地左右邊界完整入鏡所需的正交尺寸，以及跟隨時的相機中心夾值。
    /// </summary>
    public static class BattleCameraFraming
    {
        /// <summary>
        /// 讓 [<paramref name="minX"/>, <paramref name="maxX"/>] 左右各加 <paramref name="padding"/> 完整入鏡所需的正交尺寸；
        /// 不小於 <paramref name="baseSize"/>。畫面比例無效時回傳 <paramref name="baseSize"/>。
        /// </summary>
        public static float RequiredOrthoSize(float minX, float maxX, float padding, float aspect, float baseSize)
        {
            if (aspect <= 0f || maxX <= minX) return baseSize;
            float halfWidth = (maxX - minX) * 0.5f + Mathf.Max(0f, padding);
            return Mathf.Max(baseSize, halfWidth / aspect);
        }

        /// <summary>
        /// 相機中心 X：讓半寬 <paramref name="halfViewWidth"/> 的視野不超出場地；視野比場地寬時置中。
        /// </summary>
        public static float ClampCenterX(float targetX, float minX, float maxX, float halfViewWidth)
        {
            float lo = minX + halfViewWidth;
            float hi = maxX - halfViewWidth;
            return lo >= hi ? (minX + maxX) * 0.5f : Mathf.Clamp(targetX, lo, hi);
        }
    }
}
