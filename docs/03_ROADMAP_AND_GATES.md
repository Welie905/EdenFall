# 03. 分階段開發排程與驗收閘門（Phase 0 ～ Phase 4）

> [!IMPORTANT]
> 本文件定義《Eden Fall》的開發順序、環境前置檢查清單與每個階段的**可驗證驗收閘門（Acceptance Gates）**。未通過上一階段驗收前，不進入下一階段功能堆疊。

---

## Phase 0：專案環境整備與管線確認（必須於 Local 模式在 Unity 完成）

> [!WARNING]
> 本階段涉及 `Packages/manifest.json`、URP 設定資產、`.inputactions` 與 `.unity` 場景建立，依專案作業規則 **必須切換回主資料夾（Local 模式）透過 Unity / Unity MCP 執行**，禁止在 Worktree 內修改序列化資產。

### 交付清單
1. **套件安裝**：透過 Package Manager 安裝 Unity 官方 `Cinemachine` 3.x（`com.unity.cinemachine`，Unity Companion License）與 `com.unity.test-framework`；安裝後把確切版本號回填 [00](./00_ARCHITECTURE.md) §1。
2. **雙 URP Renderer Data 與 PC 三檔畫質建立**：
   - 新增 `Assets/Settings/Battle2D_Renderer.asset`（Renderer 2D Data）。
   - 於 `QualitySettings` 建立 PC 端 **`Low` / `Medium` / `High` 三檔預設**（對應 `PC_Low_RPAsset` / `PC_Medium_RPAsset` / `PC_High_RPAsset`，且每組 `Renderer List` 皆須掛入：`[0] PC_Renderer`、`[1] Battle2D_Renderer`）。
   - 移除 `Mobile` 品質等級與 `Mobile_RPAsset` / `Mobile_Renderer`（專案僅支援 Windows）。
3. **音訊 Mixer 與 Input System 重建**：
   - 建立專案主 `AudioMixer`，暴露 `MasterVolume`、`BGMVolume`、`SFXVolume` 三組參數供 `AudioManager` 控制。
   - 編輯 [InputSystem_Actions.inputactions](../Assets/InputSystem_Actions.inputactions)：
     - 刪除範本的 `Player` Map；只保留 `Keyboard&Mouse` 控制方案，刪除 `Gamepad`、`Touch`、`Joystick`、`XR`。
     - 依 [01](./01_WORLD_AND_FLOW.md) §4 與 [02](./02_COMBAT_AND_BALANCE.md) §1 建立 `Exploration`、`Combat`、`UI` 三個 Map（含 `Point`、`DialogueAdvance`、`Cancel` 等動作）。
4. **專案設定（PlayerSettings、Tags & Layers、物理）**：
   - `ProductName = EdenFall`、預設解析度 **`1920×1080` 全螢幕無邊框（`FullScreenWindow`）**、`resizableWindow = true`；開發期暫設 `Mono` 後端。
   - `CompanyName` **本階段不設定**（負責人決定延後；必須在任何測試版發給他人之前定案，見 [00](./00_ARCHITECTURE.md) §9）。
   - 建立 Layers（至少 `Player3D`、`Enemy3D`、`Interactable`、`Portal`、`Battle2D`、`Player2D`、`Enemy2D`、`Hitbox2D`）與 3D / 2D 物理碰撞矩陣，確保 3D 與 `Battle2D` 層互不碰撞、相機 Culling Mask 可分離。
5. **Assembly Definitions 建立**：於 `Assets/Scripts/` 五大目錄建立 `EdenFall.Core.asmdef`、`EdenFall.Exploration.asmdef`、`EdenFall.Combat.asmdef`、`EdenFall.Dialogue.asmdef`、`EdenFall.UI.asmdef`（僅允許單向依賴 `Core`），並於 `Assets/Tests/EditMode/` 建立 `EdenFall.Tests.EditMode.asmdef`（僅 Editor 平台）。
6. **基礎場景建置與 Build Settings 登錄**：建立 `Bootstrap`（**固定為 Build Index 0**）、`Title`、`SC001_Home`、`SC002_AntiqueYard`、`SC003_Guild`、`SC004_Checkpoint`、`SC005_Wasteland`、`SC006_SodaFactory`、`SC007_BossChamber`、`Battle_Test`（Phase 1 Spike 用）及 `Battle_Edge` / `Battle_Wild` / `Battle_Factory` / `Battle_Boss`，並全數加入 `EditorBuildSettings`。

### Phase 0 驗收閘門
- [x] Unity Console 無任何編譯錯誤或 Missing Script 警告。
- [x] 五個 `.asmdef` 編譯邊界測試通過（在 `Combat` 嘗試引用 `Exploration` 命名空間會觸發編譯錯誤）；測試組件可在 Test Runner 看到並執行一個空測試。
- [x] `manifest.json` 含 Cinemachine 3 與 test-framework，版本已回填文件。
- [x] 三檔 PC 畫質皆可切換，且每檔 `Renderer List` 有 `[0] PC_Renderer`、`[1] Battle2D_Renderer`；`Mobile` 品質等級已移除。
- [x] `.inputactions` 只有 `Exploration` / `Combat` / `UI` 三個 Map 與 `Keyboard&Mouse` 一個控制方案。
- [x] `AudioMixer` 暴露三個音量參數。
- [x] PlayerSettings（`ProductName`、`1920×1080`、`FullScreenWindow`、`resizableWindow`、Mono）、Layers 與碰撞矩陣符合上列。
- [x] Build Settings 第 0 個場景是 `Bootstrap`，上列 14 個場景全部登錄。

---

## Phase 1：常駐骨幹、探索通道、雙槽存檔與 3D↔2D 架構 Spike

### 核心目標
打通所有底層架構通道，並在 Phase 1 **提前驗證最危險的「3D 探索 ↔ 2D 戰場 Additive 雙管線 + AudioListener 切換」技術風險**，不把架構風險留到 Phase 2。

### 交付清單
- `Core/`：`CoreServices`（服務註冊）、`GameBootstrap`（同步 `[BeforeSceneLoad]` 直啟防呆 + `IResettableSystem` Session 重置）、`GameStateManager`（7 態＋合法轉換表）、`InputReader`（含切圖 `ResetHeldStates`）、`SceneFlowController`（含返回標題／讀檔拆除流程）、`SaveSystem` / `SaveData`（原子寫入 + `saveRevision` 判定 + `saveVersion`）、`WorldStateRegistry` / `PersistentId`（GUID 防呆與 `Start()` 比對）、`PlayerStats` / `InventoryManager`、`StoryFlags`、`BattleEvents`、`BattleContext` / `BattleSession` 骨架、`SceneInfo`、`AudioManager` / `SettingsManager`（唯一 `AudioListener`）。所有 static 狀態附 `SubsystemRegistration` 重置。
- `Exploration/`：`Portal` / `SpawnPoint`（錯開回程門外、`AutosaveOnArrival`、`IsDefault`）、`ExplorationCameraRig`（Cinemachine 3 瞬移與局部 `CameraBounds` 綁定）、`ExplorationController`（精簡版 3D 移動與跳躍）。
- `UI/`：`TitleMenuController`（開新局 / 繼續較新者 / 指定讀手動或自動槽 / 系統設定 / 退出）、`LoadSavePanel`、`ConfirmDialog`、`PauseMenuController` 最小版（繼續 / 手動存檔 / 讀取存檔 / 返回標題）、`ScreenFader`、`ToastNotifier`。標題的「系統設定」按鈕在 Phase 3 前先反灰。
- **中文字型**：匯入 Noto Sans TC（SIL OFL 1.1）並建立 TMP 動態 SDF 字型資產；字型原檔與 `OFL.txt` 一起放在 `Assets/Art/Fonts/`。
- **EditMode 測試**：`SaveSystem`（`saveRevision` 比較、原子寫入、損毀與版本不相容偵測）、`GameStateManager` 合法轉換表。
- **Spike 測試**：可透過 Debug 按鍵或測試門從 `SC002_AntiqueYard` Additive 疊加載入空殼 `Battle_Test` 再卸載返回。

### Phase 1 驗收閘門
- [x] **任意場景直啟**：從 `SC001`～`SC004` 任一場景直接按 Play，自動同步載入 `Bootstrap`，玩家正確對齊預設 `SpawnPoint`，Console 零 `NullReferenceException`。
- [x] **往返傳送無吸回**：`SC001_Home` ↔ `SC002_AntiqueYard` 往返傳送不重複觸發，Cinemachine 鏡頭無阻尼飛行瞬移。
- [x] **雙槽讀寫驗證**：手動存檔（暫停選單）、自動存檔、`saveRevision` 較新者「繼續遊戲」自動判定、指定槽位讀取、手動存檔讀回原位置與朝向，雙向驗證無誤。
- [x] **設定獨立持久化**：以 Debug 指令修改音量後開新局、重啟遊戲，`settings.json` 的值不變（設定面板 UI 於 Phase 3 驗收）。
- [x] **開新局重置驗證**：從遊玩狀態退回 `Title` 點擊「開始新遊戲」，背包含【簽證申請表】、投擲物 `0`（上限 `3`）、`WorldStateRegistry` 與 `StoryFlags` 皆徹底清空重置。
- [x] **Domain Reload 關閉下的重複 Play**：連續按 Play／停止 3 次，事件不重複觸發、直啟防呆不失效。
- [x] **EditMode 測試全綠**。
- [x] **3D↔2D 雙管線 Spike 驗證**：進出 `Battle_Test` 期間背景音訊不中斷、`Battle2D_Renderer` 正常渲染無 3D 霧效污染、返回探索後 3D 玩家座標與物理狀態完整恢復。

---

## Phase 2：完整探索遇敵、暫代對話與 2D 戰鬥核心

### 開工前提
- [02](./02_COMBAT_AND_BALANCE.md) §4.4 資源經濟、§6.1 手感參數、反叛幫組長數值，以及 [01](./01_WORLD_AND_FLOW.md) §4.1 探索資源規則皆已定案（2026-12-04）；數值為起始值，實機調整後回填文件。
- 3D 敵人外觀形式仍待定，Phase 2 先用佔位方塊實作，不影響邏輯。

### 交付清單
- `Core/`：`IDialogueService`、`DialogueData` / `DialogueResult`、`ExplorationEvents`、`IFreezable`、`BattleEncounterProfile`、`EnemyData`、`BattleContext` / `PreBattleSnapshot` / `BattleSession` 完整版。
- `Dialogue/`：`PlaceholderDialogueService`（含佔位立繪槽與自有對話框 View，供 `SC003` 交表取證與 `SC004` 交證觸發單挑）。
- `Exploration/`：完整版 `ExplorationController`（含投擲拋物線 `LineRenderer`）、`BillboardToCamera`（地圖固定 2D NPC 佔位 Plane/Sprite 完全對齊斜 45° 鏡頭）、`Interactable` / `PickupItem`（含免費門前補給點與隱藏房 `+3攻/+3甲` 裝備）、`FlagGatedObject`、`ExplorationEnemy`（巡邏／追擊／衝刺／無敵閃爍）、`ScriptedEncounter`、`ThrowableProjectile`、`EncounterTrigger`（3 種開戰型態判定，含背襲點積判定）、`EncounterCoordinator`（3D 端銷毀、撤退復活+3s無敵、敗北還原+3s無敵）、`ExplorationFreezer`（凍結整個 3D 世界的 `IFreezable`）。
- `Combat/`：`BattleTransitionManager`、`CombatStateMachine`（零延遲輕擊轉蓄力、禁空中蓄力＋落地取消、`0.15s` 全狀態輸入緩衝、閃避穿身重疊推開、§2.4 受擊總則）、`Player2DMotor`、`Hitbox2D` / `Hurtbox2D`、`BattleCamera2D`（不含震動）、`CombatDamageCalculator`、`LootDropper`、`BaseEnemyAI` 最小版（單一近戰攻擊，供結算與組長戰驗證）。
- `Combat/` 與 `Exploration/` 共用：補品使用邏輯放在 `PlayerStats` / `InventoryManager`（Core），探索 `Q` 立即回復、戰鬥 `Q` 經 `HealDuration` 後回復，兩邊呼叫同一個 API。
- `UI/`：`ExplorationHUDController`（投擲 0~3、補品、HP、F 提示）、`PauseMenuController` 加入「戰鬥撤退」（強制戰反灰）、`DefeatOverlay`。
- **單元測試（EditMode Tests）**：覆蓋 `CombatDamageCalculator`（含破甲/繞背/淋濕、敵人打玩家與普通格擋取整）與 `WorldStateRegistry` 裝備重算。

### Phase 2 驗收閘門
- [x] **主線流程與 2.5D 佔位立繪連通**：`SC001` 出發（開局已持有申請表）→ `SC002` 撿投擲物 → `SC003` 換出境簽證 → `SC004` 交證觸發組長單挑（`不可撤退`；組長暫用 `BaseEnemyAI` 最小版）→ 勝後 `FlagGatedObject` 開門、正向抵達 `Portal_D` 並自動存檔；組長戰敗後回到門外安全點，可再次與守衛對話重新觸發；無正式美術下，地圖 NPC 佔位 Plane 於斜 45° 鏡頭全角度面向無穿幫，且對話框可正常顯示／切換佔位立繪。
- [x] **三種開戰與三種結算驗證**：
  - 投擲命中 3D 敵人：進 2D 首隻帶 `3.0s` 先制暈眩。
  - 背對敵人被撞：進 2D 玩家帶開場硬直。
  - 撤退：保留玩家戰中損耗 HP/補品、不發掉落物、3D 原組滿編復活且獲 `3.0s` 無敵閃爍。
  - 敗北：不讀存檔，依 `PreBattleSnapshot` 還原至戰前 Safe 點＋雙方 `3.0s` 無敵。
  - 戰鬥期間 3D 敵人保持凍結；對話與傳送過場中不會被撞入戰鬥。
  - 戰鬥中從暫停選單讀檔／返回標題：戰場正確卸載，不發結算與掉落。
- [x] **戰鬥手感與單元測試通過**：`LMB` 點按無 0.25s 延遲、長按順轉蓄力、閃避可取消所有狀態（取消喝藥不扣數量）、EditMode 測試全綠燈。

---

## Phase 3：敵群 AI、水閥門機制、Boss 戰與完整 UI

### 交付清單
- **開工前提**：Boss 階段與招式表（[02](./02_COMBAT_AND_BALANCE.md) §4.3）、遠程敵人由哪一種敵人使用已定案（遠程機制確定要做；`SC006` 精英已定為非汽水系）。**已於 2026-12-05 全數定案**（附錄 B #13、#14a）。
- `Combat/`：`EnemyTurnScheduler`（輪流發 Token ＋ `2.5s` 死鎖強制回收）、`BaseEnemyAI` 完整版 / `EliteEnemyAI`（舉盾擋正面蓄力、轉身延遲供繞背、紅光衝刺）、`EnemyProjectile2D`（遠程慢速可彈反）、`BossController`（汽水怪 Boss 階段調度）、`WaterValveMechanism`（`20.0s` CD / `8.0s` 淋濕；2026-12-05 由 15.0s 調整，見 [02](./02_COMBAT_AND_BALANCE.md) §5.1）、`TelegraphController`（紅光預警）、`BattleCamera2D` 鏡頭震動。
- `UI/`：`PauseMenuController` 完整版（加入設定入口與退出桌面）、`SettingsMenuController`（音效 Master/BGM/SFX、顯示模式與 15 秒解析度確認、VSync/FPS 上限、PC 低中高畫質、按鍵一覽圖、螢幕震動開關、恢復預設）、`BattleHUDController`（血條、破甲/淋濕狀態、操作提示）、`EndingScreenController`（Boss 勝利結算畫面返回 `Title`）。
- **Debug 測試面板（僅 `#if UNITY_EDITOR || DEBUG`）**：一鍵跳關、補滿投擲物/補品、無敵開關、顯示敵人破甲/淋濕倒數與攻擊 Token 狀態，供實機平衡調校。

### Phase 3 驗收閘門
- [x] **群戰不重疊不罰站**：3 隻混編戰場不同幀重疊出手；打硬直佔權敵人時，超過 `2.5s` Token 自動轉交其他敵人。（2026-12-06 實機驗證，PR #30：Encounter_WildGrunts 2 近戰＋1 遠程，出招 23 次全部持權、重疊 0；受擊交還 5 次並於 0.25s 後轉交；2.5s 未出招回收 10 次）
- [x] **精英怪機制驗證**：正面舉盾擋下蓄力重擊不破甲；利用轉身延遲繞背蓄力重擊成功永久破甲＋暈眩 `1.0s`。（2026-12-05 以 `SC004` 反叛幫組長實機驗證，PR #24）
- [x] **Boss 與水機制實機驗證**：無法透過雙閥門 100% 永控淋濕（存在乾/濕節奏窗口）；拿滿隱藏房 `+3/+3` 裝備依然需依賴閥門打法才不會過度刮痧；門前補給點有效防止殘血死循環；勝後進結算畫面回 `Title` 且**不寫存檔**；回標題後「繼續遊戲」回到 Boss 戰之前（`Portal_F` 自動存檔），Boss 可再挑戰。（2026-12-06 實機驗證：閥門與 Boss 機制見 PR #26；結算畫面、戰鬥 HUD、補給點、戰敗回 `Spawn_DefeatSafe`、回標題再挑戰見 PR #27。補給點目前在 `SC007` 入口佔位，`SC006` 末尾的正式位置待 `SC006` 場景完成）
- [x] **資源經濟檢算**：以「不拿隱藏房裝備、不撿額外補品」的最差路線實際打通 Boss 一次。（2026-12-06 實機驗證，PR #30：無裝備 Atk 15／Def 3、未撿地圖補品，補給點補至 3 瓶，Boss 開戰 HP 100／100，用 1 瓶以 HP 77 獲勝；SC005→SC006 因缺 Portal_E 未實走，以 SC007 直接開局補測）
- [x] **設定頁面功能驗證**：三組音量、PC 低/中/高畫質切換、FPS 上限限制、螢幕震動開關及解析度 15 秒防黑屏復原皆運作正常並持久化於 `settings.json`。（2026-12-06 實機驗證，PR #29：解析度／顯示模式 15 秒還原於 Windows 開發版驗證；FPS 上限 60 實測 59.7；預設值為全螢幕無邊框、原生解析度、VSync 開、FPS 60、中畫質、震動開）

---

## Phase 4：完整對話模組、打磨與最終發行匯出（Release Build）

### 交付清單
- `Dialogue/`：`DialogueModule`（自製分支對話系統，無縫替換 `PlaceholderDialogueService`）。
- **（選做加分項）**：於 `SettingsMenuController` 補上 Input System 自訂改鍵（Rebinding）與 `SaveBindingOverridesAsJson()` 存檔。
- **發行前打包整備**：確認 `CompanyName` 已定案（若尚未設定，必須在第一份測試版發出前完成）；發行資料夾附上 Noto Sans TC 的 `OFL.txt`；移除 Build Settings 中的 `SampleScene` 與 `Battle_Test`；後端維持 **Windows 64-bit Mono**（2026-12-06 決定；IL2CPP 留待專題末期 final version 再評估，見 [00](./00_ARCHITECTURE.md) §9）；設定應用程式 Icon、版本號並關閉 `Development Build`。（2026-12-06 完成：版本 `1.0.0`、移除兩個測試場景、選單「EdenFall/建置發行版」固定非 Development Build 並自動附 `OFL.txt`；F9 在 Editor 仍可載入 `Battle_Test`。App Icon 待美術組交件）
- 完整 3D/2D 音效、打擊回饋與數值微調定版。

### Phase 4 驗收閘門
- [x] `IDialogueService` 替換過程無需修改 `Exploration`、`Combat`、`Core` 任一行業務邏輯；Phase 2 建立的 `DialogueData` 內容資產不需重做即可在 `DialogueModule` 播放。（2026-12-06 實機驗證：`Exploration`／`Combat` 零改動；`Core` 只做格式擴充（`DialogueData` 新增分支欄位、`DialogueResult` 新增可指定結果代碼的建構子），介面不變；既有 8 份對話資產經 EditMode 測試逐句比對一致，並實機走完 `SC003` 換證、`SC004` 交證開戰、戰敗後重新觸發組長戰）
- [ ] **效能驗收**：在負責人筆電上以正式 Release 版遊玩，全程 ≥60fps（目標 100+）；連續遊玩 30 分鐘，記憶體不持續上升；TMP 字型已改用預先烘焙的固定字集。（2026-12-06 首次基準：筆電 RTX 3050 Laptop、1920×1080、高畫質、VSync 關、FPS 無上限，灰盒場景下標題 294／組長戰 322／通關畫面 398 fps；美術進場後須重測）（2026-12-17 字型：`Font_Main_SDF` 改為 Static，字集 `Charset_Main.txt`＝Big5 常用字 5,401＋英數標點＋專案現有文字，共 5,575 字、單張 4096 字圖；罕見字由 Dynamic 備援 `Font_Main_SDF_Fallback` 現場補。正式文本定案後執行選單「EdenFall/重新烘焙主字型」補字一次；`CharsetTests` 會在有新字未烘焙時失敗）
- [ ] **Release `.exe` 實機通關驗證**：從獨立匯出的 Windows 64-bit 執行檔（目前為 Mono；若 final version 改用 IL2CPP，須以 IL2CPP 執行檔重驗此項）（非唯讀或需提權路徑下執行）由 `Bootstrap` → `Title` 新開遊戲一路破關擊敗 `SC007_BossChamber` 並返回 `Title`，全程無軟鎖、存讀檔正常、Debug 熱鍵已完全剝離。

---

## 附錄：已拍板設計決策紀錄（Critique 修正追蹤）

| 議題 | 最終決策 | 對應文件 |
|---|---|---|
| 遊戲啟動與結算外迴圈 | 增設簡易 `Title` 標題畫面，Boss 結算後返回 `Title` | [00](./00_ARCHITECTURE.md), [01](./01_WORLD_AND_FLOW.md) |
| 雙槽存檔「較新者」基準 | 改用遞增 `saveRevision` 判定，同時支援手動指定讀手動/自動槽 | [00](./00_ARCHITECTURE.md) |
| 撤退資源與刷寶漏洞 | 保留玩家戰中損耗 HP/補品、不給掉落物、原 3D 組滿編復活＋`3.0s` 無敵 | [01](./01_WORLD_AND_FLOW.md) |
| 3D 遇敵對應與敵先碰到 | 1 個 3D 實體＝1 組編隊；背襲點積 > 0 或敵追擊衝刺撞擊判定為敵先碰到 | [01](./01_WORLD_AND_FLOW.md) |
| 強制戰殘血死循環防護 | 強制戰／Boss 門前配置免費滿血／補給點；還原位置落於 Trigger 外 | [01](./01_WORLD_AND_FLOW.md) |
| SC004 劇情與組長戰順序 | 交【出境簽證】對話後被組長攔下單挑，勝後開門並記錄旗標 | [01](./01_WORLD_AND_FLOW.md) |
| `AudioListener` 放置 | 唯一駐留於 `Bootstrap`，跟隨當前啟用主相機（`Battle_*` 嚴禁配置） | [00](./00_ARCHITECTURE.md) |
| LMB 普攻 vs 蓄力延遲 | 按下立刻出第一段輕擊（0 延遲），按住滿 `0.25s` 順轉蓄力；禁空中蓄力 | [02](./02_COMBAT_AND_BALANCE.md) |
| 精英怪繞背 vs 蓄力破甲 | 精英正面舉盾會擋下蓄力重擊不破甲；必須繞背或抓空檔蓄力破甲 | [02](./02_COMBAT_AND_BALANCE.md) |
| 完美格擋與遠程彈反 | `0.20s` 完美格擋 0 傷＋震退近戰敵；遠程投射物反彈回擊敵人 | [02](./02_COMBAT_AND_BALANCE.md) |
| 紅光、緩衝與空中規則 | 紅光可用閃避或跳躍躲；後搖全鍵進 `0.15s` 緩衝；空中普攻落地取消 | [02](./02_COMBAT_AND_BALANCE.md) |
| 閥門冷卻與隱藏裝備平衡 | 閥門冷卻調為 `15.0s` / 淋濕 `8.0s`（2026-12-05 再調為冷卻 `20.0s`：15s 時雙閥門可永控）；隱藏房裝備調為 `+3 攻 / +3 甲` | [02](./02_COMBAT_AND_BALANCE.md) |
| 暈眩秒數基準預設 | 普通 `2.0s`、精英 `1.0s`、投擲先制 `3.0s`（全開放 Inspector / SO 可調） | [02](./02_COMBAT_AND_BALANCE.md) |
| 攝影機與 2D 管線方案 | Phase 0（Local 模式）安裝 Cinemachine 3 並建立 `Battle2D_Renderer` | [00](./00_ARCHITECTURE.md), [03](./03_ROADMAP_AND_GATES.md) |
| 設定頁面範圍與細項 | 音效(Master/BGM/SFX) / 畫面(顯示/解析度15s確認/VSync/FPS上限/PC低中高畫質) / 操作(按鍵圖＋震動開關；改鍵列 P4 選做) | [00](./00_ARCHITECTURE.md) |
| 發行匯出與視窗規格 | Windows 64-bit（開發與發行皆 Mono；IL2CPP 留待專題末期 final version 再評估，2026-12-06）、`1920×1080` 全螢幕無邊框、`Bootstrap` 為 Build Index 0 | [00](./00_ARCHITECTURE.md), [03](./03_ROADMAP_AND_GATES.md) |
| `CompanyName` 設定時機 | 2026-12-05 定案為 `Willowfish Studio` 並套用到 PlayerSettings；發出測試版後不得再改 | [00](./00_ARCHITECTURE.md), [03](./03_ROADMAP_AND_GATES.md) |
| 跨模組溝通管道 | 只允許 `CoreServices`、`BattleEvents`、`ExplorationEvents`、`IDialogueService` 四種 | [00](./00_ARCHITECTURE.md) |
| Domain Reload | 維持關閉；所有 static 狀態在 `SubsystemRegistration` 重置 | [00](./00_ARCHITECTURE.md) |
| 狀態資料歸屬 | 實體存在 → `WorldStateRegistry`；道具 → `InventoryManager`；劇情事實 → `StoryFlags` | [00](./00_ARCHITECTURE.md), [01](./01_WORLD_AND_FLOW.md) |
| 開局道具 | 持有【簽證申請表】、投擲物 `0`（上限 `3`，`SC002` 拾取） | [00](./00_ARCHITECTURE.md), [01](./01_WORLD_AND_FLOW.md) |
| 對話與強制戰 | 對話只回報 `DialogueResult`；`ScriptedEncounter` 決定是否開戰；內容資料格式 `DialogueData` 放 Core 並跨 Phase 沿用 | [00](./00_ARCHITECTURE.md), [01](./01_WORLD_AND_FLOW.md) |
| 戰鬥中凍結範圍 | 凍結整個 3D 世界的 `IFreezable`；遇敵判定只在 `Exploration` 狀態生效 | [00](./00_ARCHITECTURE.md) |
| 畫質與平台 | 移除 Mobile 品質等級，PC 三檔 URP Asset | [00](./00_ARCHITECTURE.md), [03](./03_ROADMAP_AND_GATES.md) |
| UI 技術 | uGUI ＋ TextMeshPro（中文動態字型） | [00](./00_ARCHITECTURE.md) |
| Phase 交付對齊驗收 | 最小暫停選單與存檔面板提前到 Phase 1；最小敵人 AI 與戰鬥撤退提前到 Phase 2 | [00](./00_ARCHITECTURE.md), [03](./03_ROADMAP_AND_GATES.md) |

---

## 附錄 B：負責人確認事項（2026-12-04 回覆）

「狀態」欄：**已定案**＝照文件實作；**負責人授權由 Claude 決定**＝已寫入文件，負責人可隨時推翻；**仍待定**＝必須在「最晚定案」前決定。

| # | 項目 | 決定 | 狀態 | 最晚定案 | 文件位置 |
|---|---|---|---|---|---|
| 1 | 讀取通關存檔的行為 | 擊敗 Boss 不寫存檔；回標題後讀檔回到觸發 Boss 戰之前 | 已定案 | — | [00](./00_ARCHITECTURE.md) §6.1、[01](./01_WORLD_AND_FLOW.md) §2 |
| 2 | `SC007` Boss 專用戰場 | 新增 `Battle_Boss` | 已定案 | — | [01](./01_WORLD_AND_FLOW.md) §2、Phase 0 |
| 3 | 投擲物補充規則 | `SC002`／`SC005`／`SC006` 廢品堆與補給點可重複補滿至 3 | 負責人授權由 Claude 決定 | — | [01](./01_WORLD_AND_FLOW.md) §4.1 |
| 4 | 探索中可否喝補品 | 可以，`Q` 立即回復 | 已定案 | — | [01](./01_WORLD_AND_FLOW.md) §4 |
| 5 | 補給點補滿補品／投擲物 | 同時補滿 HP、補品、投擲物 | 已定案 | — | [01](./01_WORLD_AND_FLOW.md) §4.1 |
| 6 | 投擲瞄準的取消方式 | `RMB` 取消；開暫停／對話／傳送自動取消 | 負責人授權由 Claude 決定 | — | [01](./01_WORLD_AND_FLOW.md) §4 |
| 7 | 3D 敵人外觀形式 | — | **仍待定**（Phase 2 先用佔位方塊） | Phase 2 驗收前 | [01](./01_WORLD_AND_FLOW.md) §5.1、[04](./04_ART_AND_ASSET_NAMING.md) |
| 8 | 受擊反應總則 | 照 §2.4 | 負責人授權由 Claude 決定 | — | [02](./02_COMBAT_AND_BALANCE.md) §2.4 |
| 9 | 普通格擋計算 | 先扣護甲再乘倍率、四捨五入、至少 1 | 負責人授權由 Claude 決定 | — | [02](./02_COMBAT_AND_BALANCE.md) §4.1 |
| 10 | 反叛幫組長 | HP 100／Atk 14／Def 8，比照精英規則 | 負責人授權由 Claude 決定（起始值） | — | [02](./02_COMBAT_AND_BALANCE.md) §4.3 |
| 11 | 資源經濟 | 開局補品 2、上限 3、編隊勝利固定掉 1、補給點補滿 | 負責人授權由 Claude 決定（起始值） | — | [02](./02_COMBAT_AND_BALANCE.md) §4.4 |
| 12 | 手感參數 | 見 §6.1 起始值；未蓄滿放開＝取消蓄力不出招 | 負責人授權由 Claude 決定（起始值） | — | [02](./02_COMBAT_AND_BALANCE.md) §6.1 |
| 13 | Boss 階段與招式表 | 兩階段，HP ≤ `150` 轉階段；拍擊／汽水噴吐／紅光衝撞，第二階段加紅光氣泡爆裂（2026-12-05） | 已定案（起始值） | — | [02](./02_COMBAT_AND_BALANCE.md) §4.3 |
| 14 | `SC006` 精英是否汽水系 | 否 | 已定案 | — | [02](./02_COMBAT_AND_BALANCE.md) §4.3 |
| 14a | 遠程敵人 | 新增「遠程小怪」（數值同普通小怪），出現在 `SC005`（非汽水系）與 `SC006`（汽水系）；Boss 汽水噴吐共用同一投射物（2026-12-05） | 已定案 | — | [02](./02_COMBAT_AND_BALANCE.md) §3、§4.3 |
| 15 | 視窗失焦自動暫停 | `Exploration`／`Combat` 自動進 `Paused` | 已定案 | — | [00](./00_ARCHITECTURE.md) §5.1 |
| 16 | 手動存檔讀回原位置與朝向 | 照 `SaveData` 欄位 | 已定案 | — | [00](./00_ARCHITECTURE.md) §6.1.1 |
| 17 | 中文字型 | Noto Sans TC（SIL OFL 1.1） | 負責人授權由 Claude 決定 | — | [00](./00_ARCHITECTURE.md) §1 |
| 18 | `CompanyName` | `Willowfish Studio`（2026-12-05） | 已定案 | — | [00](./00_ARCHITECTURE.md) §9 |
| 19 | 發行編譯後端 | 暫定 Mono；IL2CPP 留待專題末期 final version 再評估（2026-12-06） | 已定案（暫定） | final version 打包前 | [00](./00_ARCHITECTURE.md) §9 |
| 20 | 主角探索外觀 | 由 3D Model 改為 8 方向 2D 逐幀動畫（畫 5 向、左向翻轉）；跳躍與投擲動畫待美術補（2026-12-22） | 已定案 | — | [01](./01_WORLD_AND_FLOW.md) §6、[04](./04_ART_AND_ASSET_NAMING.md) §1 |
