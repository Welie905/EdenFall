# 03. 分階段開發排程與驗收閘門（Phase 0 ～ Phase 4）

> [!IMPORTANT]
> 本文件定義《Eden Fall》的開發順序、環境前置檢查清單與每個階段的**可驗證驗收閘門（Acceptance Gates）**。未通過上一階段驗收前，不進入下一階段功能堆疊。

---

## Phase 0：專案環境整備與管線確認（必須於 Local 模式在 Unity 完成）

> [!WARNING]
> 本階段涉及 `Packages/manifest.json`、URP 設定資產、`.inputactions` 與 `.unity` 場景建立，依專案作業規則 **必須切換回主資料夾（Local 模式）透過 Unity / Unity MCP 執行**，禁止在 Worktree 內修改序列化資產。

### 交付清單
1. **套件安裝**：透過 Package Manager 安裝 Unity 官方 `Cinemachine` 3.x（`com.unity.cinemachine`，Unity Companion License）。
2. **雙 URP Renderer Data 與 PC 三檔畫質建立**：
   - 新增 `Assets/Settings/Battle2D_Renderer.asset`（Renderer 2D Data）。
   - 於 `QualitySettings` 建立 PC 端 **`Low` / `Medium` / `High` 三檔預設**（對應三組 URP Asset，且每組 `Renderer List` 皆須掛入：`[0] 3D Renderer`、`[1] Battle2D_Renderer`）。
3. **音訊 Mixer 與 Input System 重建**：
   - 建立專案主 `AudioMixer`，暴露 `MasterVolume`、`BGMVolume`、`SFXVolume` 三組參數供 `AudioManager` 控制。
   - 編輯 [InputSystem_Actions.inputactions](file:///C:/Users/yqiu2/.gemini/antigravity/worktrees/EdenFall/game_design_spec_critique/Assets/InputSystem_Actions.inputactions)，依 [00_ARCHITECTURE.md](./00_ARCHITECTURE.md) 與 [01_WORLD_AND_FLOW.md](./01_WORLD_AND_FLOW.md) / [02_COMBAT_AND_BALANCE.md](./02_COMBAT_AND_BALANCE.md) 建立 `Exploration`、`Combat`、`UI` 三個 Map。
4. **發行識別與視窗預設（PlayerSettings）**：
   - 設定正式 `CompanyName`（取代 `DefaultCompany`）、`ProductName = EdenFall`、預設解析度 **`1920×1080` 全螢幕無邊框（`FullScreenWindow`）**、`resizableWindow = true`；開發期暫設 `Mono` 後端。
5. **Assembly Definitions 建立**：於 `Assets/Scripts/` 五大目錄建立 `EdenFall.Core.asmdef`、`EdenFall.Exploration.asmdef`、`EdenFall.Combat.asmdef`、`EdenFall.Dialogue.asmdef`、`EdenFall.UI.asmdef`（僅允許單向依賴 `Core`）。
6. **基礎場景建置與 Build Settings 登錄**：建立 `Bootstrap`（**固定為 Build Index 0**）、`Title`、`SC001_Home`、`SC002_AntiqueYard`、`SC003_Guild`、`SC004_Checkpoint`、`SC005_Wasteland`、`SC006_SodaFactory`、`SC007_BossChamber`、`Battle_Test`（Phase 1 Spike 用）及 `Battle_Edge` / `Battle_Wild` / `Battle_Factory`，並全數加入 `EditorBuildSettings`。

### Phase 0 驗收閘門
- [ ] Unity Console 無任何編譯錯誤或 Missing Script 警告。
- [ ] 五個 `.asmdef` 編譯邊界測試通過（在 `Combat` 嘗試引用 `Exploration` 命名空間會觸發編譯錯誤）。

---

## Phase 1：常駐骨幹、探索通道、雙槽存檔與 3D↔2D 架構 Spike

### 核心目標
打通所有底層架構通道，並在 Phase 1 **提前驗證最危險的「3D 探索 ↔ 2D 戰場 Additive 雙管線 + AudioListener 切換」技術風險**，不把架構風險留到 Phase 2。

### 交付清單
- `Core/`：`GameBootstrap`（同步 `[BeforeSceneLoad]` 直啟防呆 + `IResettableSystem` Session 重置）、`GameStateManager`（7 態）、`InputReader`（含切圖 `ResetHeldStates`）、`SceneFlowController`、`SaveSystem` / `SaveData`（原子寫入 + `saveRevision` 判定）、`WorldStateRegistry` / `PersistentId`（GUID 防呆與 `Start()` 比對）、`PlayerStats` / `InventoryManager`、`StoryFlags`、`BattleEvents`、`AudioManager` / `SettingsManager`（唯一 `AudioListener`）。
- `Exploration/`：`Portal` / `SpawnPoint`（錯開回程門外）、`ExplorationCameraRig`（Cinemachine 3 瞬移與局部 `CameraBounds` 綁定）、`ExplorationController`（精簡版 3D 移動與跳躍）。
- `UI/`：`TitleMenuController`（開新局 / 繼續較新者 / 指定讀手動或自動槽 / 系統設定 / 退出）。
- **Spike 測試**：可透過 Debug 按鍵或測試門從 `SC002_AntiqueYard` Additive 疊加載入空殼 `Battle_Test` 再卸載返回。

### Phase 1 驗收閘門
- [ ] **任意場景直啟**：從 `SC001`～`SC004` 任一場景直接按 Play，自動同步載入 `Bootstrap`，玩家正確對齊預設 `SpawnPoint`，Console 零 `NullReferenceException`。
- [ ] **往返傳送無吸回**：`SC001_Home` ↔ `SC002_AntiqueYard` 往返傳送不重複觸發，Cinemachine 鏡頭無阻尼飛行瞬移。
- [ ] **雙槽讀寫驗證**：手動存檔、自動存檔、`saveRevision` 較新者「繼續遊戲」自動判定、指定槽位讀取、以及 `SettingsManager` 設定不隨開新局消失，雙向驗證無誤。
- [ ] **開新局重置驗證**：從遊玩狀態退回 `Title` 點擊「開始新遊戲」，背包含【簽證申請表】、投擲上限 `3`、`WorldStateRegistry` 與 `StoryFlags` 皆徹底清空重置。
- [ ] **3D↔2D 雙管線 Spike 驗證**：進出 `Battle_Test` 期間背景音訊不中斷、`Battle2D_Renderer` 正常渲染無 3D 霧效污染、返回探索後 3D 玩家座標與物理狀態完整恢復。

---

## Phase 2：完整探索遇敵、暫代對話與 2D 戰鬥核心

### 交付清單
- `Dialogue/`：`IDialogueService` 與 `PlaceholderDialogueService`（含佔位立繪槽，供 `SC003` 交表取證與 `SC004` 交證觸發單挑）。
- `Exploration/`：完整版 `ExplorationController`、`BillboardToCamera`（地圖固定 2D NPC 佔位 Plane/Sprite 完全對齊斜 45° 鏡頭）、`Interactable` / `PickupItem`（含免費門前補給點與隱藏房 `+3攻/+3甲` 裝備）、`ThrowableProjectile`、`EncounterTrigger`（3 種開戰型態判定，含背襲點積判定）、`EncounterCoordinator`（3D 端銷毀、撤退復活+3s無敵、敗北還原+3s無敵）、`ExplorationFreezer`。
- `Combat/`：`BattleTransitionManager`、`CombatStateMachine`（零延遲輕擊轉蓄力、禁空中蓄力＋落地取消、`0.15s` 全狀態輸入緩衝、閃避穿身重疊推開）、`CombatDamageCalculator`、`LootDropper`。
- `UI/`：`ExplorationHUDController`（投擲 0~3、補品、HP、F 提示、拋物線瞄準）。
- **單元測試（EditMode Tests）**：覆蓋 `CombatDamageCalculator`（含破甲/繞背/淋濕）、`SaveSystem`（`saveRevision` 比較與原子寫入）與 `WorldStateRegistry` 裝備重算。

### Phase 2 驗收閘門
- [ ] **主線流程與 2.5D 佔位立繪連通**：`SC001` 拿申請表 → `SC002` 撿投擲物 → `SC003` 換出境簽證 → `SC004` 交證觸發組長單挑（`不可撤退`）→ 勝後開 `Portal_D` 並自動存檔；無正式美術下，地圖 NPC 佔位 Plane 於斜 45° 鏡頭全角度面向無穿幫，且對話框可正常顯示／切換佔位立繪。
- [ ] **三種開戰與三種結算驗證**：
  - 投擲命中 3D 敵人：進 2D 首隻帶 `3.0s` 先制暈眩。
  - 背對敵人被撞：進 2D 玩家帶開場硬直。
  - 撤退：保留玩家戰中損耗 HP/補品、不發掉落物、3D 原組滿編復活且獲 `3.0s` 無敵閃爍。
  - 敗北：不讀存檔，依 `PreBattleSnapshot` 還原至戰前 Safe 點＋雙方 `3.0s` 無敵。
- [ ] **戰鬥手感與單元測試通過**：`LMB` 點按無 0.25s 延遲、長按順轉蓄力、閃避可取消所有狀態（取消喝藥不扣數量）、EditMode 測試全綠燈。

---

## Phase 3：敵群 AI、水閥門機制、Boss 戰與完整 UI

### 交付清單
- `Combat/`：`EnemyTurnScheduler`（輪流發 Token ＋ `2.5s` 死鎖強制回收）、`BaseEnemyAI` / `EliteEnemyAI`（舉盾擋正面蓄力、轉身延遲供繞背、紅光衝刺、遠程慢速可彈反）、`BossController`（汽水怪 Boss 階段調度）、`WaterValveMechanism`（`15.0s` CD / `8.0s` 淋濕）、`TelegraphController`（紅光預警）。
- `UI/`：`PauseMenuController`（探索存檔 / 戰鬥強制戰撤退反灰 / 讀檔 / 呼叫設定面板）、`SettingsMenuController`（音效 Master/BGM/SFX、顯示模式與 15 秒解析度確認、VSync/FPS 上限、PC 低中高畫質、按鍵一覽圖、螢幕震動開關、恢復預設）、`BattleHUDController`（血條、破甲/淋濕狀態、操作提示）、`EndingScreenController`（Boss 勝利結算畫面返回 `Title`）。
- **Debug 測試面板（僅 `#if UNITY_EDITOR || DEVELOPMENT_BUILD`）**：一鍵跳關、補滿投擲物/補品、無敵開關、顯示敵人破甲/淋濕倒數與攻擊 Token 狀態，供實機平衡調校。

### Phase 3 驗收閘門
- [ ] **群戰不重疊不罰站**：3 隻混編戰場不同幀重疊出手；打硬直佔權敵人時，超過 `2.5s` Token 自動轉交其他敵人。
- [ ] **精英怪機制驗證**：正面舉盾擋下蓄力重擊不破甲；利用轉身延遲繞背蓄力重擊成功永久破甲＋暈眩 `1.0s`。
- [ ] **Boss 與水機制實機驗證**：無法透過雙閥門 100% 永控淋濕（存在乾/濕節奏窗口）；拿滿隱藏房 `+3/+3` 裝備依然需依賴閥門打法才不會過度刮痧；門前補給點有效防止殘血死循環；勝後自動存檔並進結算畫面回 `Title`。
- [ ] **設定頁面功能驗證**：三組音量、PC 低/中/高畫質切換、FPS 上限限制、螢幕震動開關及解析度 15 秒防黑屏復原皆運作正常並持久化於 `settings.json`。

---

## Phase 4：完整對話模組、打磨與最終發行匯出（Release Build）

### 交付清單
- `Dialogue/`：`DialogueModule`（自製分支對話系統，無縫替換 `PlaceholderDialogueService`）。
- **（選做加分項）**：於 `SettingsMenuController` 補上 Input System 自訂改鍵（Rebinding）與 `SaveBindingOverridesAsJson()` 存檔。
- **發行前打包整備**：移除 Build Settings 中的 `SampleScene` 與 `Battle_Test`；切換後端為 **Windows 64-bit IL2CPP**（確認 `link.xml` / `[Preserve]` 防序列化裁切）；設定應用程式 Icon、版本號並關閉 `Development Build`。
- 完整 3D/2D 音效、打擊回饋與數值微調定版。

### Phase 4 驗收閘門
- [ ] `IDialogueService` 替換過程無需修改 `Exploration`、`Combat`、`Core` 任一行業務邏輯。
- [ ] **Release `.exe` 實機通關驗證**：從獨立匯出的 Windows 64-bit IL2CPP 執行檔（非唯讀或需提權路徑下執行）由 `Bootstrap` → `Title` 新開遊戲一路破關擊敗 `SC007_BossChamber` 並返回 `Title`，全程無軟鎖、存讀檔正常、Debug 熱鍵已完全剝離。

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
| 閥門冷卻與隱藏裝備平衡 | 閥門冷卻調為 `15.0s` / 淋濕 `8.0s`；隱藏房裝備調為 `+3 攻 / +3 甲` | [02](./02_COMBAT_AND_BALANCE.md) |
| 暈眩秒數基準預設 | 普通 `2.0s`、精英 `1.0s`、投擲先制 `3.0s`（全開放 Inspector / SO 可調） | [02](./02_COMBAT_AND_BALANCE.md) |
| 攝影機與 2D 管線方案 | Phase 0（Local 模式）安裝 Cinemachine 3 並建立 `Battle2D_Renderer` | [00](./00_ARCHITECTURE.md), [03](./03_ROADMAP_AND_GATES.md) |
| 設定頁面範圍與細項 | 音效(Master/BGM/SFX) / 畫面(顯示/解析度15s確認/VSync/FPS上限/PC低中高畫質) / 操作(按鍵圖＋震動開關；改鍵列 P4 選做) | [00](./00_ARCHITECTURE.md) |
| 發行匯出與視窗規格 | Windows 64-bit（開發 Mono / 發行 IL2CPP）、`CompanyName` 定版、`1920×1080` 全螢幕無邊框、`Bootstrap` 為 Build Index 0 | [00](./00_ARCHITECTURE.md), [03](./03_ROADMAP_AND_GATES.md) |
