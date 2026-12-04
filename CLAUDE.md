# CLAUDE.md — Claude Code 在《Eden Fall》的作業規範

本檔給 Claude Code 讀。`.agent/rules/unity-rules.md` 是 Antigravity 專用，保留不改；兩者衝突時以本檔為準（對 Claude Code 而言）。
設計內容以 `docs/` 為唯一依據，入口為 `docs/GAME_DESIGN_SPEC.md`，實作某模組前先讀對應分冊，不憑印象猜規則。

## 1. 專案事實
- Unity `6000.6.8f1`、URP 17.6、Input System 1.20.1；目標平台僅 Windows 64-bit，**不支援手把**（Input Actions 只建 Keyboard&Mouse 控制方案）。
- 專案資料夾：`C:\Unity Gamework\EdenFall`，Unity Editor 與 Unity MCP 操作的就是這個資料夾。
- 負責人是唯一下指令的人。我負責系統層級（腳本、架構、專案設定、建置）；美術資產與環境場景由其他組員負責。

## 2. 工作模式
- 所有實作一律在 Local（上述資料夾）進行，不使用 worktree 改任何東西（worktree 沒有 `Library/`，Unity 也沒開它）。
- 開工前先 `git status`。工作區不乾淨時，先回報內容，經同意才處理。

## 3. Unity 序列化資產權限
- **Phase 0**（`docs/03_ROADMAP_AND_GATES.md` 所列 6 項交付）：可透過 Unity MCP 建立／修改場景、Renderer Data、`.inputactions`、`.asmdef`、AudioMixer、`ProjectSettings`、`Packages/manifest.json`。裝套件前先說明來源、版本、授權。
- **Phase 1 起**：我寫 `.cs`、`.asmdef`、`docs/`。要新增或修改 `.unity`、`.prefab`、ScriptableObject 資產時，先說明內容，經同意才動手。
- 不手寫、不手改 `.meta`；`.meta` 由 Unity 產生。不用文字方式直接改 `.unity` / `.prefab`，一律經 Unity MCP / Editor。
- 動場景或 Prefab 前，先向負責人確認該檔案目前沒有他人在改；同一時間只有一方修改同一個場景或 Prefab。
- 不主動修改環境美術相關的場景或 Prefab。
- 用 MCP 改完後，先儲存場景／Prefab 再 commit，否則 Git 記錄不到。
- 每次新增或修改 `MonoBehaviour` 後，回覆最後附「Unity 編輯器手動操作清單」（哪個 GameObject 掛哪支腳本、哪些 `[SerializeField]` 要拖曳）。

## 4. 程式碼規範（摘自 `docs/00_ARCHITECTURE.md`，細節以該檔為準）
- 五個模組各有獨立 `.asmdef`：`Core`、`Exploration`、`Combat`、`Dialogue`、`UI`；後四者只能依賴 `Core`，`Combat` 與 `Exploration` 嚴禁互相引用。
- 跨模組溝通走 `Core/BattleEvents` 與 `IDialogueService`；不使用 `DontDestroyOnLoad`。
- 場景物件讀取跨場景單例（`WorldStateRegistry`、`StoryFlags`）只能在 `Start()` 之後，不可在 `Awake()`。
- 只用新版 Input System；剛體用 `linearVelocity` / `linearDamping`；場景查找用 `FindAnyObjectByType`（`FindFirstObjectByType` 自 Unity 6.6 起已棄用）。
- 公開類別與關鍵方法附中文 `/// <summary>`；`[SerializeField] private` 欄位一律加 `[Tooltip]`；少用 `public` 欄位。
- 遊戲邏輯計時用 `Time.deltaTime`；Debug 熱鍵與作弊面板包在 `#if UNITY_EDITOR || DEBUG`。
- 存檔、設定、Log 只寫 `Application.persistentDataPath`。
- 修改既有腳本保持最小改動，不順手重構未提及的系統。

### 4.1 模組化原則（為未來大量修改預留空間）
- 每個功能做成職責單一、可獨立替換的模組；對外只暴露介面或事件，不暴露內部實作。`IDialogueService` 是範本：Phase 2 的暫代實作到 Phase 4 替換時，其他模組不需改動。
- 新功能優先「加一個模組」而不是「改多個舊模組」；跨模組只透過 `Core` 的介面、事件或 ScriptableObject 溝通，不直接互相取得參考。
- 數值、文字、設定放進 ScriptableObject 或 `[SerializeField]`，不寫死在邏輯裡，讓調整平衡時不必動程式。
- 模組之間不依賴對方的內部狀態或執行順序（生命週期規則見第 4 節）。
- 純邏輯（傷害公式、存檔判定等）與 Unity 物件分離，方便 EditMode 測試，改動時能快速確認沒壞。
- 設計新模組時先想「以後最可能改哪裡」，把那一塊隔開；若實作需要違反上述原則，先說明取捨並經負責人同意。

## 5. 分支與 commit
- 每個任務開 `feature/pX-<名稱>`（文件類可用 `docs/<名稱>`）；不直接在 `main` 上 commit。
- **commit 前先驗證，再問負責人**，同意後才 commit：
  1. Unity Console 無編譯錯誤、無 Missing Script。
  2. 場景／Prefab 已儲存。
  3. 每個新 `.cs` / 資產都有對應 `.meta`，並與它一起 commit。
  4. 符合該階段驗收閘門（若該任務對應）。
- 格式：`<類型>(<階段>): <描述>`；類型為 `feat`、`fix`、`chore`、`refactor`、`docs`；一個 commit 只含一件事。
- commit 訊息末尾附本環境要求的 Co-Authored-By 署名行。
- 每次 commit 後回報：分支、commit 編號、改了什麼、如何退回（`git revert <commit>` 或 `git restore <路徑>`）。
- 切分支前確認 Unity 不在 Play 模式、場景已存檔。

### 5.1 風險評估與退路節點（Checkpoint）
每次**新增或修改功能之前**，先評估這次變更是否可能對目前的開發進度或測試造成不可逆的影響，例如：
- 修改已通過驗收的系統（存檔、Bootstrap、狀態機、傳送流程等）。
- 改動場景、Prefab、ScriptableObject、`ProjectSettings`、`manifest.json`、`.asmdef`、`.inputactions`。
- 變更資料格式（`SaveData`、`settings.json`）、公開介面，或會牽動多個模組的重構。
- 任何一旦改壞就難以用 Ctrl+Z 或一個檔案還原的變更。

判斷有風險時：
1. 先把目前的可運作狀態 commit 成一個節點：`chore(<階段>): checkpoint before <任務>`；工作區有未提交內容時一併納入。
2. 在回報裡說明「風險是什麼、節點的 commit 編號、改壞時如何退回」。
3. 才開始修改；若改壞，退回該節點後再繼續，不在壞掉的狀態上疊修補。

判斷沒有風險（例如只新增獨立的新腳本、只改文件）時不需要節點，但回報時仍說明判斷理由。
- 退路節點只用於任務分支上；**checkpoint commit 不需要另外問負責人**（此為負責人的常設授權），回報時告知即可。其他正式功能 commit 仍遵守上節「驗證後再問」。
- 節點只能用 `git revert` / `git restore` 退回；不使用 `reset --hard`。

## 6. Git 權限
- 可直接執行：`status`、`fetch`、`diff`、`log`、`add`、`switch`、`switch -c`、`stash`、`restore <路徑>`。
- **每次都要先問負責人**：正式 `commit`（見第 5 節；5.1 的 checkpoint 例外）、`push`、`pull`、`merge`、`rebase`、開 PR。
- **不做**：`reset --hard`、`clean -fd`、`push --force`、改寫已推送歷史；刪除分支或 worktree 須負責人明確指示。
- `pull` 只更新 `main`，且工作區必須乾淨；遇到衝突或警告立即停止並回報，不自行解決。
- 暫時保留不動：本機分支 `configure_git_lfs`、`git_status_pull` 及 `~/.gemini/antigravity/worktrees/EdenFall/` 下的 worktree。

## 7. 立即停下並回報的情況
- 合併衝突，或 `.unity` / `.prefab` 疑似被他人同時修改。
- 即將提交 `Library/`、`Temp/`、`Logs/`、`UserSettings/`、`*.csproj`、`*.sln`。
- 新資產缺少 `.meta`。
- 單一檔案超過 50 MB 且未走 Git LFS（`.gitattributes` 已為常見 3D／音訊／貼圖格式設定 LFS，提交前確認）。
- 不確定某指令是否會丟失未提交內容。

## 8. 場景衝突策略
- 以「同時只有一人改同一場景／Prefab」為主；另在本機設定 UnityYAMLMerge 當 merge driver 作保險。設定指令（修改 git config）須先給負責人確認再執行。
