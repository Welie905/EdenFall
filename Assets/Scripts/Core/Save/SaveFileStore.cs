using System;
using System.IO;
using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>
    /// 雙槽存檔的純檔案層：讀寫 JSON、損毀與版本偵測、saveRevision 較新者判定。
    /// 不依賴 MonoBehaviour，目錄由呼叫端指定（執行期為 persistentDataPath，測試為暫存目錄）。
    /// </summary>
    public sealed class SaveFileStore
    {
        /// <summary>手動槽檔名。</summary>
        public const string ManualFileName = "save_manual.json";
        /// <summary>自動槽檔名。</summary>
        public const string AutoFileName = "save_auto.json";

        private readonly string _directory;

        /// <summary>以存檔所在目錄建立。</summary>
        public SaveFileStore(string directory)
        {
            if (string.IsNullOrEmpty(directory)) throw new ArgumentException("存檔目錄不可為空。", nameof(directory));
            _directory = directory;
        }

        /// <summary>取得槽位的完整檔案路徑。</summary>
        public string GetPath(SaveSlot slot)
        {
            return Path.Combine(_directory, slot == SaveSlot.Manual ? ManualFileName : AutoFileName);
        }

        /// <summary>槽位是否有檔案（不論能否讀取）。</summary>
        public bool Exists(SaveSlot slot)
        {
            return File.Exists(GetPath(slot));
        }

        /// <summary>任一槽位有檔案。</summary>
        public bool AnyExists()
        {
            return Exists(SaveSlot.Manual) || Exists(SaveSlot.Auto);
        }

        /// <summary>原子寫入指定槽位。呼叫端需先設定好 saveRevision。</summary>
        public void Write(SaveSlot slot, SaveData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            AtomicFile.WriteAllText(GetPath(slot), JsonUtility.ToJson(data, true));
        }

        /// <summary>讀取並驗證指定槽位。</summary>
        public SaveReadResult Read(SaveSlot slot)
        {
            string path = GetPath(slot);
            if (!File.Exists(path)) return new SaveReadResult(SaveReadStatus.Missing, null);

            string json;
            try
            {
                json = File.ReadAllText(path);
            }
            catch (Exception)
            {
                return new SaveReadResult(SaveReadStatus.Corrupt, null);
            }
            return Parse(json);
        }

        /// <summary>解析 JSON 並檢查版本（獨立出來方便測試）。</summary>
        public static SaveReadResult Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new SaveReadResult(SaveReadStatus.Corrupt, null);

            SaveData data;
            try
            {
                data = JsonUtility.FromJson<SaveData>(json);
            }
            catch (Exception)
            {
                return new SaveReadResult(SaveReadStatus.Corrupt, null);
            }

            if (data == null) return new SaveReadResult(SaveReadStatus.Corrupt, null);
            if (data.saveVersion < 1 || data.saveVersion > SaveData.CurrentVersion)
            {
                return new SaveReadResult(SaveReadStatus.IncompatibleVersion, null);
            }

            // JsonUtility 遇到缺欄位時會留 null，統一補成空清單。
            if (data.keyItems == null) data.keyItems = new System.Collections.Generic.List<string>();
            if (data.storyFlags == null) data.storyFlags = new System.Collections.Generic.List<string>();
            if (data.worldStateIds == null) data.worldStateIds = new System.Collections.Generic.List<string>();
            return new SaveReadResult(SaveReadStatus.Ok, data);
        }

        /// <summary>下一次存檔要使用的 saveRevision：有效槽位的最大值 + 1（皆無效時為 1）。</summary>
        public int GetNextRevision()
        {
            int max = 0;
            foreach (SaveSlot slot in AllSlots)
            {
                SaveReadResult result = Read(slot);
                if (result.IsOk && result.Data.saveRevision > max) max = result.Data.saveRevision;
            }
            return max + 1;
        }

        /// <summary>
        /// 找出 saveRevision 較高的有效槽位（「繼續遊戲」用）；兩槽相同時取手動槽。皆無效時回傳 false。
        /// </summary>
        public bool TryGetLatest(out SaveSlot latestSlot, out SaveData latestData)
        {
            SaveReadResult manual = Read(SaveSlot.Manual);
            SaveReadResult auto = Read(SaveSlot.Auto);
            return TryPickLatest(manual, auto, out latestSlot, out latestData);
        }

        /// <summary>比較兩個讀取結果並挑出較新者（純函式，供測試）。</summary>
        public static bool TryPickLatest(SaveReadResult manual, SaveReadResult auto, out SaveSlot latestSlot, out SaveData latestData)
        {
            if (manual.IsOk && (!auto.IsOk || manual.Data.saveRevision >= auto.Data.saveRevision))
            {
                latestSlot = SaveSlot.Manual;
                latestData = manual.Data;
                return true;
            }
            if (auto.IsOk)
            {
                latestSlot = SaveSlot.Auto;
                latestData = auto.Data;
                return true;
            }
            latestSlot = SaveSlot.Manual;
            latestData = null;
            return false;
        }

        private static readonly SaveSlot[] AllSlots = { SaveSlot.Manual, SaveSlot.Auto };
    }
}
