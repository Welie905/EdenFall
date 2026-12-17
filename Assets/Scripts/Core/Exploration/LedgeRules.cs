using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>
    /// 3D 玩家掛在平台邊緣時的外推規則（純邏輯，供 EditMode 測試）。
    /// 腳下有東西但地面判定沒命中，代表身體只有邊緣架在箱角上；此時往遠離接觸點的水平方向推開，避免卡在半空。
    /// </summary>
    public static class LedgeRules
    {
        /// <summary>
        /// 計算外推的水平速度。上升中、或接觸點幾乎在正下方時不推（回傳零向量）。
        /// </summary>
        /// <param name="bodyCenter">玩家碰撞體中心。</param>
        /// <param name="contactPoint">腳下接觸點。</param>
        /// <param name="verticalVelocity">目前垂直速度；大於 0 代表正在起跳上升。</param>
        /// <param name="pushSpeed">外推速度（公尺／秒）；0 以下視為關閉。</param>
        public static Vector3 PushVelocity(Vector3 bodyCenter, Vector3 contactPoint, float verticalVelocity, float pushSpeed)
        {
            if (pushSpeed <= 0f || verticalVelocity > 0.01f) return Vector3.zero;
            Vector3 away = bodyCenter - contactPoint;
            away.y = 0f;
            if (away.sqrMagnitude < 0.0001f) return Vector3.zero;
            return away.normalized * pushSpeed;
        }
    }
}
