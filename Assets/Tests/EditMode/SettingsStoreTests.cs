using System.IO;
using EdenFall.Core;
using NUnit.Framework;

namespace EdenFall.Tests.EditMode
{
    /// <summary>
    /// 驗證 settings.json 獨立持久化：預設值、讀寫往返、損毀容錯與範圍夾限；以及音量 dB 換算。
    /// </summary>
    public class SettingsStoreTests
    {
        private string _directory;
        private SettingsStore _store;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "EdenFallSettingsTests_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _store = new SettingsStore(_directory);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
        }

        /// <summary>沒有檔案時回傳預設值。</summary>
        [Test]
        public void Load_NoFile_ReturnsDefaults()
        {
            SettingsData data = _store.Load();
            Assert.AreEqual(1f, data.masterVolume);
            Assert.AreEqual(0.8f, data.bgmVolume);
            Assert.AreEqual(0.8f, data.sfxVolume);
        }

        /// <summary>寫入後讀回數值一致，且不留暫存檔。</summary>
        [Test]
        public void SaveThenLoad_RoundTrips()
        {
            var data = new SettingsData();
            data.SetVolume(AudioChannel.Master, 0.3f);
            data.SetVolume(AudioChannel.Sfx, 0.1f);
            _store.Save(data);

            SettingsData loaded = _store.Load();
            Assert.AreEqual(0.3f, loaded.masterVolume, 1e-5f);
            Assert.AreEqual(0.8f, loaded.bgmVolume, 1e-5f);
            Assert.AreEqual(0.1f, loaded.sfxVolume, 1e-5f);
            Assert.IsFalse(File.Exists(_store.FilePath + AtomicFile.TempSuffix));
        }

        /// <summary>損毀檔案回傳預設值而不是丟例外。</summary>
        [Test]
        public void Load_CorruptFile_ReturnsDefaults()
        {
            File.WriteAllText(_store.FilePath, "{{{ broken");
            SettingsData data = _store.Load();
            Assert.AreEqual(1f, data.masterVolume);
        }

        /// <summary>超出範圍的值被夾回 0～1；缺欄位保留預設值。</summary>
        [Test]
        public void Load_OutOfRangeAndMissingFields_AreSanitized()
        {
            File.WriteAllText(_store.FilePath, "{\"masterVolume\": 5.0, \"sfxVolume\": -2.0}");
            SettingsData data = _store.Load();
            Assert.AreEqual(1f, data.masterVolume);
            Assert.AreEqual(0f, data.sfxVolume);
            Assert.AreEqual(0.8f, data.bgmVolume);
        }

        /// <summary>線性音量轉 dB：1 → 0 dB，0 → -80 dB，0.5 ≈ -6 dB。</summary>
        [Test]
        public void LinearToDecibels_UsesLogScale()
        {
            Assert.AreEqual(0f, VolumeMath.LinearToDecibels(1f), 1e-4f);
            Assert.AreEqual(-80f, VolumeMath.LinearToDecibels(0f), 1e-3f);
            Assert.AreEqual(-6.0206f, VolumeMath.LinearToDecibels(0.5f), 1e-3f);
            Assert.AreEqual(0f, VolumeMath.LinearToDecibels(2f), 1e-4f);
        }
    }
}
