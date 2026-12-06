# 音效程式掛點 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 不需任何音檔，先把戰鬥、戰鬥結算、UI 按鈕的音效掛點全部接好，之後只靠 `SoundCue` 資產拖音檔即可發聲。

**Architecture:** Core 提供 `SoundCue` SO 與 `ISfxPlayer` 服務（Bootstrap 常駐 `SfxPlayer` 以聲道池播放、走 SFX Mixer 群組）；各模組新增只監聽既有事件的驅動元件，不改既有邏輯。選音檔、音高、節流、搶聲道、敵人狀態比對寫成 internal 純邏輯供 EditMode 測試。

**Tech Stack:** Unity 6000.6.8f1、C#、uGUI、NUnit EditMode（`EdenFall.Tests.EditMode`）。

**Spec:** `docs/superpowers/specs/2026-12-06-audio-hooks-design.md`

## Global Constraints
- 只新增腳本；不修改任何既有 `.cs` 的邏輯。
- 跨模組只經 `CoreServices`、`BattleEvents`；Combat 不引用 Exploration／UI。
- 公開類別與關鍵方法附中文 `/// <summary>`；`[SerializeField] private` 一律加 `[Tooltip]`。
- Debug Log 包在 `#if UNITY_EDITOR || DEBUG`。
- 場景物件取用 `CoreServices` 只在 `Start()` 之後（`SoundCue.Play` 由呼叫端在事件中呼叫，天然滿足）。
- 不新增 `.unity`／`.prefab`／SO 資產（全部列清單等負責人同意）。

## Review Focus
- `SoundCue` 的 `clips` 為空或含 null 元素 → 安靜略過，不例外。（Task 1 測 `PickClipIndex(0, …) == -1`；Task 2 播放時跳過 null clip）
- 同一幀大量命中（群戰）→ 依 `minInterval` 節流、聲道滿時搶最早開始的，不爆音。（Task 1 測 `IsThrottled`、`PickVoice`）
- 敵人第一次發布快照（生成）不應出聲；死亡不應同時播受傷。（Task 3 測）
- 暫停（`timeScale = 0`）時 UI 音效仍可播、節流仍正確。（Task 2 節流用 `Time.unscaledTime`）
- 選單開啟時程式自動選取第一個按鈕不應播「選取」音。（Task 5 只在 `AxisEventData` 時播）

---

### Task 1: Core 純邏輯 `SoundCueRules`

**Files:**
- Create: `Assets/Scripts/Core/Audio/SoundCueRules.cs`
- Test: `Assets/Tests/EditMode/AudioHookTests.cs`

**Interfaces — Produces（`internal static class SoundCueRules`, namespace `EdenFall.Core`）:**
- `int PickClipIndex(int clipCount, int lastIndex, float random01)`：0 個 → -1；1 個 → 0；多個時從「排除 lastIndex 的其餘」中依 random01 取，不連續重複。
- `float PickPitch(float min, float max, float random01)`：min>max 時對調後線性內插。
- `bool IsThrottled(float now, float lastPlayTime, float minInterval)`：`minInterval > 0 && now - lastPlayTime < minInterval`。
- `int PickVoice(bool[] busy, float[] startTimes)`：第一個不忙的；全忙回傳 startTimes 最小者。

- [ ] 測試：`PickClipIndex(0,-1,0.5f)==-1`；`(1,0,0.9f)==0`；`(3,1,r)` 對 r∈{0,0.49,0.51,0.99} 結果都 ≠1 且在 [0,2]；`(3,-1,0.99f)` 在 [0,2]。`PickPitch(0.9f,1.1f,0.5f)≈1.0`；`(1.1f,0.9f,0f)≈0.9`。`IsThrottled(1.0f,0.95f,0.1f)==true`；`(1.0f,0.85f,0.1f)==false`；`(1.0f,0.99f,0f)==false`；初始 `lastPlayTime=float.NegativeInfinity` 時 false。`PickVoice({true,false,true},…)==1`；`PickVoice({true,true,true},{3,1,2})==1`。
- [ ] 實作 → 測試全綠。

### Task 2: `SoundCue`、`ISfxPlayer`、`SfxPlayer`、`BattleStingerSfx`

**Files（Create，皆 `Assets/Scripts/Core/Audio/`）:** `SoundCue.cs`、`ISfxPlayer.cs`、`SfxPlayer.cs`、`BattleStingerSfx.cs`

**Interfaces — Produces:**
- `public sealed class SoundCue : ScriptableObject`（`[CreateAssetMenu(menuName = "EdenFall/Audio/Sound Cue", fileName = "SFX_New")]`）欄位：`AudioClip[] clips`、`float volume = 1`（Range 0..1）、`float pitchMin = 1`、`float pitchMax = 1`、`float minInterval = 0.05f`、`float spatialBlend = 0`（Range 0..1）。唯讀屬性同名 PascalCase。方法 `public void Play()`、`public void Play(Vector3 position)`：`CoreServices.TryGet(out ISfxPlayer p)` 成功才呼叫 `p.Play(this, …)`。
- `public interface ISfxPlayer { void Play(SoundCue cue, Vector3? position); }`
- `public sealed class SfxPlayer : MonoBehaviour, ISfxPlayer`：`[SerializeField] AudioMixerGroup sfxGroup`、`[SerializeField] int voiceCount = 12`。Awake 建 voiceCount 個子物件 AudioSource（playOnAwake=false、output=sfxGroup）並 `CoreServices.Register<ISfxPlayer>(this)`；OnDestroy Unregister。每個 cue 記錄最後播放時間與最後音檔索引（Dictionary，不寫回 SO）。節流用 `Time.unscaledTime`。clip 為 null 時略過。spatialBlend>0 且有 position 時設定該聲道位置。**本物件須獨立放在 Bootstrap 根層，不可放在 AudioManager 底下**（AudioManager 每幀跟相機移動）。
- `public sealed class BattleStingerSfx : MonoBehaviour`：欄位 `battleStartCue`、`victoryCue`、`defeatCue`、`retreatCue`（`SoundCue`）；OnEnable/OnDisable 訂閱 `BattleEvents.BattleStarted`、`BattleEnded`（依 `BattleOutcome` 分派）。

- [ ] 實作 → Unity 編譯無錯誤。

### Task 3: 敵人側 `EnemyStatusDiff` ＋ `EnemyCombatSfxDriver`

**Files:**
- Create: `Assets/Scripts/Combat/Logic/EnemyStatusDiff.cs`、`Assets/Scripts/Combat/Feedback/EnemyCombatSfxDriver.cs`
- Test: `Assets/Tests/EditMode/AudioHookTests.cs`

**Interfaces — Produces:**
- `[Flags] internal enum EnemySoundEvent { None = 0, Hurt = 1, ArmorBroken = 2, WetStarted = 4, Died = 8 }`
- `internal static EnemySoundEvent EnemyStatusDiff.Compare(bool hasPrevious, in EnemyHudStatus previous, in EnemyHudStatus current)`：無前次 → None；前活後死 → Died（不含 Hurt）；HP 下降仍存活 → Hurt；破甲 false→true → ArmorBroken；淋濕 false→true → WetStarted；可組合。
- `EnemyCombatSfxDriver`（掛 Player2D）：欄位 `hurtCue`、`armorBreakCue`、`wetCue`、`deathCue`、`bossDeathCue`、`bossRoarCue`；監聽 `BattleEvents.EnemyStatusChanged`（以 `Dictionary<int, EnemyHudStatus>` 存前次）與 `BossPhaseChanged`（Roar → bossRoarCue）。死亡時 `IsBoss` 用 bossDeathCue（留空則退回 deathCue）。

- [ ] 測試：生成首包 → None；HP 10→7 → Hurt；HP 3→0 → Died 且不含 Hurt；ArmorBroken false→true 且 HP 降 → Hurt|ArmorBroken；IsWet false→true → WetStarted；淋濕重置（true→true）→ None。
- [ ] 實作 → 測試全綠。

### Task 4: 玩家側 `PlayerCombatSfxDriver` ＋ `AudioCue`

**Files（Create，`Assets/Scripts/Combat/Feedback/`）:** `PlayerCombatSfxDriver.cs`、`AudioCue.cs`

**Interfaces:**
- Consumes：`CombatStateMachine.Brain`、`.HitResolved(HitOutcome, AttackInfo)`、`.Defeated`；`PlayerCombatBrain.AttackActiveStarted(PlayerAttackKind,int)`、`JumpStarted`、`DodgeStarted`、`HealCompleted`、`StateChanged`。
- `PlayerCombatSfxDriver`（`[RequireComponent(typeof(CombatStateMachine))]`）欄位：`lightAttackCue`、`airAttackCue`、`heavyAttackCue`、`jumpCue`、`dodgeCue`、`blockCue`、`parryCue`、`hurtCue`、`healCompletedCue`、`healInterruptedCue`、`defeatedCue`。HitResolved 在 Awake 訂閱、Brain 事件在 Start 訂閱（同 `CameraShakeDriver`／`PlayerCombatFeedback`）。喝藥被打斷沿用 `PlayerCombatFeedback` 的 LateUpdate 判斷方式。
- `AudioCue : CombatCue`：欄位 `playCue`（OnPlay 播）、`triggerCue`（Trigger 播）、`useWorldPosition`。

- [ ] 實作 → 編譯無錯誤。

### Task 5: `UiButtonSfx`

**Files:** Create `Assets/Scripts/UI/Common/UiButtonSfx.cs`

- `[RequireComponent(typeof(UnityEngine.UI.Button))]`，實作 `IPointerEnterHandler`、`ISelectHandler`；欄位 `clickCue`、`hoverCue`。onClick 播 clickCue；PointerEnter 與「`eventData is AxisEventData` 的 OnSelect」播 hoverCue；`!button.IsInteractable()` 時不出聲。

- [ ] 實作 → 編譯無錯誤。

### Task 6: 驗證與交接
- [ ] Console 無編譯錯誤；EditMode 全部測試綠（TestRunnerApi 非同步、結果寫檔輪詢）。
- [ ] 列出資產／場景變更清單（Bootstrap、Player2D、`Assets/Data/Audio/SFX_*.asset`、UI 按鈕）請負責人同意後再做。
- [ ] 問負責人後 commit：`feat(p4): 新增音效程式掛點（SoundCue／SfxPlayer／戰鬥與 UI 驅動）`；spec 與 plan 另一個 `docs(p4)` commit。
