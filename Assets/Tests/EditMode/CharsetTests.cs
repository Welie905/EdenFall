using System.Collections.Generic;
using System.IO;
using System.Linq;
using EdenFall.Core;
using NUnit.Framework;

namespace EdenFall.Tests.EditMode
{
    /// <summary>
    /// 靜態主字型的字集：純邏輯（抽字、缺字、合併），以及專案文字全部在 Charset_Main.txt 之內。
    /// 後者失敗代表有新文字用到沒烘焙的字：執行選單「EdenFall/重新烘焙主字型」。
    /// </summary>
    public class CharsetTests
    {
        private const string CharsetPath = "Assets/Art/Fonts/Charset/Charset_Main.txt";

        [Test]
        public void ExtractNonAscii_DecodesYamlEscapesAndSkipsAscii()
        {
            HashSet<char> set = CharsetRules.ExtractNonAscii("text: \"\\u4F60\\u597D\" abc 世界\n");
            CollectionAssert.AreEquivalent(new[] { '你', '好', '世', '界' }, set);
        }

        [Test]
        public void Missing_ReturnsSortedCharsNotInCharset()
        {
            Assert.AreEqual("乙甲", CharsetRules.Missing(new[] { '甲', '乙', '丙' }, "丙"));
            Assert.AreEqual(string.Empty, CharsetRules.Missing(new[] { '丙' }, "丙"));
        }

        [Test]
        public void Merge_AddsWithoutDuplicates()
        {
            Assert.AreEqual("丙乙", CharsetRules.Merge("丙", new[] { '乙', '丙' }));
        }

        [Test]
        public void ProjectText_AllCoveredByMainCharset()
        {
            Assert.IsTrue(File.Exists(CharsetPath), $"缺少 {CharsetPath}");
            var used = new HashSet<char>();
            foreach (string root in CharsetRules.ScanRoots.Where(Directory.Exists))
            foreach (string file in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories))
                if (CharsetRules.ScanExtensions.Contains(Path.GetExtension(file)))
                    used.UnionWith(CharsetRules.ExtractNonAscii(File.ReadAllText(file)));

            string missing = CharsetRules.Missing(used, File.ReadAllText(CharsetPath));
            Assert.IsEmpty(missing, $"主字型沒烘焙到這些字：「{missing}」。請執行選單「EdenFall/重新烘焙主字型」。");
        }
    }
}
