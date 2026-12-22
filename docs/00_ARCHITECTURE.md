# 00. 技術環境、系統架構與核心憲法

> [!IMPORTANT]
> 本文件為《Eden Fall》的**系統架構唯一權威來源（Single Source of Truth）**。任何跨模組通訊、生命週期、渲染與存檔規則均以此文件為準；遊戲玩法流程請見 [01_WORLD_AND_FLOW.md](./01_WORLD_AND_FLOW.md)，戰鬥機制與數值請見 [02_COMBAT_AND_BALANCE.md](./02_COMBAT_AND_BALANCE.md)。

---

## 1. 引擎環境、套件與程式碼規範

- **引擎版本**：Unity `6000.6.8f1`（Supported 鎖定版）。
- **渲染管線**：URP（`com.unity.render-pipelines.universal` `17.6.0`），中低規格預設。
- **核心套件**：
  - `com.unity.inputsystem` (`1.20.1`)：全面使用新版 Input System，嚴禁使用舊版 `UnityEngine.Input`。
  - `com.unity.cinemachine` (`6.6.0`)（Cinemachine 3 系列，Unity Companion License）：Phase 0 已安裝，供 3D 探索鏡頭與瞬移 API (`OnTargetObjectWarped`) 使用。Unity 6.6 起此套件版號改為對齊引擎，`6.6.0` 是本引擎版本唯一相容版本，API 沿用 Cinemachine 3（`Unity.Cinemachine` 命名空間）；連帶安裝依賴 `com.unity.splines`（解析為 `2.9.1`）。
  - `com.unity.test-framework` (`1.8.0`)：Phase 0 已安裝，供 EditMode 測試（測試組件 `EdenFall.Tests.EditMode`，見第 2 節）。
- **UI 技術**：一律使用 **uGUI ＋ TextMeshPro**（`com.unity.ugui`），不使用 UI Toolkit。中文介面使用 **Noto Sans TC**（Google Fonts，SIL Open Font License 1.1，可隨遊戲內嵌發布；發行版需附上 `OFL.txt` 授權檔），建立 TMP 動態 SDF 字型資產（Phase 1）。
- **目標平台**：僅 Windows 64-bit；**不支援手把**，`.inputactions` 只保留 `Keyboard&Mouse` 控制方案。
- **Enter Play Mode 設定（Domain Reload 已關閉）**：專案 `EditorSettings` 啟用 Enter Play Mode Options 且**關閉 Domain Reload**（加快進入 Play）。因此：
  - 所有 `static` 欄位、`static` 事件與靜態旗標（例如 `BattleEvents`、`ExplorationEvents`、`CoreServices`、`GameBootstrap` 直啟判定旗標）**必須**在 `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` 方法中歸零／清空訂閱。
  - 新增任何 `static` 狀態時，同一個 PR 內必須附上對應的重置方法，否則視為未完成。
- **Unity 6 API 規範**：剛體速度與阻尼一律使用 `linearVelocity`、`linearDamping`、`angularDamping`（3D/2D 通用）；場景查詢使用 `FindAnyObjectByType`（`FindFirstObjectByType` 依賴 instance ID 排序，自 Unity 6.6 起標為過時，不再使用）。
- **檔案與文件衛生**：
  - 嚴禁在 `Assets/Scripts/` 下散落 `README.md`；所有設計與架構文件統一置於 `docs/`。
  - 所有公開類別與關鍵方法需附中文 `/// <summary>`；所有 `[SerializeField] private` 欄位必須加上 `[Tooltip("...")]`。
- **Prefab 與 2.5D 表現規範**：強制 **Root–Visuals 分離**（美術資產路徑與命名見 [04_ART_AND_ASSET_NAMING.md](./04_ART_AND_ASSET_NAMING.md)）。
  - `Root`：掛載 `Collider` / `Collider2D`、`Rigidbody` / `Rigidbody2D`、狀態機與核心控制腳本。
  - `Visuals`：作為 `Root` 子物件，承載模型、Sprite、Animator 與特效。探索世界採 **3D 空間本質＋2.5D 圖層堆疊視覺**（主角為 8 方向 2D 逐幀動畫並同樣面向攝影機、環境為多個 2D 圖層在 3D 空間堆疊、固定位置 NPC 為 2D 立繪並於 `Visuals` 掛載 `BillboardToCamera` 完全對齊斜 45° 攝影機平面）；2D 翻面與 Billboard 旋轉僅作用於 `Visuals`，嚴禁旋轉或翻轉 `Root` 碰撞體。2.5D 物件優先採 Alpha Clipping（Cutout）避免斜角半透明排序閃爍。

---

## 2. 模組邊界與 Assembly Definition（`.asmdef`）

為在編譯期徹底杜絕循環引用，五大腳本目錄必須各自配置獨立的 `.asmdef`（不僅依賴口頭約定）：

| 目錄與 Assembly 名稱 | 允許依賴的內部模組 | 核心職責 |
|---|---|---|
| `Assets/Scripts/Core/` (`EdenFall.Core`) | 無（最底層） | 全域單例、服務註冊 (`CoreServices`)、狀態機、輸入封裝、存檔、世界旗標、事件匯流排 (`BattleEvents` / `ExplorationEvents`)、通用資料載體與介面 (`IDialogueService`、`DialogueData`、`BattleEncounterProfile`、`SceneInfo`) |
| `Assets/Scripts/Exploration/` (`EdenFall.Exploration`) | 僅 `EdenFall.Core` | 3D 移動投擲、門與出生點、3D 探索鏡頭、3D 遇敵觸發與 **3D 端戰前凍結／戰後還原協調 (`EncounterCoordinator`)** |
| `Assets/Scripts/Combat/` (`EdenFall.Combat`) | 僅 `EdenFall.Core` | 2D 戰鬥狀態機、傷害與破甲計算、敵人 AI、群戰調度、Boss 與水閥門、2D 戰鬥流程控制 |
| `Assets/Scripts/Dialogue/` (`EdenFall.Dialogue`) | 僅 `EdenFall.Core` | 實作 `IDialogueService`（Phase 2 暫代框 → Phase 4 完整對話模組） |
| `Assets/Scripts/UI/` (`EdenFall.UI`) | 僅 `EdenFall.Core` | 標題畫面、探索 HUD、戰鬥 HUD、動態暫停選單、結算畫面、共用過場元件（淡入淡出、戰敗過場、Toast） |
| `Assets/Tests/EditMode/` (`EdenFall.Tests.EditMode`) | `EdenFall.Core`（及受測模組） | 純邏輯 EditMode 測試；僅限 Editor 平台，不進入建置 |

> [!CAUTION]
> **跨界橋接鐵則**：`Combat` 與 `Exploration` 嚴禁互相引用。進入/結束戰鬥時的「3D 端凍結、戰敗座標/敵群還原、撤退 3 秒無敵」一律由 `Exploration/` 的 `EncounterCoordinator` 訂閱 `Core/BattleEvents` 自行處理，不得由 `Combat/` 直接存取 3D 玩家或 3D 敵人。

```mermaid
flowchart TD
    UI["EdenFall.UI<br/>(標題 / HUD / 暫停 / 結算)"] --> Core["EdenFall.Core<br/>(GameState / Input / Save / WorldState / BattleEvents)"]
    Exp["EdenFall.Exploration<br/>(3D移動 / Portal / 鏡頭 / EncounterCoordinator)"] --> Core
    Combat["EdenFall.Combat<br/>(2D狀態機 / AI / 傷害 / BattleTransition)"] --> Core
    Dlg["EdenFall.Dialogue<br/>(Placeholder / 完整對話實作)"] --> Core

    Exp -. "透過 BattleEvents 解耦通知" .- Combat
```

### 2.0 跨模組溝通管道總覽（唯一允許的四種方式）

| 管道（皆在 `Core`） | 方向 | 用途 |
|---|---|---|
| `CoreServices`（服務註冊） | 任意模組 → Core 單例／介面 | 取得 `GameStateManager`、`SaveSystem`、`PlayerStats`、`IDialogueService` 等。Bootstrap 物件於 `Awake()` 呼叫 `CoreServices.Register<T>(this)`；其他物件**只能在 `Start()` 之後** `CoreServices.Get<T>()`。不另用 `FindAnyObjectByType` 找單例（`FindAnyObjectByType` 僅用於 Editor 工具與場景內查找） |
| `BattleEvents`（static 事件） | Exploration ↔ Combat ↔ UI | 開戰請求、戰鬥結束（勝利／撤退／敗北）、撤退請求、敵方 HUD 狀態廣播 |
| `ExplorationEvents`（static 事件） | Exploration → UI | 可互動提示出現／消失、投擲物數量變化（HUD 不得直接讀 Exploration 腳本） |
| `IDialogueService` ＋ `DialogueData` / `DialogueResult` | Exploration → Dialogue → 任意訂閱者 | 啟動對話；對話結束時以 `DialogueResult`（結果代碼）通知，由發起端自行決定後續（例如觸發強制戰） |

> Core 單例自身的資料變化（`PlayerStats.OnHpChanged`、`InventoryManager.OnChanged`、`GameStateManager.OnStateChanged`）以該單例上的 C# 事件公開，訂閱一律在 `OnEnable`/`Start` 之後、取消訂閱在 `OnDisable`。

### 2.1 全系統模組接線與資料流總圖（Completeness Wiring Diagram）

為驗證所有系統之間「無孤島模組、無越界呼叫、資料流完全閉環」，全遊戲執行期接線架構如下：

```mermaid
flowchart LR
    subgraph Boot["Bootstrap / Core (EdenFall.Core)"]
        GB["GameBootstrap<br/>(初始化與Session重置)"]
        GSM["GameStateManager<br/>(7態全域狀態機)"]
        IR["InputReader<br/>(Map切換與清空)"]
        SFC["SceneFlowController<br/>(7步傳送與戰場載卸)"]
        SS["SaveSystem<br/>(雙槽原子寫入/較新序號)"]
        WSR["WorldStateRegistry &<br/>StoryFlags"]
        PS["PlayerStats &<br/>InventoryManager"]
        BE["BattleEvents<br/>(開戰/結算/撤退請求/HUD狀態)"]
        XE["ExplorationEvents<br/>(互動提示/投擲數)"]
        CS["CoreServices<br/>(服務註冊)"]
        AM["AudioManager &<br/>SettingsManager<br/>(唯一 AudioListener)"]
        IDLG["IDialogueService &<br/>DialogueData/Result"]
    end

    subgraph Exp["3D 探索層 (EdenFall.Exploration)"]
        EC["ExplorationController &<br/>ThrowableProjectile"]
        PS_P["Portal & SpawnPoint &<br/>ExplorationCameraRig"]
        INT["Interactable / PickupItem /<br/>FlagGatedObject"]
        EN3["ExplorationEnemy<br/>(巡邏/追擊/衝刺)"]
        SE["ScriptedEncounter<br/>(對話結果→強制戰)"]
        ET["EncounterTrigger &<br/>PreBattleSnapshot"]
        ECO["EncounterCoordinator &<br/>ExplorationFreezer"]
    end

    subgraph Cbt["2D 戰鬥層 (EdenFall.Combat)"]
        BTM["BattleTransitionManager"]
        CSM["CombatStateMachine & Player2DMotor &<br/>Hitbox2D/Hurtbox2D & CombatDamageCalculator"]
        AI["EnemyTurnScheduler &<br/>EnemyAI / BossController / EnemyProjectile2D"]
        MEC["WaterValve & Telegraph &<br/>LootDropper & BattleCamera2D"]
    end

    subgraph Dlg["對話層 (EdenFall.Dialogue)"]
        DLGM["Placeholder /<br/>DialogueModule"]
    end

    subgraph UILayer["介面層 (EdenFall.UI)"]
        TUI["TitleMenu &<br/>EndingScreen"]
        EHUD["ExplorationHUD"]
        PUI["PauseMenuController &<br/>LoadSavePanel & ConfirmDialog &<br/>SettingsMenuController"]
        BHUD["BattleHUDController"]
        FX["ScreenFader & DefeatOverlay &<br/>ToastNotifier"]
    end

    GB --> GSM & SS & WSR & PS & AM
    GB -->|Awake 註冊單例| CS
    GSM -->|切換Map| IR
    TUI -->|新局/讀檔/設定| GB & SS & AM & SFC
    EC & INT -->|觸發對話| IDLG
    DLGM -.->|實作| IDLG
    DLGM -->|通知對話起迄| GSM
    DLGM -->|依 DialogueData 給/收道具與旗標| PS & WSR
    IDLG -->|對話結束結果| SE
    SE -->|發布強制戰開戰請求| BE
    EC & INT -->|互動提示/投擲數| XE
    XE --> EHUD
    PS_P -->|傳送與自動存檔| SFC & SS
    INT -->|拾取與旗標| WSR & PS
    EN3 -->|碰撞/背襲| ET
    ET -->|發布開戰請求| BE
    BE -->|通知3D凍結/還原/無敵| ECO
    BE -->|通知2D載入/撤退請求| BTM
    BTM -->|Additive載卸戰場| SFC
    BTM --> CSM & AI & MEC
    CSM & MEC -->|讀寫HP/掉落/道具| PS
    CSM & AI & MEC -->|發布HUD與Boss勝敗事件| BE
    PUI -->|手動存讀檔/設定| SS & AM
    PUI -->|讀檔/返回標題| GB & SFC
    PUI -->|發布撤退請求| BE
    GSM -->|同步狀態與暫停UI| TUI & PUI & EHUD & BHUD
    PS & WSR -->|血量/補品/投擲數| EHUD & BHUD
    BE -->|敵方HP/破甲/淋濕廣播| BHUD
    BE -->|最終戰勝利| SFC
    SFC -->|淡入淡出/戰敗過場| FX
```

> [!NOTE]
> **透過全系統接線圖驗證出的三項架構邊界規範**：
> 1. **`UI → Combat` 撤退解耦**：`PauseMenuController`（`UI/`）不可直接呼叫 `BattleTransitionManager`（`Combat/`）；點擊「戰鬥撤退」時透過 `BattleEvents.RaiseRetreatRequested()` 發布，由 `BattleTransitionManager` 訂閱執行。
> 2. **`Combat → UI` 戰場狀態廣播**：`BattleHUDController`（`UI/`）不可直接讀取 `Combat/` 內的敵人腳本；敵人血量、破甲與【淋濕】倒數統一經由 `BattleEvents` 發布純資料事件更新 HUD。
> 3. **補齊 `Ending` 全域狀態**：通關 Boss 後進入結算畫面時不可停留在 `Combat` 或 `Exploration`，必須切入專屬的 `Ending` 狀態鎖定 ESC 暫停與存檔。
> 4. **`Exploration → UI` 提示解耦**：`ExplorationHUDController` 不可讀取 `Interactable` 或 `ExplorationController`；`F` 鍵提示與投擲數經 `ExplorationEvents` 取得。投擲拋物線與落點指示屬世界空間表現，由 `Exploration/` 以 `LineRenderer` 自行繪製，不放在 HUD。
> 5. **`Dialogue → 強制戰` 解耦**：對話模組只回報 `DialogueResult`，不得發起開戰；由掛在 NPC 上的 `ScriptedEncounter`（`Exploration/`）訂閱結果並組裝 `BattleContext`。對話內容中的「給予／收回道具、設定旗標」以 `DialogueData` 內的資料指令描述，由對話實作呼叫 Core 單例執行，確保 Phase 4 替換實作時內容資料不必重做。
> 6. **最終戰勝利流程**：`BattleTransitionManager` 於最終戰（`BattleContext.IsFinalBattle = true`）勝利時照常發布勝利事件；`SceneFlowController` 訂閱後依序執行「卸載戰場 → 狀態切 `Ending` → 顯示 `EndingScreenController`」，**不寫存檔**（見 §6.1）。

---

## 3. 常駐架構 (`Bootstrap`) 與任意場景直啟防呆

- **常駐策略**：所有跨場景常駐物件集中於 **`Bootstrap` 場景**（含 3D 玩家本體），**嚴禁使用 `DontDestroyOnLoad`**。
- **任意場景直啟與初始化時序（Initialization Barrier）**：
  1. 於核心啟動類別使用 `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]`。
  2. 偵測若當前不是從 `Bootstrap` 啟動（例如開發時直接在 `SC002_AntiqueYard` 按 Play）：
     - **以同步 `SceneManager.LoadScene("Bootstrap", LoadSceneMode.Additive)`** 立即載入常駐場景，確保 `Core` 單例在當前測試場景物件的 `Start()` 執行前已完成 `Awake()` 初始化。
     - 標記測試場景為 `ActiveScene`，並透過 `GameBootstrap` 將 3D 玩家對齊該場景預設 `SpawnPoint`（每個探索場景必須恰有一個 `SpawnPoint` 勾選 `IsDefault`）。
     - 直啟場景若為 `Title`，進入 `Title` 狀態；若為 `Battle_*`（例如 `Battle_Test`），以 Debug 用的預設 `BattleContext` 直接開戰，僅限 `#if UNITY_EDITOR || DEBUG`。
  3. **生命週期防呆契約**：所有場景物件（例如 `PersistentId`）讀取 `WorldStateRegistry` 或 `StoryFlags` 的邏輯**一律放在 `Start()`（或訂閱初始化完成事件）**，嚴禁在 `Awake()` 存取跨場景單例，避免直啟時序競態。

### `Bootstrap` 場景必備常駐物件清單
1. `GameBootstrap`（初始化總管與 Session 重置協調）
2. `GameStateManager`（全域 7 態狀態機）
3. `InputReader`（Input System Action Maps 管理與按鍵清空）
4. `SceneFlowController`（探索切換與 2D 戰場 Additive 載卸載）
5. `SaveSystem`（雙槽位原子存檔讀檔）
6. `WorldStateRegistry`（場景實體存活與裝備拾取狀態登記）
7. `StoryFlags`（劇情與道具關鍵旗標）
8. `PlayerStats` / `InventoryManager`（玩家數值、補品與投擲物計數）
9. `AudioManager` / `SettingsManager`（音訊、音量與解析度設定）＋ **全遊戲唯一的 `AudioListener`**
10. **全遊戲唯一的 `EventSystem`**（搭配 `InputSystemUIInputModule`）
11. `Player3DRoot`（3D 玩家實體，掛 `ExplorationController`、`EncounterTrigger`）與 `ExplorationCameraRig`（含 `CinemachineBrain`）
12. `ExplorationFreezer` / `EncounterCoordinator`（3D 端戰鬥協調，常駐以便跨探索場景持續訂閱 `BattleEvents`）
13. **常駐 UI Canvas**：`ExplorationHUDController`、`BattleHUDController`、`PauseMenuController`、`LoadSavePanel`、`ConfirmDialog`、`SettingsMenuController`、`EndingScreenController`、`ScreenFader` / `DefeatOverlay` / `ToastNotifier`
14. **對話服務宿主**：`IDialogueService` 實作（Phase 2 `PlaceholderDialogueService`，Phase 4 `DialogueModule`）與其對話框 View（對話框畫面屬 `Dialogue/` 模組自有，不放在 `UI/`）

> `Title` 場景只放 `TitleMenuController` 與標題畫面美術；`LoadSavePanel`、`ConfirmDialog`、`SettingsMenuController` 由常駐 Canvas 提供，`Title` 與 `Paused` 共用同一份。

### 3.1 非探索狀態下的玩家實體處置
- `Title` 與 `Ending` 狀態：`Player3DRoot` 停用控制腳本、剛體轉 `isKinematic`、隱藏 `Visuals`（沿用 `ExplorationFreezer` 的凍結 API），並停用探索相機；不得 `SetActive(false)` 整個 `Root`。
- `Ending` 為疊加在當前畫面上的常駐 UI，不另載場景；選擇「返回標題」時走 3.2 的拆除流程。

### 3.2 返回標題／讀檔取代的拆除流程（由 `SceneFlowController` 執行）
1. 狀態切 `Transitioning`，`ScreenFader` 淡出；若 `Time.timeScale = 0` 先恢復為 `1`。
2. 若有載入中的 `Battle_*`：發布 `BattleEvents` 的「強制中止」通知（不結算、不發掉落），卸載戰場。
3. 卸載當前探索場景；凍結 `Player3DRoot`（見 3.1）。
4. 返回標題：載入 `Title`，狀態切 `Title`。讀檔取代：`GameBootstrap` 對所有 `IResettableSystem` 呼叫 `ApplySaveData(SaveData)`，載入存檔場景並對齊位置，狀態切 `Exploration`。
5. `ScreenFader` 淡入。

---

## 4. 3D / 2D 雙世界隔離：渲染、音訊與時間機制

### 4.1 渲染管線與場景隔離
- **雙 Renderer Data**：於 PC 三檔畫質 URP Asset（`PC_Low_RPAsset` / `PC_Medium_RPAsset` / `PC_High_RPAsset`）的 `m_RendererDataList` 皆註冊兩套管線（專案僅支援 Windows，Phase 0 移除 `Mobile` 品質等級與 `Mobile_RPAsset` / `Mobile_Renderer`）：
  - Index `0`：`PC_Renderer`（3D 探索專用）
  - Index `1`：`Battle2D_Renderer`（2D 戰鬥專用，Phase 0 建立）
- **空間與光照隔離**：
  - `Battle_*` 場景採用**座標錯開**（如 X 軸 `+1000`）＋ **專用 Layer / Culling Mask** 隔離 3D 世界。
  - `Battle_*` 戰場物件使用 **2D 專用燈光或 Unlit 材質**，不依賴 3D 探索場景的 `Directional Light` 與全域霧效。
  - 進入戰鬥時由 `ExplorationFreezer` 停用 3D 探索相機（及其 `CinemachineBrain`）與 3D 探索用 `Volume`；2D 戰鬥相機指定 Renderer Index `1` 並排除 3D Layer。
  - `SetActiveScene` 在戰鬥期間**維持指向當前 3D 探索場景**（避免切換破壞 3D 光照烘培狀態）；戰鬥中動態生成的粒子或投射物必須明確指定父物件於 `Battle_*` 場景根節點下。
  - 嚴禁在任何 `Battle_*` 場景放置 `EventSystem`、`AudioListener`、`CinemachineBrain` 或全域 `Volume`。

### 4.2 `AudioListener` 唯一駐留規範（修正靜音矛盾）
- 全遊戲僅在 `Bootstrap` 常駐的 `AudioManager`（或獨立常駐節點）掛載 **唯一的 `AudioListener`**。
- `ExplorationFreezer` 進入戰鬥時**只停用 3D 探索相機，不再停用 `AudioListener`**；`AudioManager` 自動將該唯一 `AudioListener` 的位置/朝向同步至當前啟用的主相機（3D 探索相機或 2D 戰鬥相機），確保進出戰鬥音訊無縫不斷線。

### 4.3 時間控制與 ESC 暫停規範（修正 `timeScale` 矛盾）
區分「**進戰鬥凍結 3D 世界**」與「**ESC 暫停全局凍結**」兩種完全不同的機制：

| 情境 | 是否使用 `Time.timeScale = 0` | 實作方式與禁忌 |
|---|---|---|
| **進入 2D 戰鬥凍結 3D 世界** | **嚴禁使用**（需保持 `timeScale = 1` 讓 2D 戰鬥運作） | 由 `ExplorationFreezer` 停用 3D 探索控制腳本、3D 剛體轉 `isKinematic`、關閉 3D 玩家 `Visuals` 並停用探索相機；嚴禁對 3D 玩家呼叫 `SetActive(false)`。**凍結範圍涵蓋整個 3D 世界的動態物件**：所有實作 `IFreezable`（Core 介面）的物件（`ExplorationEnemy`、飛行中的 `ThrowableProjectile`、移動機關）同步暫停，解凍時恢復。 |
| **ESC 暫停選單** | **統一使用 `Time.timeScale = 0`** | 確保物理、剛體、Animator 與遊戲邏輯全面凍結。所有戰鬥與探索計時必須使用 `Time.deltaTime`（**禁 `unscaledDeltaTime`、`WaitForSecondsRealtime` 及以 Animation Event 驅動遊戲邏輯**）。例外：暫停選單與 UI 過場動畫必須使用 unscaled 時間。 |
| **戰鬥頓幀（Hit Stop）** | **不使用 0**（只在 `Combat` 狀態短暫降到約 `0.05`） | 由 Core 的 `HitStopController`（Bootstrap 常駐，`IHitStopService`）統一控制，觸發端為 Combat 的 `HitStopDriver`。**不修改 `GameStateManager`，由頓幀讓路**：只在 `Combat` 狀態生效；全域狀態一切換即結束頓幀，切到 `Paused` 時不碰 `timeScale`（已由 `GameStateManager` 設為 0），其他狀態還原為 1。多個請求不疊加，取較長時長與較低倍率。**例外：頓幀自身的倒數使用 `unscaledDeltaTime`**（遊戲時間已被放慢；2026-12-06 負責人同意）。 |

- **遇敵判定只在 `Exploration` 狀態生效**：`EncounterTrigger` 與 `ExplorationEnemy` 的追擊／衝刺邏輯在 `Dialogue`、`Transitioning`、`Paused`、`Combat`、`Title`、`Ending` 狀態下一律停用，防止對話或過場中被撞入戰鬥。
- **切換 Action Map 按鍵殘留防呆（Input Flush）**：每當 `InputReader` 從 `Exploration` 或 `Combat` 切換至 `UI` / `Disabled` 時，必須立即執行一次 `ResetHeldStates()`，強制清除所有持續按住的旗標（移動軸歸零、結束格擋、重置長按蓄力計時），避免暫停或對話結束後角色卡鍵。

---

## 5. 全域狀態機 (`GameStateManager`) 與輸入切換矩陣

全域主狀態擴充為 **7 態**（取代原本僅 3 態的模糊設計）：

| 主狀態 | 啟用之 Action Map | 允許按 ESC 暫停 | 允許手動存檔 | 說明 |
|---|---|---|---|---|
| `Title` | `UI` | 否 | 否 | 標題畫面（開始新遊戲 / 繼續 / 讀檔 / 設定 / 退出） |
| `Exploration` | `Exploration` | **是** | **是** | 3D 探索自由活動 |
| `Dialogue` | `UI` | **否** | **否** | 對話進行中，鎖定探索與存檔，防止存下對話中間態 |
| `Transitioning` | `Disabled` | **否** | **否** | Portal 7 步傳送、進出戰過場、敗北還原過場、結算轉換中 |
| `Combat` | `Combat` | **是** | **否** | 2D 橫向戰鬥中（暫停選單的「存檔」改為「戰鬥撤退」） |
| `Paused` | `UI` | **是**（按 ESC 恢復） | 僅探索暫停 | 記錄 `PreviousState`（僅可能為 `Exploration` 或 `Combat`），恢復時還原 |
| `Ending` | `UI` | **否** | **否** | Boss 勝利後之通關結算畫面（不寫存檔），僅允許返回標題 |

> `Disabled` 不是 `.inputactions` 內的 Map，而是 `InputReader` 停用所有 Map 的狀態。

### 5.1 合法狀態轉換表
`GameStateManager` 只接受下列轉換，其餘一律拒絕並在 Development Build 輸出警告：

| 從 | 可轉往 |
|---|---|
| `Title` | `Transitioning` |
| `Exploration` | `Dialogue`、`Transitioning`、`Paused` |
| `Dialogue` | `Exploration`、`Transitioning`（對話結果觸發強制戰） |
| `Transitioning` | `Exploration`、`Combat`、`Title`、`Ending` |
| `Combat` | `Paused`、`Transitioning` |
| `Paused` | `PreviousState`（恢復）、`Transitioning`（讀檔／返回標題／撤退） |
| `Ending` | `Transitioning`（返回標題） |

- 視窗失去焦點（Alt+Tab）時：`Exploration` / `Combat` 自動進入 `Paused`；其他狀態不處理。

---

## 6. 存檔系統、Single Source of Truth 與 Session 重置契約

### 6.1 雙槽位存檔與「較新者」判定
- **槽位配置**：手動存檔 1 格（`save_manual.json`，僅探索 ESC 暫停觸發）＋ 自動存檔 1 格（`save_auto.json`，僅正向抵達 `Portal_D/E/F` 時觸發）。
- **通關不寫存檔**：擊敗 Boss 後不寫入任何存檔。通關後從標題「繼續遊戲」或讀檔，會回到觸發 Boss 戰之前的最近存檔（通常是正向抵達 `Portal_F` 時的自動存檔），玩家可再挑戰 Boss。
- **原子寫入**：一律先寫入 `.tmp` 暫存檔並 Flush，確認寫入成功後再覆蓋目標 `.json` 檔案。
- **「較新者」判定基準（修正時鐘漏洞）**：`SaveData` 內建全遊戲單調遞增整數 `saveRevision`（每次存檔時取目前雙槽最大值 `+ 1`），**嚴禁使用系統本機時間戳比對新舊**；另同步記錄人類可讀的 `displayTimestamp`、`sceneDisplayName` 與 `playerHp` 供讀檔卡片展示，並實作 JSON 損毀容錯提示。
  - 標題畫面「繼續遊戲」自動讀取 `saveRevision` 較高者；同時於標題畫面與暫停選單提供「讀取存檔面板（手動／自動兩張卡片）」的明確入口，允許玩家反悔退回上次手動檔。

### 6.1.1 `SaveData` 欄位總表（唯一定義處）

| 欄位 | 型別 | 說明 |
|---|---|---|
| `saveVersion` | `int` | 存檔格式版本，從 `1` 起；讀到不支援的版本顯示「存檔損毀或版本不相容」 |
| `saveRevision` | `int` | 單調遞增序號（較新者判定） |
| `displayTimestamp` | `string` | 人類可讀存檔時間，僅供卡片顯示 |
| `sceneName` / `sceneDisplayName` | `string` | 場景檔名／卡片顯示名稱（顯示名稱取自 `SceneInfo`） |
| `spawnPointId` | `string` | 自動存檔使用；讀檔時對齊此 `SpawnPoint` |
| `playerPosition` / `playerYaw` | `Vector3` / `float` | 手動存檔使用；讀檔時還原至存檔當下位置與朝向（手動存檔只在 `Exploration` 暫停時可行，位置必在可站立處） |
| `playerHp` | `int` | 目前 HP |
| `potionCount` / `throwableCount` | `int` | 補品數、投擲物數 |
| `keyItems` | `List<string>` | 關鍵道具（例如 `VisaApplication`、`ExitVisa`） |
| `storyFlags` | `List<string>` | 已成立的劇情旗標 |
| `worldStateIds` | `List<string>` | `WorldStateRegistry` 已登記的 `PersistentId`（已擊敗敵人、已拾取物） |
| `playTimeSeconds` | `float` | 累計遊玩時間（供結算畫面摘要） |

- 讀檔時 `spawnPointId` 有值則對齊出生點，否則使用 `playerPosition` / `playerYaw`。
- `SaveData` 只存「事實」，不存可推導的數值（例如裝備加成後的 Atk/Def）。

### 6.2 Single Source of Truth（單一資料來源原則）
- **系統設定分離**：音量與解析度等系統設定由 `SettingsManager` 獨立儲存於 `PlayerPrefs`（或 `settings.json`），**嚴禁寫入 `SaveData`**，確保開新局或清除存檔不重置玩家設定。
- **裝備加成不重複儲存**：`WorldStateRegistry` 唯一記錄隱藏房兩件裝備的 `PersistentId`（是否已拾取）。`PlayerStats` 於開新局、讀檔取代或拾取時，**即時依 `WorldStateRegistry` 重新計算 `+3 攻 / +3 甲` 加成**，不在 `SaveData` 另存疊加後的屬性數值。
- **三種狀態的唯一歸屬**（同一件事只能記在一處）：

  | 資料 | 唯一歸屬 | 範例 |
  |---|---|---|
  | 場景實體是否存在（敵人已擊敗、道具／裝備已拾取） | `WorldStateRegistry` | 小怪編隊、隱藏房攻擊裝、隱藏房護甲裝 |
  | 可持有、可消耗、可交出的道具 | `InventoryManager` | 【簽證申請表】、【出境簽證】、補品、投擲物 |
  | 不對應實體或道具的劇情事實 | `StoryFlags` | `RebelLeaderDefeated`、`SodaBossDefeated` |

  其他系統要問「有沒有某件東西」時，一律查詢該資料的唯一歸屬，不另存副本。
- **Session 重置契約 (`IResettableSystem`)**：從標題畫面點擊「開始新遊戲」或「讀檔取代」時，由 `GameBootstrap` 統一呼叫所有常駐系統的 `ResetSession()`（或 `ApplySaveData(SaveData)`）：清空並重建 `WorldStateRegistry`、`StoryFlags`、恢復 `PlayerStats` 初值、初始化 `InventoryManager`（持有【簽證申請表】、投擲物 `0`／上限 `3`、補品初始值見 [02](./02_COMBAT_AND_BALANCE.md) §4.4），避免上一輪記憶體狀態殘留。

---

## 7. 全專案腳本架構總表（核心與基礎設施修正版）

> [!NOTE]
> 以下為修正跨界依賴與補齊遺漏模組後的完整腳本分層。各系統細部規格分別詳載於 [01_WORLD_AND_FLOW.md](./01_WORLD_AND_FLOW.md) 與 [02_COMBAT_AND_BALANCE.md](./02_COMBAT_AND_BALANCE.md)。

| 腳本名稱 | 所屬目錄 (`.asmdef`) | 核心職責 | 開發階段 |
|---|---|---|---|
| `GameBootstrap` | `Core/` | `[BeforeSceneLoad]` 同步載入防呆、Session 重置、初始化協調 | Phase 1 |
| `CoreServices` | `Core/` | **新增**：服務註冊與取得（`Register<T>` / `Get<T>`），static 狀態於 `SubsystemRegistration` 清空 | Phase 1 |
| `SceneInfo` | `Core/` | **新增**：每個探索場景一份（場景根物件元件），提供 `sceneDisplayName`、場景 BGM、對應 `Battle_*` 場景名、`CameraBounds` 參考 | Phase 1 |
| `GameStateManager` | `Core/` | 維護 7 態全域狀態機、控制 `timeScale` 與發布狀態切換事件 | Phase 1 |
| `InputReader` | `Core/` | 封裝 Input System Maps (`Exploration`/`Combat`/`UI`/`Disabled`) 與切圖按鍵清空 | Phase 1 |
| `SceneFlowController` | `Core/` | 7 步傳送時序、Additive 載卸載 2D 戰場、標題/探索場景流轉 | Phase 1 |
| `SaveSystem` / `SaveData` | `Core/` | 雙槽 JSON 原子寫入、`saveRevision` 較新判定、指定槽位讀取 API | Phase 1 |
| `WorldStateRegistry` / `PersistentId` | `Core/` | 實體存續與裝備拾取登記、Editor GUID 防呆、`Start()` 比對銷毀 | Phase 1 |
| `PlayerStats` / `InventoryManager` | `Core/` | 玩家 HP、補品數、投擲物 (上限 3)、關鍵道具（簽證申請表、出境簽證）、依 `WorldState` 重算裝備加成；資料變化以 C# 事件公開 | Phase 1 |
| `StoryFlags` | `Core/` | 不對應實體或道具的劇情旗標（`RebelLeaderDefeated`、`SodaBossDefeated`） | Phase 1 |
| `BattleEvents` | `Core/` | 跨模組事件匯流排（開戰請求、勝利/撤退/敗北結算、強制中止、撤退請求、敵方 HUD 狀態廣播） | Phase 1 |
| `ExplorationEvents` | `Core/` | **新增**：探索層 → UI 事件（互動提示出現/消失、投擲物數量變化） | Phase 2 |
| `IFreezable` | `Core/` | **新增**：可被 `ExplorationFreezer` 凍結／解凍的 3D 動態物件介面 | Phase 2 |
| `BattleContext` / `PreBattleSnapshot` / `BattleSession` | `Core/` | 遇敵載體（含 `IsForced`、`IsFinalBattle`、勝利後要設定的 `StoryFlags` 鍵）、敵編隊上限 3、戰前記憶體快照；`BattleSession` 在一場戰鬥期間持有兩者 | Phase 1~2 |
| `EnemyData` | `Core/` | 敵人數值 `ScriptableObject`（HP/Atk/Def/汽水標記/紅光/暈眩秒數） | Phase 2 |
| `BattleEncounterProfile` | `Core/` | **新增**：編隊 `ScriptableObject`（`EnemyData[]` 1～3 隻、戰場場景名、掉落表），由 3D 敵人或 `ScriptedEncounter` 引用 | Phase 2 |
| `IDialogueService` | `Core/` | 通用對話啟動、結束與狀態查詢解耦介面（含 `SpeakerData` 立繪槽位與佔位 fallback） | Phase 2 |
| `DialogueData` / `DialogueResult` | `Core/` | **新增**：對話內容資料格式（台詞、說話者、給予/收回道具、設定旗標等資料指令）與結束結果代碼；Placeholder 與 Phase 4 完整模組共用同一格式 | Phase 2 |
| `AudioManager` / `SettingsManager` | `Core/` | 唯一 `AudioListener` 跟隨、AudioMixer 對數音量、顯示/畫質/FPS 上限與震動開關（獨立持久化） | Phase 1 |
| `Portal` / `SpawnPoint` | `Exploration/` | 雙向傳送門與錯開門外之出生點、正向觸發自動存檔 | Phase 1 |
| `ExplorationCameraRig` | `Exploration/` | Cinemachine 3 固定斜 45° 俯視跟隨、`OnTargetObjectWarped` 瞬移、場景 `CameraBounds` 綁定 | Phase 1 |
| `BillboardToCamera` | `Exploration/` | **新增**：掛於地圖固定 NPC（2D 立繪 `Visuals`），使其旋轉完全對齊斜 45° 探索攝影機平面防穿幫 | Phase 2 |
| `ExplorationController` | `Exploration/` | 3D 移動、跳躍、互動觸發與 LMB 投擲（含世界空間拋物線／落點 `LineRenderer`）（P1 精簡版 / P2 完整版） | Phase 1~2 |
| `Interactable` / `PickupItem` | `Exploration/` | 3D `F` 鍵互動、補品/裝備/補給點觸發與 `WorldState` 登記 | Phase 2 |
| `ThrowableProjectile` | `Exploration/` | 投擲物拋物線飛行，命中 3D 敵人觸發先制開戰 | Phase 2 |
| `ExplorationEnemy` | `Exploration/` | **新增**：3D 敵人實體（巡邏、發現玩家後追擊、追擊衝刺態、撤退/敗北後 `3.0s` 無敵閃爍），持有 `PersistentId` 與 `BattleEncounterProfile`，實作 `IFreezable` | Phase 2 |
| `ScriptedEncounter` | `Exploration/` | **新增**：掛於劇情 NPC，訂閱 `IDialogueService` 結束結果，符合條件時組裝強制戰 `BattleContext`（例：`SC004` 組長戰） | Phase 2 |
| `FlagGatedObject` | `Exploration/` | **新增**：於 `Start()` 依 `StoryFlags` / `InventoryManager` 條件啟用或停用物件（例：`SC004` 出境門在 `RebelLeaderDefeated` 後開啟），並訂閱變化即時更新 | Phase 2 |
| `EncounterTrigger` | `Exploration/` | 偵測碰撞/背襲/投擲，判定 3 種開戰型態並組裝 `BattleContext`；僅在 `Exploration` 狀態生效 | Phase 2 |
| `EncounterCoordinator` | `Exploration/` | **新增**：訂閱 `BattleEvents`，負責 3D 敵群銷毀、勝利寫入 `WorldStateRegistry` 與 `BattleContext` 指定旗標、撤退 3 秒無敵、敗北座標還原 | Phase 2 |
| `ExplorationFreezer` | `Exploration/` | 訂閱 `BattleEvents`，停用 3D 控制、轉 `isKinematic`、隱 `Visuals`、關探索鏡頭，並凍結所有 `IFreezable` | Phase 2 |
| `BattleTransitionManager` | `Combat/` | 控管 2D 戰場載入、生成敵群、發布勝利/撤退/敗北結算事件 | Phase 2 |
| `CombatStateMachine` | `Combat/` | 2D 玩家戰鬥狀態機（零延遲輕擊轉蓄力、0.15s 全緩衝、閃避穿身） | Phase 2 |
| `Player2DMotor` | `Combat/` | **新增**：2D 玩家移動、跳躍、落地偵測與面向（由 `CombatStateMachine` 驅動） | Phase 2 |
| `Hitbox2D` / `Hurtbox2D` | `Combat/` | **新增**：攻擊判定框與受擊框；開關時機由狀態機依數值表的秒數控制（不使用 Animation Event） | Phase 2 |
| `BattleCamera2D` | `Combat/` | **新增**：2D 戰鬥相機（Renderer Index `1`、排除 3D Layer）與鏡頭震動（受設定頁「螢幕震動」開關控制） | Phase 2 / 3 |
| `CombatDamageCalculator` | `Combat/` | 傷害公式、護甲削減、破甲與繞背判定（純 C# 類別，不繼承 `MonoBehaviour`，供 EditMode 測試） | Phase 2 |
| `LootDropper` | `Combat/` | 勝利時依 `BattleEncounterProfile` 掉落表發放掉落物至 `InventoryManager` | Phase 2 |
| `EnemyTurnScheduler` | `Combat/` | 輪流發放攻擊權 Token，含 `2.5s` 死鎖強制回收機制 | Phase 3 |
| `BaseEnemyAI` / `EliteEnemyAI` | `Combat/` | Phase 2：`BaseEnemyAI` 最小版（單一近戰攻擊，供結算與組長戰驗證）；Phase 3：完整小怪與精英（舉盾格擋、轉身延遲供繞背、紅光衝刺） | Phase 2 / 3 |
| `EnemyProjectile2D` | `Combat/` | **新增**：遠程慢速投射物，可被完美格擋反彈 | Phase 3 |
| `BossController` | `Combat/` | 汽水怪 Boss 階段與紅光招式調度、不可撤退鎖定 | Phase 3 |
| `WaterValveMechanism` | `Combat/` | 工廠可擊破閥門（15s CD），潑水賦予 8s 【淋濕】Debuff | Phase 3 |
| `TelegraphController` | `Combat/` | **新增**：統一紅光預警閃爍與音效觸發器 | Phase 3 |
| `PlaceholderDialogueService` | `Dialogue/` | Phase 2 暫代文字框，實作 `IDialogueService` | Phase 2 |
| `DialogueModule` | `Dialogue/` | Phase 4 完整自製分支對話模組（實作 `IDialogueService`） | Phase 4 |
| `TitleMenuController` | `UI/` | **新增**：標題畫面（新遊戲 / 繼續 / 指定讀檔 / 設定 / 退出） | Phase 1 |
| `ExplorationHUDController` | `UI/` | **新增**：3D 探索 HUD（血量、補品、投擲數 0~3、F 提示；資料來自 Core 單例事件與 `ExplorationEvents`） | Phase 2 |
| `PauseMenuController` | `UI/` | ESC 動態暫停選單。Phase 1：繼續 / 手動存檔 / 讀取存檔 / 返回標題；Phase 2：加入戰鬥撤退（強制戰反灰）；Phase 3：設定入口與退出桌面 | Phase 1 / 2 / 3 |
| `ScreenFader` / `DefeatOverlay` / `ToastNotifier` | `UI/` | **新增**：傳送與讀檔淡入淡出、戰敗重整過場（1～1.5 秒）、「存檔成功」等提示 | Phase 1 / 2 |
| `SettingsMenuController` | `UI/` | **新增**：獨立設定面板（音效 / 畫面與畫質 / 操作與輔助三大分頁），供 `Title` 與 `Paused` 共用 | Phase 3 |
| `LoadSavePanel` / `ConfirmDialog` | `UI/` | **新增**：雙槽存檔卡片顯示與通用二次確認彈窗（Phase 1 供標題指定讀檔與開新局確認；Phase 3 加上解析度 15s 倒數） | Phase 1 / 3 |
| `BattleHUDController` | `UI/` | 2D 戰鬥 HUD（玩家與敵血條、破甲/淋濕圖示、操作提示） | Phase 3 |
| `EndingScreenController` | `UI/` | **新增**：Boss 勝利通關結算畫面與返回標題流程 | Phase 3 |

---

## 8. 設定頁面規格（`SettingsManager` & `SettingsMenuController`）

設定面板供 `Title`（標題畫面）與 `Paused`（暫停選單）共用，所有設定統一存於獨立的 `Application.persistentDataPath/settings.json`（不進 `SaveData`），並於面板底部提供「**恢復預設設定**」按鈕。

| 分頁 | 項目 | 規格與行為細節 | 階段 |
|---|---|---|---|
| **音效** | 主音量 (`Master`) | 滑桿 `0% ~ 100%`，透過 `Mathf.Log10(Mathf.Max(0.0001f, v)) * 20f` 轉對數 dB 寫入 `AudioMixer` | Phase 1 / 3 |
| **音效** | 音樂音量 (`BGM`) | 滑桿 `0% ~ 100%`，對數控制背景音樂 Mixer Group | Phase 1 / 3 |
| **音效** | 音效音量 (`SFX`) | 滑桿 `0% ~ 100%`，對數控制打擊／環境／UI 音效 Mixer Group | Phase 1 / 3 |
| **畫面與畫質** | 顯示模式 | 下拉切換：全螢幕無邊框（`FullScreenWindow`，預設）／獨佔全螢幕／視窗化 | Phase 3 |
| **畫面與畫質** | 解析度 | 讀取螢幕支援之 16:9 解析度（如 `1280×720`、`1920×1080`、`2560×1440`），套用時附 **15 秒確認倒數防黑屏自動復原** | Phase 3 |
| **畫面與畫質** | 垂直同步 (`VSync`) | 開／關（對應 `QualitySettings.vSyncCount`） | Phase 3 |
| **畫面與畫質** | 幀率上限 (`FPS Cap`) | `60` / `120` / `無上限`（於關閉 VSync 時透過 `Application.targetFrameRate` 防止顯卡空轉發燙） | Phase 3 |
| **畫面與畫質** | 畫質預設 | PC 端拆出 **`低 (Low)` / `中 (Medium)` / `高 (High)`** 三檔 URP Asset，控制陰影品質、SSAO 與抗鋸齒 | Phase 0 / 3 |
| **操作與輔助** | 按鍵一覽圖 | 雙頁展示「3D 探索操作」與「2D 戰鬥操作」完整按鍵對照圖（不依賴記憶） | Phase 3 |
| **操作與輔助** | 螢幕震動開關 | 開／關（控制戰鬥格擋、受擊與 Boss 鏡頭震動幅度，預設開啟） | Phase 3 |
| **操作與輔助** | 自訂改鍵 (`Rebinding`) | 選做加分項：使用 Input System `SaveBindingOverridesAsJson()` 寫入 `settings.json` | **Phase 4（選做）** |

---

## 9. 最終建置與匯出打包規範（Build & Release Specs）

為確保 Demo 最終可獨立匯出並於一般玩家電腦穩定執行，專案設定必須符合下列硬規格：

1. **目標平台與編譯後端**：
   - 目標平台：**Windows 64-bit (`StandaloneWindows64`)**。
   - 編譯後端：開發、日常測試與各階段發行版一律使用 **Mono**（2026-12-06 決定：建置快、與編輯器行為一致、免安裝 C++ 工具鏈；本專案效能瓶頸預期在 GPU 渲染而非 C# 腳本）。**IL2CPP 保留為專題末期 final version 的選項**：屆時須先安裝 MSVC（Build Tools for Visual Studio 2022 的「使用 C++ 的桌面開發」）與 Windows SDK，並配置 `link.xml` 或 `[Preserve]` 保護 `SaveData` / `SettingsData` 之 JSON 序列化欄位不被 `Managed Stripping` 裁切，切換後必須以 IL2CPP 執行檔重新完整通關一次。
2. **Build Settings 場景清單與冷啟動入口**：
   - **`Build Index 0` 固定為 `Bootstrap`**（冷啟動時由 `GameBootstrap` 檢查非 Editor 直啟後，自動載入 `Title` 場景）。
   - 正式打包前必須從 Build Settings 移除 `SampleScene` 與 `Battle_Test` 等測試場景。
3. **產品識別、視窗與 UI 基準**：
   - **CompanyName / ProductName**：`ProductName = EdenFall`。`CompanyName = Willowfish Studio`（2026-12-05 定案），**發出任何測試版後不得再改**（因 `Application.persistentDataPath` 路徑綁定 `CompanyName/ProductName`，一經發放測試後嚴禁更動；開發期改名只會讓本機舊存檔與 `settings.json` 讀不到）。
   - **預設視窗與基準解析度**：預設 `1920×1080`、全螢幕無邊框（`FullScreenWindow`）、允許視窗縮放（`resizableWindow = true`）；所有 UI `CanvasScaler` 統一設為 `Scale With Screen Size`（參考解析度 `1920×1080`）。
   - **版本與圖示**：定版產品版本號（如 `0.1.0-demo`）與應用程式圖示（Icon）。
4. **安全與除錯剝離**：
   - 所有 Debug 作弊面板與快捷鍵（跳關、無敵、顯示 Token 等）必須包裹於 `#if UNITY_EDITOR || DEBUG` 條件編譯內（Unity 6.6 起 `DEVELOPMENT_BUILD` 前置符號已棄用；`DEBUG` 只在 Editor 與勾選 `Development Build` 的建置中定義，效果相同）；最終發行版嚴禁勾選 `Development Build`。
   - 遊戲執行期間之存檔、設定與 Log 只可寫入 `Application.persistentDataPath`，嚴禁寫入遊戲安裝目錄（避免安裝於 `Program Files` 時無寫入權限）。
