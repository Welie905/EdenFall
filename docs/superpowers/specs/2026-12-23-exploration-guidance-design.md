# 探索引導設計（調查光點、老鼠戰鬥、任務清單、小地圖）

- 日期：2026-12-23
- 分支：`feature/p4-exploration-guidance`
- 負責人已同意做法（2026-12-23）。所有台詞與任務文字都是標示「【測試】」或待編劇替換的暫代稿。

## 目的
企劃書「進度夠可以做」的探索調查、垃圾堆老鼠戰與小地圖，加上遊玩示意圖的任務清單。美術資產進場前先以佔位圖做好邏輯，之後只換圖與文字。

## 非目標
- 主角家森林場景（建模組製作中）、戰鬥特效（特效組）、BGM。
- 即時俯視攝影機小地圖：直立紙片從正上方看只剩一條線，也多一次整張場景的算圖。
- 小地圖顯示敵人；任務支線、任務完成演出。

## 設計
### 調查光點
- Prefab `InvestigatePoint`：沿用 `DialogueInteractable`（F 觸發對話）＋`FlagGatedObject`（未看過亮、看過後暗），亮暗各一組粒子，不寫新程式。
- 「看過」由對話結束指令 `SetStoryFlag` 寫入；看過後仍可再讀。

### 老鼠戰鬥
- SC002 廢品堆旁的調查點：對話選「翻找」以結果代碼 `StartRatBattle` 結束 → `ScriptedEncounter`（非強制、可撤退）→ `Battle_Edge`。
- `Enemy_Rat`：HP 25／Atk 8／Def 0，普通階級，沿用近戰小怪 AI；2 隻；掉 1 補品。初始玩家每刀 15（2 刀），老鼠每下 5。
- 勝利寫入 `JunkRatsDefeated`，之後對話改為「只剩破爛」、光點變暗。戰敗依既有規則還原到戰前位置。

### 任務清單
- `ObjectiveData`（Core SO）：依序的步驟，每步有文字、完成條件（沿用 `StateCondition`）與「到達哪些場景算完成」。
- 目前目標＝由上而下第一個未完成的步驟，**每次由道具／旗標／場景即時推導，不另存進度**，因此不改存檔格式，讀舊檔也正確。
- `ObjectiveTracker`（Core，Bootstrap 常駐）推導並通知；`ObjectiveHUDController`（UI）只顯示。

### 小地圖
- `MinimapData`（Core SO）：每張地圖一張底圖、中心、邊長與圖示清單（傳送門、調查點、只在成為目標時出現的地點）。圖示資料集中在此資產，**不必在各探索場景加元件**，避免與場景製作者衝突。
- `MinimapController`（UI）：圓形遮罩，主角固定在中心，北方朝上（探索鏡頭不旋轉）；目前任務目標超出範圍時貼在圓邊指方向。
- 主角位置讀 `IPlayerAvatar`（Core），UI 不引用 Exploration。
- 選單「EdenFall/擷取目前場景的小地圖」：俯拍目前場景存成底圖，並同步同名圖示的座標。直立紙片場景俯拍效果差，正式版請美術另畫底圖直接替換 PNG。

## 會改動的既有資產
- `Bootstrap.unity`：`[GameSystems]` 加 `ObjectiveTracker`；`ExplorationHUD` 下加 `Minimap`、`Objective`。
- `SC002_AntiqueYard.unity`：加兩個調查點。
- 主字型：新字需重新烘焙（既有選單）。

## 驗證
- EditMode：目標推導、座標換算、資料完整性（每一步在每張必經地圖都有指引、對話與編隊接線正確）。
- 實機：光點亮暗、翻找→戰鬥→勝利／撤退、目標推進、換場景後小地圖正確、戰鬥中隱藏。
