# 音效程式掛點設計（Phase 4）

- 日期：2026-12-06
- 分支：`feature/p4-audio-hooks`
- 規模：小型變更（全部為新增腳本，不改既有邏輯）

## 目的
專案目前沒有任何音檔。先把「什麼時候該出聲」全部接好，之後負責人把音檔放進 `Assets/Art/Audio/SFX/`、在 Inspector 拖曳即可發聲，音量、音高、隨機輪替都在資產上調整，不必改程式。對應 docs/03 Phase 4「完整 3D/2D 音效、打擊回饋」的程式部分。

## 目標
- 每個音效是一份 `SoundCue` ScriptableObject，可調：多個音檔隨機輪替（避免連續重複）、音量、音高隨機範圍、最短重播間隔、2D／3D 定位比例。
- 全部音效走 `MainAudioMixer` 的 SFX 群組，設定頁 SFX 滑桿直接生效。
- 戰鬥玩家側、敵人側、戰鬥開始／結算、UI 按鈕都有掛點。
- `SoundCue` 欄位留空或缺少 `SfxPlayer`（例如直接 Play 某個場景）時安靜略過，不報錯。

## 非目標
- 頓幀（Hitstop）：牽涉 `timeScale`，另開任務。
- 探索 3D 音效（腳步、撿取、傳送門、投擲）：目前探索端沒有對應事件，另開任務補。
- 循環音效／環境音、對話打字音、BGM 行為變更、`TelegraphController` 既有預警音欄位的改動。
- 任何音檔的取得或製作。

## 反目標（做了也算失敗）
- 為了出聲而修改戰鬥判定、狀態機或 UI 流程的既有邏輯。
- 音效繞過 SFX 群組，導致設定頁音量無效。
- 大量同時命中時爆音或吃光聲道。

## 做法比較
- **A（採用）**：每個音效一份 `SoundCue` SO＋Bootstrap 常駐 `SfxPlayer`＋各處只「監聽」現有事件的驅動元件。全為新增腳本；加新音效只要新建資產。代價是資產數量較多（約 20 份）。
- B：`SfxId` 列舉＋一張總表 SO。單一檔案好填，但每加一個音效要改列舉，且需在既有戰鬥／UI 腳本插入呼叫，違反「加模組不改舊模組」。
- C：各物件自掛 AudioSource。音檔散落各 Prefab，每個都要手動接 SFX 群組，難以統一調音。

負責人選 A（2026-12-06）。

## 設計
### Core（`Assets/Scripts/Core/Audio/`）
- `SoundCue`（ScriptableObject，`CreateAssetMenu`）：`clips[]`、`volume`、`pitchMin/pitchMax`、`minInterval`、`spatialBlend`。`Play()`／`Play(Vector3)` 透過 `CoreServices` 取得 `ISfxPlayer`，取不到就略過。
- `SoundCueRules`（純邏輯，EditMode 測試）：選音檔（多於一個時不連續重複）、在範圍內取音高、判定是否仍在最短間隔內。
- `ISfxPlayer`（介面）＋ `SfxPlayer`（MonoBehaviour，掛 Bootstrap）：預建 N 個（預設 12）AudioSource，Output 指向 SFX 群組；聲道滿時搶最早開始的那個。間隔判定用 unscaled 時間，暫停中 UI 音效照常可播。
- `BattleStingerSfx`（MonoBehaviour，掛 Bootstrap）：監聽 `BattleEvents` 的開戰、勝利、敗北、撤退各播一個 SoundCue。

### Combat（`Assets/Scripts/Combat/Feedback/`）
- `PlayerCombatSfxDriver`（掛 Player2D）：監聽 `PlayerCombatBrain` 與 `CombatStateMachine` 既有事件──輕擊／空中攻擊／蓄力重擊出手、跳、閃避、格擋擋下、完美格擋、受擊、喝完藥、被打斷喝藥、玩家倒下、Boss 咆哮。
- `EnemyCombatSfxDriver`（掛 Player2D，每場戰鬥一份）：監聽 `BattleEvents.EnemyStatusChanged`，以前後快照比對出「受傷、破甲、開始淋濕、死亡（一般／Boss 分開）」。
- `EnemyStatusDiff`（純邏輯，EditMode 測試）：前述比對規則。
- `AudioCue : CombatCue`：讓現有 `CombatCue` 欄位（例如 `HitboxCueDriver`）也能直接播 SoundCue（Play／Trigger 各播一次）。

### UI（`Assets/Scripts/UI/Common/`）
- `UiButtonSfx`（掛在按鈕上）：點擊、滑鼠移入／鍵盤選取各一個 SoundCue；按鈕不可互動時不出聲。

## 需負責人同意後才動的資產（實作完成後列清單再問）
- `Bootstrap.unity`：在 AudioManager 旁加 `SfxPlayer`、`BattleStingerSfx`。
- `Player2D.prefab`：加 `PlayerCombatSfxDriver`、`EnemyCombatSfxDriver`。
- `Assets/Data/Audio/SFX_<名稱>.asset`：建立空的 SoundCue 資產（音檔欄位留空，等負責人放音檔）。
- UI 按鈕掛 `UiButtonSfx`：Title／暫停／設定面板，數量多，可分批或由負責人自行掛。

## 留給實作者決定
- 各驅動元件的欄位命名與 Tooltip 文字。
- `SfxPlayer` 預設聲道數與搶聲道細節（以不爆音為準）。
- Debug Log 內容（包在 `#if UNITY_EDITOR || DEBUG`）。
