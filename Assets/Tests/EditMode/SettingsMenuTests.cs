using System.Collections.Generic;
using System.IO;
using EdenFall.Combat;
using EdenFall.Core;
using EdenFall.UI;
using NUnit.Framework;
using UnityEngine;

namespace EdenFall.Tests.EditMode
{
    /// <summary>
    /// Phase 3 設定頁純邏輯：settings.json v2 欄位與舊檔相容、顯示／FPS 換算、15 秒確認倒數、
    /// 設定頁文字格式，以及戰鬥鏡頭震動的包絡與挑選規則。
    /// </summary>
    public class SettingsMenuTests
    {
        private string _directory;
        private SettingsStore _store;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "EdenFallSettingsMenuTests_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _store = new SettingsStore(_directory);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
        }

        // ------------------------------------------------------------------ SettingsData v2

        /// <summary>預設值：無邊框、原生解析度、VSync 開、FPS 60、中畫質、震動開。</summary>
        [Test]
        public void Defaults_MatchAgreedValues()
        {
            var data = new SettingsData();
            Assert.AreEqual(DisplayModeOption.Borderless, data.DisplayMode);
            Assert.IsTrue(data.UsesNativeResolution);
            Assert.IsTrue(data.vSync);
            Assert.AreEqual(60, data.fpsCap);
            Assert.AreEqual(1, data.qualityLevel);
            Assert.IsTrue(data.screenShake);
            Assert.AreEqual(2, data.settingsVersion);
        }

        /// <summary>Phase 1 的 v1 檔只有音量：音量保留，新欄位用預設值，版本升為 2。</summary>
        [Test]
        public void Load_V1File_KeepsVolumesAndDefaultsNewFields()
        {
            File.WriteAllText(_store.FilePath, "{\"settingsVersion\":1,\"masterVolume\":0.3,\"bgmVolume\":0.5,\"sfxVolume\":0.2}");
            SettingsData data = _store.Load();
            Assert.AreEqual(0.3f, data.masterVolume, 1e-5f);
            Assert.AreEqual(0.5f, data.bgmVolume, 1e-5f);
            Assert.AreEqual(0.2f, data.sfxVolume, 1e-5f);
            Assert.IsTrue(data.vSync);
            Assert.AreEqual(60, data.fpsCap);
            Assert.AreEqual(1, data.qualityLevel);
            Assert.IsTrue(data.screenShake);
            Assert.AreEqual(2, data.settingsVersion);
        }

        /// <summary>v2 欄位寫入後讀回一致。</summary>
        [Test]
        public void SaveThenLoad_V2Fields_RoundTrip()
        {
            var data = new SettingsData
            {
                DisplayMode = DisplayModeOption.Windowed,
                resolutionWidth = 1280,
                resolutionHeight = 720,
                vSync = false,
                fpsCap = 120,
                qualityLevel = 2,
                screenShake = false,
            };
            _store.Save(data);
            SettingsData loaded = _store.Load();
            Assert.IsTrue(loaded.ContentEquals(data));
            Assert.AreEqual(DisplayModeOption.Windowed, loaded.DisplayMode);
            Assert.AreEqual(1280, loaded.resolutionWidth);
        }

        /// <summary>不合法的值被修正：未知顯示模式、單邊為 0 的解析度、不在選項內的 FPS、超出範圍的畫質。</summary>
        [Test]
        public void Sanitize_FixesInvalidValues()
        {
            File.WriteAllText(_store.FilePath, "{\"displayMode\":9,\"resolutionWidth\":1920,\"resolutionHeight\":0,\"fpsCap\":75,\"qualityLevel\":7}");
            SettingsData data = _store.Load();
            Assert.AreEqual(DisplayModeOption.Borderless, data.DisplayMode);
            Assert.IsTrue(data.UsesNativeResolution);
            Assert.AreEqual(0, data.resolutionWidth);
            Assert.AreEqual(60, data.fpsCap);
            Assert.AreEqual(2, data.qualityLevel);
        }

        /// <summary>Clone 是獨立副本；ContentEquals 偵測任何欄位差異；DisplayEquals 只看顯示。</summary>
        [Test]
        public void Clone_And_Equality()
        {
            var original = new SettingsData();
            SettingsData copy = original.Clone();
            Assert.IsTrue(copy.ContentEquals(original));

            copy.screenShake = false;
            Assert.IsFalse(copy.ContentEquals(original));
            Assert.IsTrue(original.screenShake, "修改副本不可影響原物件");
            Assert.IsTrue(copy.DisplayEquals(original));

            copy.resolutionWidth = 1280;
            copy.resolutionHeight = 720;
            Assert.IsFalse(copy.DisplayEquals(original));

            original.CopyDisplayFrom(copy);
            Assert.IsTrue(copy.DisplayEquals(original));
        }

        // ------------------------------------------------------------------ DisplaySettingsMath

        /// <summary>VSync 開時不設上限（交給 VSync）；關閉時套用上限，0 = 無上限。</summary>
        [Test]
        public void TargetFrameRate_DependsOnVSync()
        {
            Assert.AreEqual(-1, DisplaySettingsMath.TargetFrameRate(true, 60));
            Assert.AreEqual(60, DisplaySettingsMath.TargetFrameRate(false, 60));
            Assert.AreEqual(120, DisplaySettingsMath.TargetFrameRate(false, 120));
            Assert.AreEqual(-1, DisplaySettingsMath.TargetFrameRate(false, 0));
            Assert.AreEqual(1, DisplaySettingsMath.VSyncCount(true));
            Assert.AreEqual(0, DisplaySettingsMath.VSyncCount(false));
        }

        /// <summary>顯示模式對應 Unity 的 FullScreenMode。</summary>
        [Test]
        public void ToFullScreenMode_MapsAllOptions()
        {
            Assert.AreEqual(FullScreenMode.FullScreenWindow, DisplaySettingsMath.ToFullScreenMode(DisplayModeOption.Borderless));
            Assert.AreEqual(FullScreenMode.ExclusiveFullScreen, DisplaySettingsMath.ToFullScreenMode(DisplayModeOption.Exclusive));
            Assert.AreEqual(FullScreenMode.Windowed, DisplaySettingsMath.ToFullScreenMode(DisplayModeOption.Windowed));
        }

        /// <summary>只留 16:9、去重複、由小到大，並排除比原生大的解析度。</summary>
        [Test]
        public void FilterResolutions_Keeps16By9Distinct()
        {
            var available = new List<Vector2Int>
            {
                new Vector2Int(1920, 1080), new Vector2Int(800, 600), new Vector2Int(1280, 720),
                new Vector2Int(1920, 1080), new Vector2Int(1366, 768), new Vector2Int(1680, 1050),
                new Vector2Int(2560, 1440),
            };
            List<Vector2Int> result = DisplaySettingsMath.FilterResolutions(available, new Vector2Int(1920, 1080));
            CollectionAssert.AreEqual(new[]
            {
                new Vector2Int(1280, 720), new Vector2Int(1366, 768), new Vector2Int(1920, 1080),
            }, result);
        }

        /// <summary>原生不是 16:9（例如 16:10）時，原生仍會出現在清單中。</summary>
        [Test]
        public void FilterResolutions_AddsNonWideNative()
        {
            var available = new List<Vector2Int> { new Vector2Int(1280, 720), new Vector2Int(1920, 1200) };
            List<Vector2Int> result = DisplaySettingsMath.FilterResolutions(available, new Vector2Int(1920, 1200));
            CollectionAssert.AreEqual(new[] { new Vector2Int(1280, 720), new Vector2Int(1920, 1200) }, result);
        }

        /// <summary>存的解析度為 0 或不在可選清單（換了螢幕）時回到原生。</summary>
        [Test]
        public void ResolveResolution_FallsBackToNative()
        {
            var native = new Vector2Int(1920, 1080);
            var options = new List<Vector2Int> { new Vector2Int(1280, 720), native };
            Assert.AreEqual(native, DisplaySettingsMath.ResolveResolution(0, 0, options, native));
            Assert.AreEqual(new Vector2Int(1280, 720), DisplaySettingsMath.ResolveResolution(1280, 720, options, native));
            Assert.AreEqual(native, DisplaySettingsMath.ResolveResolution(3840, 2160, options, native));
        }

        /// <summary>FPS 上限與下拉索引互轉。</summary>
        [Test]
        public void FpsCapIndex_RoundTrips()
        {
            for (int i = 0; i < SettingsData.FpsCapOptions.Length; i++)
            {
                Assert.AreEqual(i, DisplaySettingsMath.FpsCapIndex(DisplaySettingsMath.FpsCapAt(i)));
            }
            Assert.AreEqual(0, DisplaySettingsMath.FpsCapIndex(75));
            Assert.AreEqual(SettingsData.FpsCapOptions[0], DisplaySettingsMath.FpsCapAt(-3));
        }

        // ------------------------------------------------------------------ 15 秒確認倒數

        /// <summary>期限內沒確認：到期那一次回傳 true，之後不再觸發。</summary>
        [Test]
        public void ConfirmTimer_ExpiresOnceAfter15Seconds()
        {
            var timer = new ResolutionConfirmTimer();
            timer.Start(15f);
            Assert.AreEqual(15, timer.RemainingWholeSeconds);
            Assert.IsFalse(timer.Tick(14.5f));
            Assert.AreEqual(1, timer.RemainingWholeSeconds);
            Assert.IsTrue(timer.Tick(0.6f));
            Assert.IsFalse(timer.IsRunning);
            Assert.IsFalse(timer.Tick(1f));
        }

        /// <summary>確認（Stop）後不會再觸發還原。</summary>
        [Test]
        public void ConfirmTimer_StopPreventsExpiry()
        {
            var timer = new ResolutionConfirmTimer();
            timer.Start(15f);
            timer.Tick(5f);
            timer.Stop();
            Assert.IsFalse(timer.Tick(20f));
            Assert.AreEqual(0f, timer.Remaining);
        }

        /// <summary>設定頁文字格式。</summary>
        [Test]
        public void SettingsMenuText_Formats()
        {
            Assert.AreEqual("80%", SettingsMenuText.Percent(0.8f));
            Assert.AreEqual("0%", SettingsMenuText.Percent(-1f));
            Assert.AreEqual("100%", SettingsMenuText.Percent(1.4f));
            Assert.AreEqual("無上限", SettingsMenuText.FpsCap(0, "無上限"));
            Assert.AreEqual("120", SettingsMenuText.FpsCap(120, "無上限"));
            Assert.AreEqual("1920 × 1080（原生）", SettingsMenuText.Resolution(1920, 1080, true, "（原生）"));
            Assert.AreEqual("1280 × 720", SettingsMenuText.Resolution(1280, 720, false, "（原生）"));
            Assert.AreEqual("還剩 9 秒", SettingsMenuText.Countdown("還剩 {0} 秒", 9));
        }

        // ------------------------------------------------------------------ 鏡頭震動

        /// <summary>震動強度隨時間線性衰減到 0。</summary>
        [Test]
        public void ShakeEnvelope_DecaysLinearly()
        {
            var shake = new CameraShakeEnvelope();
            shake.Add(0.4f, 1f);
            Assert.AreEqual(0.4f, shake.CurrentAmplitude, 1e-5f);
            Assert.AreEqual(0.2f, shake.Tick(0.5f), 1e-5f);
            Assert.AreEqual(0f, shake.Tick(0.6f), 1e-5f);
            Assert.IsFalse(shake.IsActive);
        }

        /// <summary>弱震不會蓋掉正在進行的強震；強震會覆蓋弱震。</summary>
        [Test]
        public void ShakeEnvelope_StrongerWins()
        {
            var shake = new CameraShakeEnvelope();
            shake.Add(0.4f, 1f);
            shake.Add(0.1f, 1f);
            Assert.AreEqual(0.4f, shake.CurrentAmplitude, 1e-5f);
            shake.Tick(0.9f);
            shake.Add(0.1f, 1f);
            Assert.AreEqual(0.1f, shake.CurrentAmplitude, 1e-5f);
            shake.Add(0f, 1f);
            Assert.AreEqual(0.1f, shake.CurrentAmplitude, 1e-5f);
        }

        /// <summary>彈反 &lt; 格擋 &lt; 受擊；Boss／紅光放大幅度；無效命中不震動。</summary>
        [Test]
        public void ShakeRules_PickByOutcome()
        {
            var parry = new ShakePreset(0.08f, 0.1f);
            var block = new ShakePreset(0.12f, 0.15f);
            var hit = new ShakePreset(0.2f, 0.25f);
            Assert.AreEqual(0.08f, CameraShakeRules.Pick(HitOutcome.Parried, false, parry, block, hit, 2f).amplitude, 1e-5f);
            Assert.AreEqual(0.12f, CameraShakeRules.Pick(HitOutcome.Blocked, false, parry, block, hit, 2f).amplitude, 1e-5f);
            Assert.AreEqual(0.2f, CameraShakeRules.Pick(HitOutcome.Hit, false, parry, block, hit, 2f).amplitude, 1e-5f);
            ShakePreset heavy = CameraShakeRules.Pick(HitOutcome.Hit, true, parry, block, hit, 2f);
            Assert.AreEqual(0.4f, heavy.amplitude, 1e-5f);
            Assert.AreEqual(0.25f, heavy.duration, 1e-5f);
            Assert.AreEqual(0f, CameraShakeRules.Pick(HitOutcome.Ignored, true, parry, block, hit, 2f).amplitude);
        }
    }
}
