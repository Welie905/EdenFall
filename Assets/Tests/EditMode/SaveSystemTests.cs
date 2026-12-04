using System.IO;
using EdenFall.Core;
using NUnit.Framework;
using UnityEngine;

namespace EdenFall.Tests.EditMode
{
    /// <summary>
    /// 驗證雙槽存檔：saveRevision 較新者判定、原子寫入、損毀與版本不相容偵測。
    /// 每個測試使用獨立暫存目錄，不碰 persistentDataPath。
    /// </summary>
    public class SaveSystemTests
    {
        private string _directory;
        private SaveFileStore _store;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "EdenFallSaveTests_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _store = new SaveFileStore(_directory);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
        }

        private static SaveData MakeData(int revision, string scene = "SC001_Home")
        {
            var data = new SaveData
            {
                saveRevision = revision,
                sceneName = scene,
                sceneDisplayName = "主角家",
                playerHp = 77,
                potionCount = 2,
                throwableCount = 1,
                playerPosition = new Vector3(1.5f, 0f, -3f),
                playerYaw = 90f,
                playTimeSeconds = 12.5f,
            };
            data.keyItems.Add(KeyItemIds.VisaApplication);
            data.storyFlags.Add(StoryFlagKeys.RebelLeaderDefeated);
            data.worldStateIds.Add("abc123");
            return data;
        }

        /// <summary>寫入後讀回，所有欄位一致。</summary>
        [Test]
        public void WriteThenRead_RoundTripsAllFields()
        {
            _store.Write(SaveSlot.Manual, MakeData(5));
            SaveReadResult result = _store.Read(SaveSlot.Manual);

            Assert.AreEqual(SaveReadStatus.Ok, result.Status);
            SaveData data = result.Data;
            Assert.AreEqual(5, data.saveRevision);
            Assert.AreEqual(SaveData.CurrentVersion, data.saveVersion);
            Assert.AreEqual("SC001_Home", data.sceneName);
            Assert.AreEqual(77, data.playerHp);
            Assert.AreEqual(new Vector3(1.5f, 0f, -3f), data.playerPosition);
            Assert.AreEqual(90f, data.playerYaw);
            CollectionAssert.AreEqual(new[] { KeyItemIds.VisaApplication }, data.keyItems);
            CollectionAssert.AreEqual(new[] { StoryFlagKeys.RebelLeaderDefeated }, data.storyFlags);
            CollectionAssert.AreEqual(new[] { "abc123" }, data.worldStateIds);
        }

        /// <summary>空槽回傳 Missing。</summary>
        [Test]
        public void Read_EmptySlot_ReturnsMissing()
        {
            Assert.AreEqual(SaveReadStatus.Missing, _store.Read(SaveSlot.Auto).Status);
            Assert.IsFalse(_store.AnyExists());
        }

        /// <summary>「繼續遊戲」取 saveRevision 較高者，不論是手動或自動槽。</summary>
        [Test]
        public void TryGetLatest_PicksHigherRevision()
        {
            _store.Write(SaveSlot.Manual, MakeData(3, "SC002_AntiqueYard"));
            _store.Write(SaveSlot.Auto, MakeData(4, "SC005_Wasteland"));
            Assert.IsTrue(_store.TryGetLatest(out SaveSlot slot, out SaveData data));
            Assert.AreEqual(SaveSlot.Auto, slot);
            Assert.AreEqual("SC005_Wasteland", data.sceneName);

            _store.Write(SaveSlot.Manual, MakeData(_store.GetNextRevision(), "SC003_Guild"));
            Assert.IsTrue(_store.TryGetLatest(out slot, out data));
            Assert.AreEqual(SaveSlot.Manual, slot);
            Assert.AreEqual(5, data.saveRevision);
        }

        /// <summary>只有一槽有效時取該槽；兩槽都無效時回傳 false。</summary>
        [Test]
        public void TryGetLatest_IgnoresInvalidSlots()
        {
            Assert.IsFalse(_store.TryGetLatest(out _, out _));

            File.WriteAllText(_store.GetPath(SaveSlot.Manual), "{ this is not json");
            _store.Write(SaveSlot.Auto, MakeData(1));
            Assert.IsTrue(_store.TryGetLatest(out SaveSlot slot, out _));
            Assert.AreEqual(SaveSlot.Auto, slot);
        }

        /// <summary>下一個 revision = 有效槽最大值 + 1；忽略損毀槽；全空時為 1。</summary>
        [Test]
        public void GetNextRevision_IsMaxValidPlusOne()
        {
            Assert.AreEqual(1, _store.GetNextRevision());
            _store.Write(SaveSlot.Auto, MakeData(7));
            Assert.AreEqual(8, _store.GetNextRevision());
            File.WriteAllText(_store.GetPath(SaveSlot.Manual), "garbage");
            Assert.AreEqual(8, _store.GetNextRevision());
        }

        /// <summary>原子寫入：完成後不留 .tmp，覆寫既有檔案正常。</summary>
        [Test]
        public void Write_IsAtomic_NoTempLeftAndOverwrites()
        {
            _store.Write(SaveSlot.Manual, MakeData(1));
            _store.Write(SaveSlot.Manual, MakeData(2));
            string path = _store.GetPath(SaveSlot.Manual);

            Assert.IsFalse(File.Exists(path + AtomicFile.TempSuffix));
            Assert.AreEqual(2, _store.Read(SaveSlot.Manual).Data.saveRevision);
        }

        /// <summary>模擬寫到一半當機：殘留的 .tmp 不影響目標檔，下次寫入會正常覆蓋它。</summary>
        [Test]
        public void InterruptedWrite_LeavesTargetIntact()
        {
            _store.Write(SaveSlot.Auto, MakeData(3));
            string path = _store.GetPath(SaveSlot.Auto);
            File.WriteAllText(path + AtomicFile.TempSuffix, "{ \"saveVersion\": 1, \"saveRev");

            SaveReadResult result = _store.Read(SaveSlot.Auto);
            Assert.AreEqual(SaveReadStatus.Ok, result.Status);
            Assert.AreEqual(3, result.Data.saveRevision);

            _store.Write(SaveSlot.Auto, MakeData(4));
            Assert.AreEqual(4, _store.Read(SaveSlot.Auto).Data.saveRevision);
            Assert.IsFalse(File.Exists(path + AtomicFile.TempSuffix));
        }

        /// <summary>損毀內容（空檔、截斷、非 JSON）回傳 Corrupt。</summary>
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("{ \"saveVersion\": 1, \"saveRevision\": ")]
        [TestCase("not json at all")]
        public void Read_CorruptFile_ReturnsCorrupt(string contents)
        {
            File.WriteAllText(_store.GetPath(SaveSlot.Manual), contents);
            Assert.AreEqual(SaveReadStatus.Corrupt, _store.Read(SaveSlot.Manual).Status);
        }

        /// <summary>版本過新、為 0（缺欄位）或負數，回傳 IncompatibleVersion。</summary>
        [TestCase(SaveData.CurrentVersion + 1)]
        [TestCase(0)]
        [TestCase(-3)]
        public void Read_UnsupportedVersion_ReturnsIncompatible(int version)
        {
            SaveData data = MakeData(1);
            data.saveVersion = version;
            File.WriteAllText(_store.GetPath(SaveSlot.Manual), JsonUtility.ToJson(data));
            Assert.AreEqual(SaveReadStatus.IncompatibleVersion, _store.Read(SaveSlot.Manual).Status);
        }

        /// <summary>缺少清單欄位的舊格式 JSON 讀入後清單不為 null。</summary>
        [Test]
        public void Parse_MissingListFields_DefaultsToEmpty()
        {
            SaveReadResult result = SaveFileStore.Parse("{\"saveVersion\":1,\"saveRevision\":2}");
            Assert.AreEqual(SaveReadStatus.Ok, result.Status);
            Assert.IsNotNull(result.Data.keyItems);
            Assert.IsNotNull(result.Data.storyFlags);
            Assert.IsNotNull(result.Data.worldStateIds);
        }

        /// <summary>兩槽 revision 相同時取手動槽（純函式）。</summary>
        [Test]
        public void TryPickLatest_TieGoesToManual()
        {
            var manual = new SaveReadResult(SaveReadStatus.Ok, MakeData(4));
            var auto = new SaveReadResult(SaveReadStatus.Ok, MakeData(4));
            Assert.IsTrue(SaveFileStore.TryPickLatest(manual, auto, out SaveSlot slot, out _));
            Assert.AreEqual(SaveSlot.Manual, slot);
        }
    }
}
