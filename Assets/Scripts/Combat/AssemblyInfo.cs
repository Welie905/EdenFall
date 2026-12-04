using System.Runtime.CompilerServices;

// 允許 EditMode 測試組件存取本組件的 internal 成員（純邏輯測試用）。
// 此檔同時確保本 .asmdef 至少有一個編譯單元，讓模組邊界從 Phase 0 起即由編譯器強制。
[assembly: InternalsVisibleTo("EdenFall.Tests.EditMode")]
