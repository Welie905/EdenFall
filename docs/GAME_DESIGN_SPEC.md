# 《Eden Fall》遊戲設計與系統規格總索引（Master Index）

> [!IMPORTANT]
> 本文件為《Eden Fall》規格體系的**總索引與最高設計原則**。為避免單一文件過長造成規格衝突，各領域的細部技術規範、流程圖與唯一數值來源（Single Source of Truth）已拆分為以下五份專項文件；**實作任何模組前，請務必精讀對應分冊，嚴禁憑印象猜測規則**。

---

## 1. 規格書分冊導覽

| 分冊檔案 | 權責範圍 | 內含視覺化圖表 |
|---|---|---|
| [00_ARCHITECTURE.md](./00_ARCHITECTURE.md) | **技術憲法與系統總圖**：Unity 6000.6.8f1 / URP 雙管線隔離、`.asmdef` 模組邊界、`Bootstrap` 同步直啟防呆、唯一 `AudioListener`、`TimeScale` 暫停與按鍵重置、7 態全域狀態機、`saveRevision` 雙槽存檔、設定頁面與發行匯出規範 | 模組依賴圖 (`flowchart TD`) ＋ 全系統接線總圖 (`flowchart LR`) |
| [01_WORLD_AND_FLOW.md](./01_WORLD_AND_FLOW.md) | **遊戲主迴圈、關卡與探索規格**：`Title` → `SC001`～`SC007` 關卡拓撲、Portal 7 步傳送與防吸回、`ExplorationHUD`、3D 遇敵對應與背襲判定、`PreBattleSnapshot` 與勝/敗/撤退結算、`IDialogueService` 與 `StoryFlags` | 遊戲完整主迴圈圖 (`flowchart TD`) |
| [02_COMBAT_AND_BALANCE.md](./02_COMBAT_AND_BALANCE.md) | **2D 戰鬥機制與數值聖經**：零延遲輕擊轉蓄力、禁空中蓄力與落地取消、`0.15s` 全緩衝矩陣、完美彈反與紅光規避、精英舉盾 vs 繞背破甲、水閥門 (`15s` CD / `8s` 淋濕) 與 Boss 平衡檢算、`EnemyTurnScheduler` 死鎖保護與參數總表 | 2D 戰鬥狀態轉換圖 (`stateDiagram-v2`) |
| [03_ROADMAP_AND_GATES.md](./03_ROADMAP_AND_GATES.md) | **開發排程與驗收閘門**：`Phase 0`（Local 模式環境整備）→ `Phase 1～4` 交付清單、各階段必過驗收閘門、EditMode 測試要求、已拍板決策追蹤表與**待負責人確認事項（附錄 B）** | — |
| [04_ART_AND_ASSET_NAMING.md](./04_ART_AND_ASSET_NAMING.md) | **美術資源路徑與命名規格書**：2.5D 圖層堆疊與斜 45° Billboard 規範、無美術前之佔位測試機制、`Assets/Art/` 完整目錄樹與命名標準 | — |

---

## 2. 核心設計三大鐵則（全專案適用）

1. **雙世界嚴格解耦**：`Exploration`（3D）與 `Combat`（2D）均僅依賴 `Core`，嚴禁彼此直接引用；進出戰之 3D 凍結、撤退無敵與敗北還原一律經由 `BattleEvents` 驅動 `Exploration/EncounterCoordinator`。跨模組只能使用 [00](./00_ARCHITECTURE.md) §2.0 列出的四種管道。
2. **單一資料來源（Single Source of Truth）**：
   - 任何數值、公式或狀態旗標只在權威分冊或對應 Core 單例定義一次（例如隱藏房裝備 `+3 攻 / +3 甲` 僅由 `WorldStateRegistry` 登記拾取狀態，並由 `PlayerStats` 即時重算；音量與解析度由 `SettingsManager` 獨立儲存，不混入進度 `SaveData`）。
3. **階段閘門先行**：未於 **Local 模式**完成 [03_ROADMAP_AND_GATES.md](./03_ROADMAP_AND_GATES.md) 的 `Phase 0` 環境整備（安裝 Cinemachine 3 與 test-framework、建立 `Battle2D_Renderer` 與 PC 三檔畫質、更新 `InputSystem_Actions`、設定 Layers 與碰撞矩陣、建置 `.asmdef` 與基礎場景）前，不得直接撰寫依賴該管線的 `Phase 1` 業務腳本。
   - 標註「待定」的數值與規則，依 [03](./03_ROADMAP_AND_GATES.md) 附錄 B 的「最晚定案」欄位處理：可用暫定值開工，但不得帶著「待定」通過該 Phase 驗收。
