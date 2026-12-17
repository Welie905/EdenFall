using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace EdenFall.Core
{
    /// <summary>
    /// 靜態字型字集的純邏輯：從資產原始文字抽出非 ASCII 字、找出字集缺少的字、合併字集。
    /// 供「重新烘焙主字型」選單與漏字測試共用，確保兩邊判定一致。
    /// </summary>
    public static class CharsetRules
    {
        /// <summary>掃描文字資產時要涵蓋的資料夾（對話、場景、Prefab、程式內字串）。</summary>
        public static readonly string[] ScanRoots = { "Assets/Data", "Assets/Scenes", "Assets/Prefabs", "Assets/Scripts" };

        /// <summary>掃描的副檔名。</summary>
        public static readonly string[] ScanExtensions = { ".asset", ".unity", ".prefab", ".cs" };

        private static readonly Regex UnicodeEscape = new Regex(@"\\u([0-9a-fA-F]{4})");

        /// <summary>
        /// 抽出文字中所有非 ASCII 的字（Unity YAML 會把中文寫成 \uXXXX，先還原）。略過代理字元與 BOM。
        /// </summary>
        public static HashSet<char> ExtractNonAscii(string raw)
        {
            var set = new HashSet<char>();
            if (string.IsNullOrEmpty(raw)) return set;
            string text = UnicodeEscape.Replace(raw, m => ((char)System.Convert.ToInt32(m.Groups[1].Value, 16)).ToString());
            foreach (char c in text)
            {
                if (c <= 0x7F || char.IsSurrogate(c) || c == '﻿' || char.IsControl(c)) continue;
                set.Add(c);
            }
            return set;
        }

        /// <summary>回傳 used 之中、charset 沒有的字（依碼位排序）；全部涵蓋時回傳空字串。</summary>
        public static string Missing(IEnumerable<char> used, string charset)
        {
            var have = new HashSet<char>(charset ?? string.Empty);
            var missing = new SortedSet<char>();
            foreach (char c in used)
                if (!have.Contains(c)) missing.Add(c);
            var sb = new StringBuilder(missing.Count);
            foreach (char c in missing) sb.Append(c);
            return sb.ToString();
        }

        /// <summary>把 extra 併入 charset，回傳依碼位排序、不重複的新字集。</summary>
        public static string Merge(string charset, IEnumerable<char> extra)
        {
            var all = new SortedSet<char>(charset ?? string.Empty);
            foreach (char c in extra) all.Add(c);
            var sb = new StringBuilder(all.Count);
            foreach (char c in all) sb.Append(c);
            return sb.ToString();
        }
    }
}
