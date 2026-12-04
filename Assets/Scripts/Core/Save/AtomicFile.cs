using System.IO;
using System.Text;

namespace EdenFall.Core
{
    /// <summary>
    /// 原子寫入工具：先寫 <c>.tmp</c> 並 Flush 到磁碟，成功後才取代目標檔，
    /// 寫到一半當機時目標檔保持舊內容。存檔與 settings.json 共用。
    /// </summary>
    public static class AtomicFile
    {
        /// <summary>暫存檔副檔名。</summary>
        public const string TempSuffix = ".tmp";

        private static readonly Encoding s_utf8NoBom = new UTF8Encoding(false);

        /// <summary>以 UTF-8（無 BOM）原子寫入文字。</summary>
        public static void WriteAllText(string path, string contents)
        {
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

            string tempPath = path + TempSuffix;
            using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream, s_utf8NoBom))
            {
                writer.Write(contents);
                writer.Flush();
                stream.Flush(true);
            }

            if (File.Exists(path))
            {
                try
                {
                    File.Replace(tempPath, path, null);
                    return;
                }
                catch (IOException)
                {
                    // 部分檔案系統不支援 Replace，退回刪除後搬移。
                    File.Delete(path);
                }
            }
            File.Move(tempPath, path);
        }
    }
}
