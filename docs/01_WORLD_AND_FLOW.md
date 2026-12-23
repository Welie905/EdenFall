# 01. 遊戲主迴圈、關卡拓撲與 3D 探索／遇敵規格

> [!IMPORTANT]
> 本文件定義玩家從「開機到通關」的完整外層流程、關卡場景拓撲、3D 探索操作、遇敵轉換與戰後結算。系統架構與跨模組規範見 [00_ARCHITECTURE.md](./00_ARCHITECTURE.md)。

---

## 1. 遊戲完整主迴圈（Game Loop）

```mermaid
flowchart TD
    Boot["遊戲啟動 / Title 標題畫面"] -->|開始新遊戲| Reset["Session 重置 (清空WorldState與旗標)"]
    Boot -->|繼續遊戲| LoadLatest["讀取 saveRevision 較高者"]
    Boot -->|指定讀取| LoadSlot["讀取手動或自動存檔"]
    Reset --> Explore["3D 探索 (Exploration)"]
    LoadLatest --> Explore
    LoadSlot --> Explore

    Explore -->|按 F 互動 NPC| Dlg["對話中 (Dialogue / 鎖探索與ESC)"]
    Dlg -->|對話結束| Explore
    Dlg -->|DialogueResult 由 ScriptedEncounter 判定強制戰| PreSnap["建立 PreBattleSnapshot 與 BattleContext"]

    Explore -->|踩 Portal 傳送| PortalFlow["7 步傳送時序 (Portal_D/E/F 正向自動存檔)"]
    PortalFlow --> Explore

    Explore -->|ESC 暫停| PauseExp["探索暫停選單 (存檔/讀檔/設定/回標題/退出)"]
    PauseExp -->|繼續| Explore
    PauseExp -->|回標題| Boot
    PauseExp -->|讀檔| LoadSlot

    Explore -->|投擲命中 / 正面接觸 / 背襲撞擊| PreSnap
    PreSnap --> Freeze["ExplorationFreezer 凍結 3D + 切 Combat"]
    Freeze --> Combat["2D 橫向戰鬥 (Combat)"]

    Combat -->|ESC 暫停| PauseCbt["戰鬥暫停 (撤退[強制戰反灰]/讀檔/設定/回標題/退出)"]
    PauseCbt -->|繼續| Combat
    PauseCbt -->|回標題 (先強制中止並卸載戰場)| Boot
    PauseCbt -->|讀檔 (先強制中止並卸載戰場)| LoadSlot
    PauseCbt -->|選擇撤退| Retreat["撤退結算: 保留損耗HP與補品, 3D組復活+3秒無敵"]
    Retreat --> Explore

    Combat -->|全滅敵群| Win["勝利結算: 寫入 WorldState 已擊敗 + 發掉落物 (不自動回血)"]
    Win -->|一般/組長戰| Explore
    Win -->|Boss 戰勝| BossSave["切至 Ending 顯示結算 UI (不寫存檔)"]
    BossSave -->|返回標題| Boot

    Combat -->|玩家 HP 歸零| Lose["敗北過場提示: 依 PreBattleSnapshot 還原戰前狀態 + 雙方3秒無敵"]
    Lose --> Explore
```

### 1.1 全 UI 介面與玩家點擊路徑圖（UI Navigation Flow）

為確保每個畫面按鈕、子面板與防呆確認框皆無遺漏，從啟動到退出的完整操作路徑規範如下：

```mermaid
flowchart TD
    Launch["開機冷啟動 (Bootstrap -> Title)"] --> Title["Title 主畫面"]

    subgraph TitleMenu["標題畫面按鈕與防呆"]
        Title -->|1. 開始新遊戲| HasSave{"已有舊存檔?"}
        HasSave -->|否| NewGame["Session 重置進 SC001_Home"]
        HasSave -->|是| ConfirmNew["彈窗: 開新局將重置進度 (保留舊手動檔直至新存檔)?"]
        ConfirmNew -->|確定| NewGame
        ConfirmNew -->|取消| Title

        Title -->|2. 繼續遊戲 [無檔反灰]| LoadRev["自動讀 saveRevision 較高者"]
        LoadRev -->|成功| EnterWorld["載入場景進 Exploration"]
        LoadRev -->|JSON損毀| CorruptMsg["彈窗: 存檔損毀無法讀取 -> 退回 Title"]

        Title -->|3. 讀取存檔 [無檔反灰]| LoadPanelT["存檔選擇面板 (自動槽 / 手動槽卡片)"]
        LoadPanelT -->|選取有效槽位| EnterWorld
        LoadPanelT -->|返回| Title

        Title -->|4. 系統設定| SetPanelT["共用設定面板 (音效/畫面畫質/操作輔助)"]
        SetPanelT -->|改解析度套用| ResTimer["15 秒確認倒數防黑屏自動復原"]
        ResTimer --> SetPanelT
        SetPanelT -->|返回 (未存變更彈確認)| Title

        Title -->|5. 退出遊戲| QuitApp["關閉程式 (Application.Quit)"]
    end

    subgraph InGamePause["遊戲中 ESC 暫停選單 (對話/過場/結算禁用ESC)"]
        ExpPause["探索暫停 (Paused)"] -->|繼續遊戲 / ESC| BackExp["回到探索"]
        ExpPause -->|手動存檔| SaveManual["寫入 save_manual + 提示存檔成功 (留在本頁)"]
        ExpPause -->|讀取存檔| LoadPanelP["存檔選擇面板"]
        LoadPanelP -->|選取槽位| ConfirmLoad["彈窗: 未存進度將遺失, 確定讀檔?"]
        ConfirmLoad -->|確定| EnterWorld
        ExpPause -->|系統設定| SetPanelP["共用設定面板"]
        ExpPause -->|返回標題| ConfirmTitle["彈窗: 未存進度將遺失, 確定回標題?"]
        ConfirmTitle -->|確定| Title
        ExpPause -->|退出至桌面| ConfirmQuit["彈窗: 未存進度將遺失, 確定退出?"]
        ConfirmQuit -->|確定| QuitApp

        CbtPause["戰鬥暫停 (Paused)"] -->|繼續戰鬥 / ESC| BackCbt["回到戰鬥"]
        CbtPause -->|戰鬥撤退 [強制戰反灰+提示]| ConfirmRetreat["彈窗: 撤退保留損耗且敵滿編復活, 確定?"]
        ConfirmRetreat -->|確定| DoRetreat["發布撤退請求 -> 3D 探索"]
        CbtPause -->|讀取存檔| LoadPanelP
        CbtPause -->|系統設定| SetPanelP
        CbtPause -->|返回標題| ConfirmTitle
        CbtPause -->|退出至桌面| ConfirmQuit
    end

    subgraph EndScreen["通關結算 (Ending)"]
        EndUI["顯示通關祝賀與摘要"] -->|返回標題畫面| Title
        EndUI -->|退出至桌面| QuitApp
    end
```

#### UI 操作與防呆細項規範（防漏檢核）
1. **按鈕可用性動態狀態**：
   - 當系統完全無有效存檔時，標題畫面的「**繼續遊戲**」與「**讀取存檔**」按鈕必須明確**反灰禁用**；強制戰中的「**戰鬥撤退**」反灰並附帶小字說明`（此戰鬥無法撤退）`。
2. **存檔選擇面板（`LoadSavePanel`）卡片資訊**：
   - 固定顯示兩張槽位卡片（**自動存檔槽**／**手動存檔槽**），每張卡片須顯示：`區域名稱`、`人類可讀存檔時間（displayTimestamp）`、`玩家當前 HP`（空槽顯示「尚無紀錄」並禁用點擊）。
3. **共通二次確認彈窗（`ConfirmDialog`）觸發清單**：
   - 已有存檔時按「開始新遊戲」（僅清除記憶體並標記新局，直到玩家觸發自動/手動存檔才覆蓋對應檔案）。
   - 探索或戰鬥中點擊「讀取存檔」、「返回標題畫面」、「退出至桌面」。
   - 一般戰鬥點擊「戰鬥撤退」。
   - 設定面板修改「解析度 / 顯示模式」後觸發 **15 秒確認倒數彈窗**；未儲存變更按返回時提示是否儲存。
4. **過場與狀態回饋**：
   - 手動存檔完成後不強制關閉暫停選單，改以明顯 Toast/文字提示「存檔成功」並即時刷新手動槽卡片資訊。
   - 讀檔遭遇 JSON 損壞時不可卡死黑屏，須彈出「存檔損毀或版本不相容」提示並安全退回 `Title`。
   - 對話中（`Dialogue`）畫面角落須明確提示「`Space / Enter / 左鍵` 繼續」；戰鬥敗北（`Defeat`）須顯示 1～1.5 秒「戰敗重整中，正在還原至戰前狀態」過場提示後再切回 3D。

---

## 2. 第一區域關卡拓撲與場景標準命名

全區共 7 個核心探索場景（含起點、雙向樞紐與最終 Boss 房）與 4 個 2D 戰鬥場景（`Battle_Edge`、`Battle_Wild`、`Battle_Factory`、`Battle_Boss`），所有過關節點採 **雙向門（`Portal` ↔ `SpawnPoint ID`）** 設計（無單向門）。

| 順序 | 場景正式名稱 | 區域定位與關鍵內容 | 連接傳送門 | 對應戰鬥場景 |
|---|---|---|---|---|
| 0 | `Title` | 標題畫面（開始新遊戲 / 繼續遊戲 / 指定讀檔 / 系統設定 / 退出） | — | — |
| 1 | `SC001_Home` | 主角家（起點；開局背包預設持有【簽證申請表】，投擲物 `0`） | ↕ `Portal_A` | — |
| 2 | `SC002_AntiqueYard` | 古董店廢品區（中心樞紐；可重複使用的投擲物廢品堆兼拾取教學，持有上限 3；規則見 §4.1） | ↕ `Portal_A` / `Portal_B` / `Portal_C` | — |
| 3 | `SC003_Guild` | 公會（與葵妮對話繳交【簽證申請表】，領取【出境簽證】後折返） | ↕ `Portal_B` | — |
| 4 | `SC004_Checkpoint` | 安檢／反叛幫出境口（**門前設免費補給點**；交出【出境簽證】觸發對話後被反叛幫組長攔下強制單挑，不可撤退；戰勝後寫入 `RebelLeaderDefeated`，簽證生效開門放行，回頭不再觸發） | ↕ `Portal_C` / `Portal_D`（正向抵達自動存檔） | `Battle_Edge` |
| 5 | `SC005_Wasteland` | 外界荒野／廢墟區（3D 跳躍地形＋隱藏房兩件裝備：攻擊 `+3`、護甲 `+3`；小怪巡邏編隊） | ↕ `Portal_D` / `Portal_E`（正向抵達自動存檔） | `Battle_Wild` |
| 6 | `SC006_SodaFactory` | 汽水工廠內部（汽水系敵群＋精英；解鎖環境水閥門機制；末尾含 Boss 門前免費補給點） | ↕ `Portal_E` / `Portal_F`（正向抵達自動存檔） | `Battle_Factory` |
| 7 | `SC007_BossChamber` | 工廠深處（Demo 最終戰：汽水怪 Boss，不可撤退；戰勝後寫入 `SodaBossDefeated`（僅記憶體）並進入通關結算 UI，不寫存檔） | ↕ `Portal_F` | `Battle_Boss`（Boss 專用戰場，含水閥門） |

> **通關後讀檔**：擊敗 Boss 不寫存檔。通關返回標題後「繼續遊戲」或讀檔，會回到觸發 Boss 戰之前的最近存檔（通常是正向抵達 `Portal_F` 的自動存檔），Boss 尚未擊敗，可再挑戰。

### 2.1 劇情觸發與資料責任對照

| 劇情節點 | 觸發方式 | 資料變化（唯一歸屬） | 負責腳本 |
|---|---|---|---|
| `SC003` 繳交申請表 | 與葵妮對話 | `InventoryManager`：移除【簽證申請表】、加入【出境簽證】 | 對話實作依 `DialogueData` 指令執行 |
| `SC002` 調查點 | 按 `F` 調查 | `StoryFlags`：看過的調查點（例：`Investigated_SC002_OldCrate`） | 對話指令寫入；`FlagGatedObject` 切換光點亮暗 |
| `SC002` 廢品堆老鼠（選擇性） | 調查後選「翻找」 | `StoryFlags`：`JunkRatsDefeated` | `ScriptedEncounter`（`IsForced = false`，可撤退） |
| `SC004` 交出出境簽證 | 與守衛對話 | `InventoryManager`：移除【出境簽證】；對話結果代碼觸發組長戰 | `ScriptedEncounter`（`IsForced = true`） |
| `SC004` 組長戰勝利 | 戰鬥勝利 | `StoryFlags`：`RebelLeaderDefeated` | `EncounterCoordinator` 依 `BattleContext` 指定旗標寫入 |
| `SC004` 出境門開啟 | 旗標成立 | — | `FlagGatedObject` |
| `SC005` 隱藏房裝備 | 拾取 | `WorldStateRegistry`：兩件裝備的 `PersistentId` | `PickupItem` |
| `SC007` Boss 勝利 | 戰鬥勝利 | `StoryFlags`：`SodaBossDefeated`（僅記憶體，因通關不寫存檔） | `EncounterCoordinator`；之後由 `SceneFlowController` 執行結算流程 |

> 組長戰戰敗或中途關閉遊戲時，【出境簽證】已交出但旗標未成立：守衛對話需能在「已交證、未戰勝」狀態直接重新觸發組長戰（`ScriptedEncounter` 以 `InventoryManager` 不含【出境簽證】且 `RebelLeaderDefeated = false` 為條件）。

> [!TIP]
> **防死循環強制設計**：凡屬「不可撤退」之強制戰鬥（`SC004_Checkpoint` 組長戰、`SC007_BossChamber` Boss 戰），入口安全區前一律配置免費**自動回復滿血／補給點**，確保玩家不會因殘血、零補品進入強制戰而陷入「戰敗還原→再打→再敗」的軟鎖死局。

---

## 3. Portal 傳送 7 步時序與防誤觸規範

### 3.1 Portal 傳送嚴格時序
1. **鎖定輸入**：將 `GameStateManager` 切至 `Transitioning`（`InputReader` 切換至 `Disabled`）。
2. **場景置換**：非同步卸載舊探索場景、載入目標探索場景；新場景內 `PersistentId` 於 `Start()` 階段比對 `WorldStateRegistry` 決定是否自我銷毀。
3. **設為啟用場景**：呼叫 `SceneManager.SetActiveScene` 指向新探索場景。
4. **物理對齊**：暫停 3D 玩家剛體速度並對齊目標 `SpawnPoint` 的位置與朝向。
5. **鏡頭瞬移與邊界綁定**：呼叫 Cinemachine 3 `OnTargetObjectWarped` 瞬移防阻尼飛行，並由 `ExplorationCameraRig` 綁定新場景的 `CameraBounds`（若有）。
6. **條件自動存檔**：若本次為**正向抵達** `Portal_D`、`Portal_E` 或 `Portal_F`，立即透過 `SaveSystem` 寫入自動存檔（記錄新場景名與目標 `SpawnPoint ID`）。「正向」由出發端 `Portal` 的 `[SerializeField] AutosaveOnArrival` 勾選決定（只勾在往前推進方向的那一側），不在程式中寫死門名。
7. **恢復控制**：`GameStateManager` 切換回 `Exploration`（解除輸入鎖定）。

### 3.2 `SpawnPoint` 防重複傳送與防讀檔吸回規範
- **實體錯開原則**：所有 `SpawnPoint` 的座標**必須置於回程 `Portal` Trigger 碰撞框範圍之外**（並讓玩家預設面向離開門的方向），嚴禁僅依賴記憶體冷卻計時器防呆——否則自動存檔後重開讀檔時冷卻歸零，玩家將在落點瞬間被吸回上一張地圖。

---

## 4. 3D 探索操作與 HUD 規格

- **Exploration Action Map**：
  - `WASD`：8 向 3D 移動
  - `Space`：3D 跳躍
  - `F`：互動（NPC 對話、開啟門/機關、補給點回復）與拾取道具/裝備
  - `LMB`：**按住進入投擲瞄準、放開擲出**（背包上限 `3`，**投出瞬間即扣除數量**；持有 `0` 時不進入瞄準）
  - `RMB`：瞄準中按下即**取消投擲**（不扣數量）；按 `ESC` 開暫停、進入對話或傳送時也會自動取消瞄準
  - `Point`（滑鼠位置）：投擲瞄準落點
  - `Q`：飲用補品（探索中**立即**回復 `40 HP`、扣 1 個；HP 已滿或補品為 `0` 時不可使用，給予提示）
  - `ESC`：開啟探索暫停選單
- **UI Action Map**：`Navigate`、`Submit`（`Enter` / `Space`）、`Click`（`LMB`）、`Point`、`Cancel`（`ESC`：關閉子面板／從 `Paused` 恢復）、`DialogueAdvance`（`Space` / `Enter` / `LMB`）。

### 4.1 探索資源規則（已定案）
- **投擲物補充**：
  - `SC002` 設置**可重複使用的廢品堆**（`Interactable`，不掛 `PersistentId`）：按 `F` 將投擲物補滿至 `3`，兼作拾取教學。
  - `SC005`、`SC006` 各設一處同類廢品堆，避免玩家遠離 `SC002` 後投擲物用盡無法補充。
  - 所有補給點（見下）也會補滿投擲物。
- **探索中可飲用補品**：可以，使用 `Q`（規則見 §4 Exploration Action Map）；探索中為立即回復，無飲用動作。戰鬥中的飲用規則以 [02](./02_COMBAT_AND_BALANCE.md) §1 為準。
- **補給點效果**：`SC004`、`SC006` 門前補給點按 `F` 後**同時補滿 HP、補品（至上限）與投擲物（至 `3`）**，可重複使用。
- 以上所有補充點的數值（補滿上限）讀自 `PlayerStats` / `InventoryManager` 的上限設定，不在補充點上寫死。
- **ExplorationHUDController 必備元素**（探索與對話中都顯示；對話中只收起 `F` 鍵提示，戰鬥中改用戰鬥介面）：
  - 玩家當前 HP 條與剩餘補品數量（含 `Q` 鍵提示）
  - 投擲物即時數量顯示（`0 / 3`）
  - 靠近可互動物件時顯示 `F` 鍵提示標籤
  - `LMB` 按住／瞄準時顯示投擲拋物線與落點指示
  - 圓形小地圖（`MinimapController`，資料 `Minimap_Main`）：主角方向、傳送門、未看過的調查點、目前目標；不顯示敵人。地形改動後執行選單「EdenFall/擷取目前場景的小地圖」
  - 任務清單（`ObjectiveHUDController`，資料 `Objectives_Main`）：只顯示目前目標，由道具、旗標與所在場景即時推導，不寫入存檔

---

## 5. 遇敵傳遞 (`BattleContext`) 與戰後結算規格

### 5.1 3D↔2D 編隊映射與開戰型態
- **編隊映射**：**1 個 3D 敵人實體（`ExplorationEnemy`）代表 1 組編隊**；進入 2D 戰場後，依該敵人配置的 `BattleEncounterProfile`（Core `ScriptableObject`）展開 `1～3` 隻敵人（載入 `BattleContext` 陣列）。
- **3D 敵人外觀形式**（3D Model 或 2D Billboard 立繪）**待負責人與美術確定**；程式端兩者皆走 Root–Visuals 分離，不影響邏輯。
- **3D 敵人行為**：巡邏 → 發現玩家（距離 `EnemyDetectRange`、衝刺距離 `DashTriggerRange`，見 [02](./02_COMBAT_AND_BALANCE.md) §6.1）→ 追擊 → 距離足夠近時進入追擊衝刺態；只在 `Exploration` 狀態運作，戰鬥中由 `ExplorationFreezer` 凍結。
- **三種開戰型態（可程式化判定條件）**：
  1. **投擲命中開戰**：`ThrowableProjectile` 命中 3D 敵人實體 → 開戰後該組編隊 **第 1 隻敵人** 附帶【先制暈眩 `3.0s`】。
  2. **正面接觸開戰**：玩家正面朝向 3D 敵人碰撞且敵人未處於衝刺突襲狀態 → 正常開戰（雙方無減益）。
  3. **敵人先碰到玩家**：碰撞瞬間符合以下任一條件——(a) **玩家背對敵人**（`Vector3.Dot(playerForward, toPlayerFromEnemy) > 0`，即敵人從玩家後方 > 90° 偷襲）；或 (b) **敵人處於追擊衝刺攻擊態**主動撞到玩家 → 開戰後玩家附帶【開場硬直】。

### 5.2 資料載體與戰前快照 (`PreBattleSnapshot`)
- **建立時機**：開戰觸發瞬間（若為投擲開戰，該顆投擲物已消耗不納入返還）。
- **內容（純記憶體，不落盤）**：
  - 3D 玩家當下位置、朝向、戰前 HP、戰前補品數量、戰前投擲物數量。
  - 觸發戰鬥之 3D 敵人 `PersistentId` 與戰前位置。
- **`BattleContext`**：開戰型態、是否不可撤退（`IsForced`，強制戰為 `true`）、是否最終戰（`IsFinalBattle`）、勝利後寫入的 `StoryFlags` 鍵（可空）、敵群 `EnemyData[]`（上限 3）、關聯 3D `PersistentId`（劇情戰可空）、目標 2D 戰鬥場景名、敗北還原安全點（強制戰必填，指向 Trigger 外的 `SpawnPoint`）。
- **持有者**：`BattleContext` 與 `PreBattleSnapshot` 在戰鬥期間由 Core 的 `BattleSession` 持有，戰鬥結算完成後清空。
- **中途強退處理**：戰鬥期間禁止存檔；若中途關閉遊戲，重啟讀取最近一次有效存檔（手動或自動較新者）。

### 5.3 戰後三種結算邏輯（透過 `BattleEvents` 驅動 `EncounterCoordinator`）

| 結算型態 | 2D 場景與玩家資源 | 3D 世界與敵群狀態 |
|---|---|---|
| **勝利** | 卸載 2D 戰鬥場景；保留戰後剩餘 HP 與補品（不自動回血）；`LootDropper` 發放掉落物 | 該組 3D `PersistentId` 寫入 `WorldStateRegistry`（永久擊敗），銷毀該 3D 敵人實體 |
| **撤退** | 卸載 2D 戰鬥場景；**保留玩家戰中損耗的 HP 與已喝掉的補品**；不發放任何掉落物（防殺半組撤退刷寶） | 原 3D 敵人實體**維持滿編復活**，並獲得 **`3.0s` 短暫無敵閃爍**，防止立刻重複碰撞開戰 |
| **敗北** | 顯示簡短「戰敗重整」過場後卸載 2D 戰鬥場景；**依 `PreBattleSnapshot` 還原玩家 HP 與補品數量**（不讀存檔） | 依 `PreBattleSnapshot` 還原玩家與該組 3D 敵人至戰前座標（強制戰需退回 Trigger 外安全點）；**雙方獲得 `3.0s` 短暫無敵** |

---

## 6. 對話系統、`StoryFlags` 與 2.5D NPC 規格

- **探索鏡頭與 2.5D NPC 表現**：
  - 探索狀態為 **固定俯視斜約 45 度角** 之 3D 跟隨攝影機（空間維度為 3D，主角為 8 方向 2D 逐幀動畫，場景採多個 2D 圖層堆疊形成 2.5D 景深）。
  - 地圖內可互動 NPC 為 **固定位置不移動的 2D 立繪圖片**（各場景數量依關卡配置彈性增減，不寫死上限），透過 `BillboardToCamera` 讓立繪永遠完全面向 45° 攝影機平面，不產生紙片斜切穿幫。
- **無美術資源前之實機測試支援**：
  - 地圖 NPC 在正式立繪匯入前，以掛載 `BillboardToCamera` 之佔位 `Plane / Quad`（或測試 Sprite）實機測試視角跟隨與 `F` 鍵互動。
  - `IDialogueService` 與 `PlaceholderDialogueService` 內建 `SpeakerData`（含 `Sprite portrait` 欄位與內建佔位底圖 fallback），確保正式美術進場前即可於實機驗證對話立繪的顯示、隱藏與切換。
- **分期實作**：
  - **Phase 1**：建立 `StoryFlags`（僅劇情事實：`RebelLeaderDefeated`、`SodaBossDefeated`），納入 `SaveData`。關鍵道具【簽證申請表】【出境簽證】由 `InventoryManager` 管理；隱藏房裝備拾取由 `WorldStateRegistry` 管理（歸屬規則見 [00](./00_ARCHITECTURE.md) §6.2）。
  - **Phase 2**：於 `Core/` 建立 `IDialogueService`（`StartDialogue(DialogueData)`、`IsRunning`、`OnDialogueStarted`、`OnDialogueEnded(DialogueResult)`）與 `DialogueData` / `DialogueResult` 資料格式；於 `Dialogue/` 建立 `PlaceholderDialogueService`（簡易對話框＋佔位立繪槽，滿足 `SC003_Guild` 繳表取證與 `SC004_Checkpoint` 交證觸發單挑）。
  - **Phase 4**：替換為完整自製分支對話模組 `DialogueModule`（實作 `IDialogueService`）。
- **運行規範**：外部系統僅依賴 `IDialogueService`；對話啟動時 `GameStateManager` 切至 `Dialogue`（Action Map 切 `UI`，鎖定探索移動與 ESC 暫停），結束時切回 `Exploration` 並發布 `OnDialogueEnded(DialogueResult)`；是否觸發強制戰由訂閱端 `ScriptedEncounter` 決定，對話模組本身不發起戰鬥。
- **對話內容資料**：台詞與資料指令寫在 `DialogueData`（`ScriptableObject`，存放於 `Assets/Data/Dialogue/`）；Phase 4 的分支結構以擴充欄位加入，不改既有欄位意義，確保 Phase 2 寫好的內容資料可沿用。

### 6.1 分支對話格式與播放規則（Phase 4，`DialogueModule`）
- **台詞（`DialogueLine`）擴充欄位**：`id`（跳轉標籤，同一份內不重複）、`conditions`（`StateCondition`，不成立則跳過此句）、`commands`（播到此句時排入）、`choices`（此句播完後讓玩家選擇）、`next`（無選項時播完跳去哪；未設定＝下一句）。
- **選項（`DialogueChoice`）**：`text`、`conditions`（不成立時依 `whenUnavailable` 隱藏或反灰）、`commands`（選後排入）、`resultCode`（選後覆寫結果代碼）、`next`（未設定＝接此句的下一句）。
- **跳轉（`DialogueJump`）**：`targetDialogue`（可跨到另一份 `DialogueData`，分支多時拆檔用）＋`targetLabel`（空＝目標第一句；`END`＝結束對話）。找不到標籤時記警告並結束對話。
- **指令執行時機**：途經的句子與選到的選項，其指令依發生順序排入；對話**正常結束**時才執行，接著執行途經每份 `DialogueData` 的 `commandsOnComplete`（依途經順序，每份一次）。被讀檔／回標題中止時一律不執行。
- **結果代碼**：最後一個有填 `resultCode` 的選項優先，否則取結束時所在那份對話資料的 `resultCode`。`DialogueResult.Source` 固定為起始那份資料，供訂閱端比對。
- **防軟鎖**：某句的選項全部不可選時，視為沒有選項直接往下播並記警告。
- **操作**：逐字顯示中按推進鍵（`Space`／`Enter`／`LMB`）先顯示整句；選項以滑鼠點擊，或方向鍵上下＋`Enter` 確認。
- **擴充方式**：新指令類型只能加在 `DialogueCommandType` 列舉尾端，並在 `DialogueModule.RegisterCommandHandler`（或 `DialogueCommandExecutor.CreateDefault`）註冊處理函式；更換對話框外觀時繼承 `DialogueViewBase`；對話專用條件換 `IDialogueConditionEvaluator` 實作。播放規則由 EditMode 測試 `DialogueModuleTests` 覆蓋。
