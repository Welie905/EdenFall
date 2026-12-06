using System.Collections.Generic;
using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>
    /// 顯示與畫面設定的純計算（不碰 Screen／QualitySettings，供 EditMode 測試）：
    /// 解析度篩選、存檔解析度的有效性、VSync 與 FPS 上限換算、顯示模式對應。
    /// </summary>
    public static class DisplaySettingsMath
    {
        /// <summary>顯示模式轉為 Unity 的 <see cref="FullScreenMode"/>。</summary>
        public static FullScreenMode ToFullScreenMode(DisplayModeOption mode)
        {
            switch (mode)
            {
                case DisplayModeOption.Exclusive: return FullScreenMode.ExclusiveFullScreen;
                case DisplayModeOption.Windowed: return FullScreenMode.Windowed;
                default: return FullScreenMode.FullScreenWindow;
            }
        }

        /// <summary>VSync 開關轉為 <c>QualitySettings.vSyncCount</c>。</summary>
        public static int VSyncCount(bool vSync) => vSync ? 1 : 0;

        /// <summary>
        /// 計算 <c>Application.targetFrameRate</c>：VSync 開啟時交給 VSync（-1）；
        /// 關閉時套用 FPS 上限，0（無上限）回傳 -1。
        /// </summary>
        public static int TargetFrameRate(bool vSync, int fpsCap)
        {
            if (vSync || fpsCap <= 0) return -1;
            return fpsCap;
        }

        /// <summary>是否為 16:9（容許 1 像素的捨入誤差，例如 1366×768）。</summary>
        public static bool Is16By9(int width, int height)
        {
            if (width <= 0 || height <= 0) return false;
            return Mathf.Abs(width * 9 - height * 16) <= 16;
        }

        /// <summary>
        /// 從螢幕支援的解析度挑出設定頁可選項目：只留 16:9、去除重複（不同更新率）、由小到大排序；
        /// 原生解析度不在清單裡時補上（16:10 等螢幕仍能選回原生）。
        /// </summary>
        public static List<Vector2Int> FilterResolutions(IEnumerable<Vector2Int> available, Vector2Int native)
        {
            var result = new List<Vector2Int>();
            if (available != null)
            {
                foreach (Vector2Int r in available)
                {
                    if (!Is16By9(r.x, r.y) || r.x > native.x || r.y > native.y) continue;
                    if (!result.Contains(r)) result.Add(r);
                }
            }
            if (native.x > 0 && native.y > 0 && !result.Contains(native)) result.Add(native);
            result.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            return result;
        }

        /// <summary>
        /// 決定實際要套用的解析度：設定為原生（0）或不在可選清單中（例如換了螢幕）時回傳原生解析度。
        /// </summary>
        public static Vector2Int ResolveResolution(int width, int height, IList<Vector2Int> options, Vector2Int native)
        {
            if (width <= 0 || height <= 0) return native;
            var wanted = new Vector2Int(width, height);
            return options != null && options.Contains(wanted) ? wanted : native;
        }

        /// <summary>FPS 上限在 <see cref="SettingsData.FpsCapOptions"/> 中的索引；找不到時回傳 0。</summary>
        public static int FpsCapIndex(int fpsCap)
        {
            int index = System.Array.IndexOf(SettingsData.FpsCapOptions, fpsCap);
            return index < 0 ? 0 : index;
        }

        /// <summary>依索引取得 FPS 上限（超出範圍時夾住）。</summary>
        public static int FpsCapAt(int index)
        {
            int[] options = SettingsData.FpsCapOptions;
            return options[Mathf.Clamp(index, 0, options.Length - 1)];
        }
    }
}
