# 02. 2D 戰鬥機制、狀態機與數值平衡聖經

> [!IMPORTANT]
> 本文件為《Eden Fall》戰鬥系統與所有數值之**唯一權威來源**。所有時間計時皆須使用受 `Time.timeScale` 影響的 `Time.deltaTime`（禁 `unscaledDeltaTime` 及以 Animation Event 驅動遊戲邏輯）。

---

## 1. 戰鬥輸入映射與按鍵手感規範

**Combat Action Map（無耐力條設計、無下砍動作）**：
- `A / D`：水平移動（**格擋中鎖定水平移動**；空中保留微調位移）。
- `Space`：跳躍（無二段跳；**可中斷格擋**）。
- `Shift`：閃避（最高取消優先權；無敵 `0.30s`、冷卻 `1.0s`）。
- `Q`：飲用補品（回復 `40 HP`，飲用時間 `1.0s`；**飲用完畢才扣除道具數量**，被 `Shift` 取消或受擊中斷時不扣道具；HP 已滿或補品為 `0` 時不可使用）。
- `LMB`（**零延遲輕擊轉蓄力機制**）：
  - **地面**：按下 `LMB` **立即（0 延遲）進入第一段普攻前搖**；若玩家持續按住 `LMB` 不放，於超過 `0.25s` 門檻時自動順暢轉入【蓄力姿勢】；放開時若已蓄滿則釋放【蓄力重擊】。
  - **空中**：按下 `LMB` 執行【空中普攻】；**禁止空中蓄力重擊**，大幅穩定空中手感與狀態機。
- `RMB`：格擋
  - 按下瞬間起算 `0.20s` 為【完美格擋窗口】；超過 `0.20s` 仍按住則轉為【普通格擋】（減傷預設 `50%`）。
- `ESC`：開啟戰鬥暫停選單。

---

## 2. 戰鬥狀態機、優先權與輸入緩衝規則

### 2.1 取消優先權與緩衝統一規則
- **動作取消優先權**：`Shift` 閃避 > `Space` 跳躍 > `RMB` 格擋 > `LMB` 攻擊/蓄力 > `Q` 補品。
- **統一輸入緩衝（`0.15s`，不吃鍵）**：
  - 在任何「不可立即取消」的狀態下（包含 **攻擊前搖 / 判定中 / 後搖、閃避中、受擊硬直、開場硬直、暈眩中**），玩家按下任何合法指令均寫入 `0.15s` 輸入緩衝槽（保留最新或最高優先權指令），於恢復可控第一幀自動觸發。
  - **例外**：於 `Airborne`（空中）時，不緩衝地面專屬動作（`RMB` 格擋、`Q` 補品）。
- **空中落地規則（Landing Cancel）**：若在執行【空中普攻】期間角色觸地，立即觸發落地取消切回地面 `Idle`（並立即消耗緩衝槽內的有效指令）。

### 2.2 完整狀態轉換矩陣

| 當前狀態 | `Shift` 閃避 | `Space` 跳躍 | `RMB` 格擋 | `LMB` 攻擊 / 蓄力 | `Q` 補品 |
|---|---|---|---|---|---|
| **`Idle / Move` (待機/移動)** | 閃避 | 跳躍 | 進入格擋 (前0.20s完美) | 立即進普攻 (按住可轉蓄力) | 飲用補品 |
| **`Airborne` (空中)** | 空中閃避 | 不可 (無二段跳) | 不可 | 空中普攻 (禁空中蓄力) | 不可 |
| **`Blocking` (格擋中)** | 中斷並閃避 | 中斷並跳躍 | 放開結束格擋 | 不可 (進緩衝) | 不可 (進緩衝) |
| **`ParryCounter` (完美彈反瞬間)** | 取消並閃避 | 不可 (進緩衝) | 不可 | 立即反擊普攻 | 不可 (進緩衝) |
| **`AttackStartup / Active` (前搖/判定)** | 取消並閃避 | 不可 (進緩衝) | 不可 (進緩衝) | 按住轉蓄力 / 緩衝連段 | 不可 (進緩衝) |
| **`AttackRecovery` (攻擊後搖)** | 取消並閃避 | 進 `0.15s` 緩衝 | 進 `0.15s` 緩衝 | 緩衝連段 | 進 `0.15s` 緩衝 |
| **`Charging` (地面蓄力中)** | 中斷並閃避 | 不可 (進緩衝) | 不可 (進緩衝) | 放開釋放重擊 | 不可 (進緩衝) |
| **`Healing` (飲用補品中)** | 取消並閃避 (不耗道具) | 不可 (進緩衝) | 不可 (進緩衝) | 不可 (進緩衝) | — |
| **`Dodging / Hitstun / OpeningStagger / Stunned`** | 緩衝 | 緩衝 | 緩衝 | 緩衝 | 緩衝 |
| **`Dead` (戰敗)** | 不可 | 不可 | 不可 | 不可 | 不可 |

### 2.3 核心戰鬥狀態機圖

```mermaid
stateDiagram-v2
    [*] --> IdleMove: 正常開戰
    [*] --> OpeningStagger: 敵先碰到玩家

    IdleMove --> Airborne: Space 跳躍 / 離地
    Airborne --> IdleMove: 落地 (含空中普攻 Landing Cancel)

    IdleMove --> AttackStartup: 按下 LMB (0延遲出刀)
    AttackStartup --> Charging: 持續按住 LMB >= 0.25s (輕擊打出後轉蓄力)
    Charging --> AttackRecovery: 未蓄滿放開 (取消蓄力)
    AttackStartup --> AttackRecovery: 放開 LMB 完成輕擊判定
    Charging --> AttackRecovery: 放開 LMB 釋放蓄力重擊
    AttackRecovery --> IdleMove: 後搖結束 (或消化 0.15s 緩衝)

    IdleMove --> Blocking: 按住 RMB (前0.20s為完美格擋)
    Blocking --> ParryCounter: 0.20s 內成功格擋攻擊
    ParryCounter --> IdleMove: 短暫反擊窗口結束
    Blocking --> IdleMove: 放開 RMB / 跳躍或閃避中斷

    IdleMove --> Healing: Q 飲用補品
    Healing --> IdleMove: 回復 40HP 完成並扣道具

    IdleMove --> Dodging: Shift 閃避 (CD 1.0s)
    Airborne --> Dodging: Shift 空中閃避
    Dodging --> Airborne: 閃避結束時仍在空中
    Blocking --> Dodging: Shift 取消
    AttackStartup --> Dodging: Shift 取消
    AttackRecovery --> Dodging: Shift 取消
    Charging --> Dodging: Shift 取消
    Healing --> Dodging: Shift 取消 (不扣道具)
    Dodging --> IdleMove: 閃避結束

    IdleMove --> Hitstun: 受擊
    Charging --> Hitstun: 蓄力被打斷
    Healing --> Hitstun: 喝藥被打斷 (不扣道具)
    OpeningStagger --> IdleMove: 開場硬直結束
    Hitstun --> IdleMove: 硬直結束
    Hitstun --> Dead: HP <= 0
```

> 圖中只畫主要路徑；受擊與死亡的完整規則以 §2.4 為準（任何狀態下 HP ≤ 0 皆立即進入 `Dead`）。

### 2.4 受擊反應總則（所有狀態適用，已定案）

| 玩家當前狀態 | 被一般攻擊命中 | 被紅光攻擊命中 |
|---|---|---|
| `Dodging`（無敵幀內） | 無效（穿身） | 無效 |
| `Blocking`（完美窗口 `0.20s` 內） | 0 傷害、進 `ParryCounter` | 不可格擋，照常受擊 → `Hitstun` |
| `Blocking`（普通格擋） | 承受減傷後傷害，維持 `Blocking`，期間有 `BlockStunDuration` 的格擋硬直（不可移動，可被 `Shift` / `Space` 中斷） | 不可格擋，照常受擊 → `Hitstun` |
| `Airborne` / 空中普攻 | 受擊 → `Hitstun`（擊落後落地） | 同左 |
| 其他所有狀態（含攻擊前搖／判定／後搖、`Charging`、`Healing`） | 受擊 → `Hitstun`；`Healing` 被打斷不扣道具 | 同左 |
| 任何狀態 | HP ≤ 0 → `Dead` | HP ≤ 0 → `Dead` |

- 玩家目前沒有任何會進入 `Stunned` 的來源；`Stunned` 保留給日後擴充，矩陣中不可移除。

---

## 3. 格擋、完美彈反、紅光預警與閃避穿身規則

1. **完美格擋（`0.20s` 窗口）**：
   - **近戰命中**：玩家 **0 傷害**，立即**震退攻擊方敵人並使其進入短硬直**（`ParryCounter` 期間玩家可即時接 `LMB` 反擊）。
   - **遠程慢速投射物命中**：玩家 **0 傷害**，將該投射物**反彈回敵方方向**，命中敵人時造成該投射物原攻擊傷害並附帶短硬直。
2. **普通格擋**：按住 `RMB` 超過 `0.20s` 後進入普通格擋，玩家承受減傷後傷害（預設減傷率 `50%`，可調）。
3. **紅光攻擊（Red Telegraph）**：
   - 由 `TelegraphController` 統一驅動敵人紅光閃爍與預警音效。
   - **不可使用 `RMB`（含完美格擋）格擋**；玩家必須以 **`Shift` 閃避無敵幀** 或 **`Space` 跳躍** 閃過攻擊判定。
4. **閃避穿身與防重疊卡死**：
   - 閃避無敵幀（`0.30s`）期間透過 `Collider2D.excludeLayers` 允許穿過**一般敵人與 Boss**。
   - 無敵結束瞬間若玩家與敵人碰撞箱仍重疊，延後恢復碰撞（上限 `0.30s`）；若超時仍重疊，施加輕微水平分離速度推開，確保不卡進敵人體內。

---

## 4. 傷害公式、破甲、繞背與敵人數值總表

### 4.1 統一計算公式
- **一般普攻傷害**：`Damage = Max(1, Atk - EffectiveDef)`
- **蓄力重擊傷害**：`HeavyDamage = Max(1, Atk - EffectiveDef) × 2.0`（先扣除有效護甲，再乘 `2.0` 倍率）
- **敵人攻擊玩家**：使用同一條公式，`Damage = Max(1, 敵Atk - 玩家Def)`；玩家 `Def` 含裝備加成。
  - 普通格擋：`Max(1, 敵Atk - 玩家Def) × NormalBlockDamageMultiplier`，結果**四捨五入取整且至少 `1`**（先扣護甲，再乘格擋倍率）。
  - 完美格擋：`0`。
  - 檢算：普通小怪打初始玩家 `9`、滿裝 `6`；精英 `15` / `12`；Boss `19` / `16`。
- **所有傷害結果一律取整數**；公式實作在純 C# 的 `CombatDamageCalculator`，由 EditMode 測試覆蓋上述所有檢算值。

### 4.2 破甲與繞背定位（修正機制重疊）
各階級敵人有不同的破甲與暈眩對應規則，確保「繞背」具備不可替代性：

| 敵人階級 | 正面蓄力重擊效果 | 繞背（或收盾空檔）蓄力重擊 | 破甲後狀態 |
|---|---|---|---|
| **普通小怪** | **直接永久破甲**（`EffectiveDef = 0`）＋ **暈眩 `2.0s`** | 同左（無舉盾，正反皆可破） | `EffectiveDef` 永久降為 `0` |
| **精英怪**（帶舉盾姿態） | **正面舉盾時會擋下蓄力重擊**，不觸發破甲與暈眩，依正面 `Def` 計傷 | 透過轉身延遲繞至背後（命中幀判定 `(玩家.X - 精英.X)` 與怪面朝相反），無視正面格擋直接**永久破甲**＋ **暈眩 `1.0s`** | 破甲後失去舉盾減傷，`EffectiveDef` 永久降為 `0` |
| **汽水怪 Boss** | **免疫暈眩與永久破甲** | **免疫暈眩與永久破甲**（仍吃繞背命中但無額外破防） | 僅能靠【淋濕】使 `EffectiveDef = Def × 0.5` |

### 4.3 單位基礎數值與平衡檢算表（唯一資料來源）

| 單位 | HP | 基礎 Atk | 基礎 Def | 數值特性與傷害檢算 |
|---|---|---|---|---|
| **玩家（初始）** | `100` | `15` | `3` | 補品回 `40 HP` |
| **隱藏房裝備加成** | — | **`+3`** | **`+3`** | 兩件獨立拾取（`SC005_Wasteland`），依 `WorldState` 重算；滿裝 `Atk 18 / Def 6` |
| **普通小怪** | `45` | `12` | `2` | 初始玩家每刀 `13` 傷（4 刀擊殺）；拿攻擊裝後每刀 `16` 傷（3 刀擊殺） |
| **老鼠**（`SC002` 選擇性練習戰，起始值） | `25` | `8` | `0` | 普通階級，沿用近戰小怪 AI，一次 2 隻、可撤退；初始玩家每刀 `15` 傷（2 刀擊殺），打初始玩家每下 `5` 傷；勝利掉 1 補品 |
| **精英怪** | `120` | `18` | `10` | 初始玩家正面未破甲 `5` 傷、破甲後 `15` 傷；滿裝正面 `8` 傷、破甲後 `18` 傷 |
| **反叛幫組長**（`SC004` 強制戰，暫定值） | `100` | `14` | `8` | 比照**精英階級**（舉盾擋正面蓄力、繞背破甲＋暈眩 `1.0s`），讓玩家在進工廠前先學會繞背。初始玩家正面每刀 `7` 傷、蓄力 `14`；破甲後每刀 `15` 傷、蓄力 `30`。組長打初始玩家每下 `11` 傷（`10` 下擊倒，未計補品） |
| **遠程小怪**（起始值） | `45` | `12` | `2` | 階級比照普通小怪（正反蓄力皆破甲＋暈眩 `2.0s`）；投射物倍率 `×1.0`，打初始玩家 `9`、滿裝 `6`；完美格擋反彈後打自己同類 `10` 傷 |
| **汽水怪 Boss** | `300` | `22` | `12` | 未淋濕 `EffectiveDef = 12`；淋濕後 `EffectiveDef = 6`（檢算見下） |

> 汽水系標記：`SC006` 的汽水系小怪（含汽水系遠程小怪）與 Boss 為汽水系，受淋濕影響；**`SC006` 精英不是汽水系**，不受淋濕影響，必須靠繞背破甲處理。
> 遠程敵人（2026-12-05 定案）：新增「遠程小怪」，與玩家保持距離並發射可被完美格擋反彈的慢速投射物（`EnemyProjectile2D`），玩家貼近時後退拉開距離。出現場景：`SC005_Wasteland`（非汽水系，先教玩家彈反）、`SC006_SodaFactory`（汽水系版本，受淋濕影響）；Boss 的「汽水噴吐」也使用同一種投射物。
> 敵人招式傷害一律為 `Max(1, round(Atk × 招式倍率) − 玩家Def)`，`round` 採四捨五入；倍率 `×1.0` 即為 §4.1 原公式。
> 組長在 Phase 2 先以 `BaseEnemyAI` 最小版代用（無舉盾）；Phase 3 已改用 `Enemy2D_Elite`（掛 `EliteEnemyAI`），具備上表的精英規則（2026-12-05 實機驗證）。
> 精英招式（2026-12-05 起始值，數值在 `EliteEnemyAI` 的 `[SerializeField]`）：**斬擊**為一般攻擊 `×1.0`（可格擋）；**紅光衝刺**為不可格擋攻擊 `×1.0`，只能閃避或跳躍。倍率 `×1.0` 維持上表檢算：組長打初始玩家 `11`、精英打初始玩家 `15` / 滿裝 `12`。

* **Boss 戰節奏平衡檢算（修正無腦硬砍與永控問題）**：
  * **無隱藏房裝備（`Atk 15`）**：未淋濕每刀 `3` 傷（100 刀，明顯刮痧逼迫使用閥門）；淋濕後每刀 `9` 傷（蓄力 `18` 傷），約 4～5 輪淋濕窗口可擊敗。
  * **取得隱藏房攻擊裝（`Atk 18`）**：未淋濕每刀 `6` 傷（仍需 50 刀，無法無視水機制硬劈）；淋濕後每刀 `12` 傷（蓄力 `24` 傷），約 3 輪淋濕窗口即可明確感受裝備優勢。
* **Boss 階段與招式表**（2026-12-05 定案為起始值；數值放在 SO，實機調整後回填本表）：

  | 階段 | 招式 | 類型 | Atk 倍率 | 打初始玩家／滿裝 | 躲避方式 |
  |---|---|---|---|---|---|
  | 一（HP `300`→`151`） | 拍擊 | 近戰，一般攻擊 | `×1.0` | `19` / `16` | 可格擋；完美格擋震退 |
  | 一 | 汽水噴吐 | 遠程慢速投射物（1 發），一般攻擊 | `×0.8` | `15` / `12` | 完美格擋反彈（打 Boss 未淋濕 `6`、淋濕 `12`） |
  | 一 | 衝撞 | **紅光** | `×1.3` | `26` / `23` | 只能閃避或跳躍 |
  | 轉階段（HP ≤ `150`） | 咆哮 | 演出，`1.5s`，不造成傷害 | — | — | — |
  | 二（HP ≤ `150`） | 拍擊／衝撞 | 同第一階段 | 同上 | 同上 | 同上 |
  | 二 | 汽水噴吐 | 改為 3 發扇形 | `×0.8` | 每發 `15` / `12` | 同上 |
  | 二 | 氣泡爆裂 | **紅光**，地面衝擊波 | `×1.2` | `23` / `20` | 跳躍躲過 |
  | 二 | （整體） | 出招間隔縮短 `20%` | — | — | — |

  - 淋濕仍套用 §5.1 的移速 `−25%` 與前搖 `×0.75`；Boss 不吃暈眩與破甲（§4.2）。
  - **Boss 霸體**（2026-12-05 定案）：一般攻擊與蓄力命中都照常扣血，但不硬直、不擊退、不中斷出招；只有**完美格擋拍擊**能打斷 Boss（短硬直）。避免淋濕窗口內連砍把 Boss 鎖死。HP 跨過 `150` 時立即中止目前招式並咆哮。

### 4.4 資源經濟（已定案，數值可於實機調整）

敵人擊敗後永久消失（不可刷怪），因此通關保證不依賴掉落，而是依賴補給點：

| 項目 | 值 | 備註 |
|---|---|---|
| 開局補品數 | `2` | |
| 補品持有上限 | `3` | 超過上限的掉落不發放，並提示「補品已滿」 |
| 補品來源 | 一般編隊與精英編隊勝利**固定**掉 `1` 個（不使用亂數，方便測試與平衡）；補給點補滿至上限 | 掉落寫在各 `BattleEncounterProfile`；組長戰、Boss 戰不掉落 |
| 開局投擲物數 | `0` | 上限 `3`，`SC002` 廢品堆補充 |
| 投擲物補充規則 | 廢品堆與補給點補滿至 `3`，可重複使用 | 見 [01](./01_WORLD_AND_FLOW.md) §4.1 |
| 通關保證 | 進入兩場強制戰前都有補給點，保證以 `100 HP`＋`3` 補品開打 | 所以「全遊戲可取得補品總數」不影響能否通關，只影響路上的容錯 |

* **最差情況檢算（Boss 戰，無隱藏房裝備）**：玩家有效血量 `100 + 3 × 40 = 220`，Boss 每下 `19` 傷，可承受約 `11` 下；需要的輸出約為淋濕窗口內 `34` 刀（或約 `17` 次蓄力）。Phase 3 驗收以實機打通確認，不夠再調 Boss Atk 或補品上限。

---

## 5. 工廠水閥門與敵群攻擊權調度 (`EnemyTurnScheduler`)

### 5.1 汽水工廠水閥門機制（修正永控漏洞）
- 戰場配置至少 **2 個** 可擊破水管閥門。
- 單一閥門擊破潑水後進入 **冷卻 `20.0s`**（確保雙閥門輪流敲擊仍存在乾/濕節奏交替，無法 100% 全程控制）。
  - 2026-12-05 由 `15.0s` 調為 `20.0s`：`N` 個閥門完美輪流時，每個冷卻週期最多製造 `N × 8s` 淋濕；原值 `2 × 8 = 16 ≥ 15` 可以永控。改為 `20s` 後最高淋濕比例 `80%`（每 20 秒至少約 4 秒乾燥）。由 `ValveCoverage` 與 EditMode 模擬測試把關，新增閥門或改秒數時須保持 `閥門數 × 淋濕秒數 < 冷卻秒數`。
  - 潑水只影響閥門「潑水範圍」內的敵人（`WaterValveMechanism` 的 `splashOffset` / `splashSize`），玩家需把 Boss 引到閥門附近；反彈的投射物命中閥門也會觸發潑水。
- 潑水僅對【汽水系小怪】與【汽水怪 Boss】生效，賦予 **【淋濕 `8.0s`】** Debuff（重觸發重置倒數時間，不疊加；戰後清除）：
  - `EffectiveDef` 降低 `50%`
  - 移動速度降低 `25%`
  - 攻擊前搖動畫速率 `× 0.75`（出招變慢，增加玩家繞背與反擊窗口）

### 5.2 `EnemyTurnScheduler` 輪流調度與防死鎖保護
- 2D 戰場同時最多 3 隻敵人，由 `EnemyTurnScheduler` 依序發放攻擊權 Token，嚴禁多隻怪同幀同時重疊出手。
- **死鎖強制回收保護**：當持有攻擊權 Token 的敵人進入「受擊硬直 / 暈眩」狀態，或取得 Token 後超過 **`2.5s`** 仍無法進入有效攻擊前搖（例如距離玩家過遠追不到），調度器必須強制回收 Token 並轉交給下一隻待命敵人，避免戰場集體罰站。

---

## 6. 戰鬥與手感調校參數總表（`[SerializeField]`）

| 參數名稱 | 預設值 | 歸屬腳本 / SO | 備註 |
|---|---|---|---|
| `PerfectParryWindow` | `0.20s` | `CombatStateMachine` | 按下 `RMB` 起始窗口 |
| `NormalBlockDamageMultiplier` | `0.50` | `CombatStateMachine` | 普通格擋承受傷害倍率（減傷 50%） |
| `DodgeCooldown` | `1.00s` | `CombatStateMachine` | 閃避冷卻 |
| `DodgeInvincibleDuration` | `0.30s` | `CombatStateMachine` | 閃避無敵與穿身期間 |
| `OverlapRecoveryTimeout` | `0.30s` | `CombatStateMachine` | 穿身重疊延後恢復上限，超時微推開 |
| `ChargeThreshold` | `0.25s` | `CombatStateMachine` | 長按 `LMB` 轉蓄力門檻（0 延遲先起輕擊） |
| `InputBufferWindow` | `0.15s` | `CombatStateMachine` | 不可取消期間按鍵緩衝保留時間 |
| `TurnTokenTimeout` | `2.50s` | `EnemyTurnScheduler` | 敵人佔用攻擊權超時回收秒數 |
| `ValveCooldown` | `20.0s` | `WaterValveMechanism` | 單一水閥門重置冷卻（2026-12-05 由 15.0 調整，見 §5.1） |
| `WetDuration` | `8.0s` | `WaterValveMechanism` | 汽水系 / Boss 淋濕持續時間 |
| `NormalBreakStunDuration` | `2.0s` | `EnemyData` | 普通小怪破甲暈眩秒數 |
| `EliteBreakStunDuration` | `1.0s` | `EnemyData` | 精英怪破甲暈眩秒數（一般的一半） |
| `PreemptiveStunDuration` | `3.0s` | `EnemyData` | 3D 投擲命中先制開戰暈眩秒數 |
| `PostBattleInvincibleDuration` | `3.0s` | `EncounterCoordinator` | 撤退或敗北還原後 3D 無敵保護秒數 |

### 6.1 手感參數暫定值（已定案為起始值，實機調整）

因禁止以 Animation Event 驅動邏輯，下列時間必須以數值寫在 `[SerializeField]` 或 SO 中，由狀態機計時開關判定框。以下為起始值，實機調手感後直接改 Inspector／SO，並回填本表。

| 參數名稱 | 起始值 | 歸屬腳本 / SO | 備註 |
|---|---|---|---|
| `LightComboCount` | `3` | `CombatStateMachine` | 地面普攻三段連擊；第 3 段結束後回 `IdleMove` |
| `LightAttackStartup` / `Active` / `Recovery` | `0.08s` / `0.08s` / `0.20s` | `CombatStateMachine` | 第 1、2 段；第 3 段後搖 `0.35s` |
| `AirAttackStartup` / `Active` / `Recovery` | `0.08s` / `0.10s` / `0.15s` | `CombatStateMachine` | 落地立即取消（Landing Cancel） |
| `ChargeFullTime` | `0.50s` | `CombatStateMachine` | 從轉入蓄力（按住滿 `0.25s`）起算到蓄滿；**未蓄滿即放開：取消蓄力，進入 `AttackRecovery`，不另外出招**（第一段輕擊已在按下時打出，避免「按住一下就放開」變成多送一刀） |
| `HeavyAttackStartup` / `Active` / `Recovery` | `0.10s` / `0.10s` / `0.40s` | `CombatStateMachine` | 蓄力重擊 |
| `HealDuration` | `1.00s` | `CombatStateMachine` | 戰鬥中飲用時間（探索中為立即） |
| `PotionHealAmount` | `40` | `CombatStateMachine` | 已定 |
| `ParryCounterWindow` | `0.50s` | `CombatStateMachine` | 完美格擋後可反擊的時間 |
| `BlockStunDuration` | `0.15s` | `CombatStateMachine` | 普通格擋受擊硬直 |
| `HitstunDuration` | `0.35s` | `CombatStateMachine` | 玩家受擊硬直 |
| `OpeningStaggerDuration` | `1.00s` | `CombatStateMachine` | 敵先碰到玩家時的開場硬直 |
| `MoveSpeed2D` / `JumpHeight2D` | `6.0 m/s` / `2.5 m` | `Player2DMotor` | 2D 移動速度與跳躍高度 |
| `MoveSpeed3D` / `JumpHeight3D` | `5.0 m/s` / `1.5 m` | `ExplorationController` | 3D 移動速度與跳躍高度（跳躍地形依此設計） |
| `KnockbackDistance` | `1.0 m` | `CombatStateMachine` / `EnemyData` | 受擊／被彈反擊退距離 |
| `EnemyDetectRange` / `DashTriggerRange` | `8.0 m` / `3.0 m` | `ExplorationEnemy` | 3D 敵人發現與衝刺距離 |
| `TurnDelay` | `1.0s` | `EliteEnemyAI` | 玩家繞到背後後，精英持續多久才轉身（繞背窗口）；轉身前站定 |
| `ShieldRaiseDelay` | `0.5s` | `EliteEnemyAI` | 精英出招結束／被打斷／暈眩結束後重新舉盾的延遲（正面收盾空檔） |
| `SlashStartup` / `Active` / `Recovery` | `0.50s` / `0.15s` / `0.70s` | `EliteEnemyAI` | 精英一般斬擊 |
| `DashTelegraphDuration` | `0.80s` | `EliteEnemyAI` / `TelegraphController` | 紅光衝刺預警（站定閃爍） |
| `DashSpeed` / `DashDistance` / `DashRecovery` | `9.0 m/s` / `5.0 m` / `1.20s` | `EliteEnemyAI` | 紅光衝刺；後搖期間不轉身、不舉盾，是主要繞背時機 |
| `DashCooldown` / `SlashesBeforeDash` | `4.0s` / `2` | `EliteEnemyAI` | 衝刺冷卻；距離 ≥ `3.5 m` 優先衝刺，近身連斬 2 次後也改衝刺（不使用亂數） |
| `PhaseTwoHpThreshold` / `RoarDuration` / `PhaseTwoIntervalMultiplier` | `150` / `1.5s` / `0.8` | `BossController` | 轉階段門檻、咆哮秒數、第二階段出招間隔倍率 |
| `AttackInterval` / `NormalMovesBeforeRed` | `1.2s` / `3` | `BossController` | 每招之間的間隔；一般招出滿 3 次後優先紅光招（不使用亂數） |
| `SlamRange` / `SlamStartup` / `Active` / `Recovery` | `1.8 m` / `0.60s` / `0.15s` / `0.80s` | `BossController` | 拍擊（前搖淋濕時 ÷0.75） |
| `SpitStartup` / `Recovery` / `Cooldown` / `SpitMaxRange` | `0.70s` / `0.70s` / `3.0s` / `9 m` | `BossController` | 汽水噴吐；第二階段 3 發扇形角度 `+12° / 0° / −12°` |
| `ChargeTelegraph` / `Speed` / `Distance` / `Recovery` / `Cooldown` | `0.90s` / `8 m/s` / `6 m` / `1.40s` / `5.0s` | `BossController` / `TelegraphController` | 紅光衝撞；距離 `3～9 m` 優先衝撞 |
| `BubbleTelegraph` / `Active` / `Recovery` / `Cooldown` / `MaxRange` | `1.00s` / `0.25s` / `1.20s` / `6.0s` / `8 m` | `BossController` / `TelegraphController` | 第二階段紅光氣泡爆裂；地面衝擊波寬 `16 m`、高 `0.6 m`，跳躍躲過 |

---

## 7. 困難模式（Hard Mode）規格與平衡檢算（2026-12-30 實作）

困難模式採「**玩家數值不變＋敵人基礎攻擊力 × 1.30＋高階狀態機質變＋補給點一次性（戰敗重生還原）**」設計；所有進階行為與一般模式共用同一套狀態機腳本，支援於標題開新局選擇，亦可於暫停選單自由雙向切換（一般 ↔ 困難）。

### 7.1 困難模式傷害檢算表（`MoveAttack = round(Atk × 招式倍率 × 1.30)`）

| 單位／招式 | 一般傷害（初始 Def 3／滿裝 Def 6） | 困難傷害（初始 Def 3／滿裝 Def 6） |
|---|---|---|
| 老鼠（`SC002`） | `5` / `2` | `7` / `4` |
| 普通近戰／遠程小怪 | `9` / `6` | `13` / `10` |
| 反叛幫組長（斬擊／紅光衝刺 ×1.25） | `11` / `8` | `15` / `12`（紅光 `20` / `17`） |
| `SC006` 精英怪（斬擊／紅光衝刺 ×1.25） | `15` / `12` | `20` / `17`（紅光 `26` / `23`） |
| 汽水怪 Boss 拍擊（×1.0） | `19` / `16` | `26` / `23` |
| 汽水怪 Boss 噴吐（×0.8） | `15` / `12` | `20` / `17` |
| 汽水怪 Boss 氣泡爆裂（紅光 ×1.2） | `23` / `20` | `31` / `28` |
| 汽水怪 Boss 衝撞（紅光 ×1.3） | `26` / `23` | `34` / `31` |

### 7.2 困難模式敵人狀態機升級摘要

- **群戰調度器（`EnemyTurnScheduler`）**：攻擊權轉交間隔減半（×0.5），新增「遠程掩護槽」（主攻開招後錯開至少 `0.45s`、冷卻 `2.6s`，絕不同幀無解重疊）。
- **近戰小怪（`BaseEnemyAI`，7 狀態）**：每第 2 刀接快速二段變招連擊（後搖拉長作破綻獎賞）、偵測玩家蓄力時觸發墊步反制、待機時若同側有隊友則主動繞往另一側包夾。
- **遠程小怪（`RangedEnemyAI`，6 狀態）**：每第 2 輪射出間隔 `0.28s`（大於 `0.20s` 完美格擋窗）的兩連發節奏彈、近身貼臉緊急後跳＋牽制彈（冷卻 `4.5s`）、防空微仰角彈道與遠程掩護槽支援。
- **精英怪／反叛幫組長（`EliteEnemyAI`，11 狀態）**：正面舉盾擋蓄力或連扛 3 刀即反打可彈反盾擊（彈反成功強制震開盾牌 `0.8s` 露出正面破甲窗口）、轉身延遲縮短為 `0.65` 倍且每 2 次繞背帶回馬槍、半血（≤ 50%）解鎖折返二段紅光衝刺、破甲後改為二連斬且攻擊間隔縮短 25%。
- **汽水怪 Boss（`BossController`，18 狀態）**：每第 2 次拍擊接延遲二連拍（彈反任一拍皆可打斷霸體）、噴吐升級（一階 2 發交錯／二階 3+2 兩波扇形）、二階每第 2 次衝撞銜接縮短前搖的紅光氣泡爆裂（先閃後跳，結束送 `1.6s` 大破綻）、乾燥進入就緒水閥門區主動衝撞／噴吐脫離、HP ≤ 25% 啟動殘血過壓（前搖 ×0.9、每 2 招必紅光）；水閥門淋濕由 `8.0s` 調整為 `7.0s`，但完美格擋拍擊或反彈噴吐命中 Boss 可延長淋濕 `+1.5s`。
- **補給點限制（`RefillLimitTracker`）**：困難模式下每個 `RefillPoint` 僅限使用 1 次，耗盡後變暗並拒絕補充；若玩家在該次生命中戰敗回到戰前，本命用掉的補給點自動還原為可使用 1 次，勝利後則永久鎖定並寫入存檔。
