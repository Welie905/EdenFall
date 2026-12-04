using NUnit.Framework;

namespace EdenFall.Tests.EditMode
{
    /// <summary>
    /// Phase 0 驗收用：確認 EditMode 測試組件可被 Test Runner 偵測並執行。
    /// </summary>
    public class AssemblySetupTests
    {
        /// <summary>
        /// 空測試：只要能在 Test Runner 執行並通過，即代表測試組件設定正確。
        /// </summary>
        [Test]
        public void TestAssembly_IsDiscoveredAndRuns()
        {
            Assert.Pass();
        }
    }
}
