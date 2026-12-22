# 04. 美術資源存放路徑、命名規格與 2.5D 製作指南

> [!IMPORTANT]
> 本文件是給**專案負責人、美術人員與 AI 開發代理**共同對齊的資產標準書。所有匯入 `Assets/` 的圖片、3D 模型與音效，請嚴格遵守本文件的資料夾分類與命名規則，以確保開發階段能用佔位物件先行測試，正式美術進場後能無痛一鍵替換。

---

## 1. 2.5D 空間與視角製作規範

1. **空間維度與表現形式**：
   - **物理與空間本質**：全探索場景皆為真實 **3D 空間**（使用 3D `Collider`、3D `Rigidbody` 與 3D 跳躍高度）。
   - **視覺組成**：
     - **主角（探索）**：**8 方向 2D 逐幀動畫**（置於 `Player3DRoot/Visuals`，面向攝影機）。美術畫 5 個方向（`Front`、`FrontSide`、`Side`、`BackSide`、`Back`，名稱帶 `Side` 者一律朝右），朝左由程式水平翻轉。主角掛 `PlayerMapSprite`（不掛 `BillboardToCamera`）：圖片保持直立並依鏡頭俯角拉高，避免靠牆時後仰插進牆裡。影子由另一片只投影的 `SpriteShadow` 用同一格圖投出人形，水平對準場景的 Directional Light。每格 256×320、每列 9 格、10 fps，腳底中心固定在格子水平正中、離下緣 16 px。
     - **環境與場景物件**：採用 **2.5D 圖層堆疊**（多個 2D Sprite / Quad / Plane 依前後景深 Z 軸錯落擺放，營造立體層次）。
     - **NPC（地圖內）**：**固定位置、不會移動的 2D 立繪圖片**（掛載 `BillboardToCamera`）。
2. **斜 45° 俯視攝影機與 Billboard 防穿幫規則**：
   - 探索相機為**固定俯視約 45 度角**的 3D 跟隨鏡頭。
   - 所有地圖內 2D NPC（與需要的 2D 垂直物件）之 `Visuals` 子物件必須掛載 `BillboardToCamera` 腳本，**直接對齊主攝影機平面旋轉**（`transform.rotation = cam.transform.rotation`），確保不論玩家與攝影機如何移動，立繪永遠完全正面面向鏡頭、不出現紙片斜切穿幫（同時嚴禁旋轉 `Root` 碰撞體）。
3. **2.5D 排序與透明度防閃爍規則**：
   - 地圖中 2D 物件與 NPC 圖片建議優先使用 **Alpha Clipping（Cutout，裁切透明邊緣）** 寫入深度緩衝（Z-Write），避免斜 45° 視角下大量半透明圖層前後穿插閃爍（Sorting Glitch）。

---

## 2. 無美術資源前的佔位測試機制（Greybox / Placeholder）

在正式美術圖檔尚未匯入前，系統必須支援「純佔位測試」：
- **地圖內 2D NPC 佔位**：於 `NPC_Root/Visuals` 放一個簡單的 `Quad` / `Plane` 或 Unity 內建白色方塊 `Sprite`（可貼簡易文字標籤），掛載 `BillboardToCamera` 與 3D 互動碰撞體，即可實機測試斜 45° 視角跟隨與 `F` 鍵互動。
- **對話框立繪佔位**：對話資料（`SpeakerData`）內建 `Sprite portrait` 欄位；當尚未指定正式立繪時，UI 自動顯示內建佔位底圖（或色塊／測試圖示），確保 Phase 2 就能實機驗證「立繪出現、左右站位切換、隱藏與表情替換」邏輯完全正常。

---

## 3. 資料夾結構標準（`Assets/Art/`）

請勿將美術檔案散落在 `Assets/` 根目錄或 `Assets/Scripts/` 內，統一歸檔至以下目錄：

```text
Assets/
└── Art/
    ├── Characters/
    │   ├── PlayerMap/         # 主角探索用 8 方向 2D 逐幀動畫
    │   ├── Player2D/          # 主角 2D 戰鬥 Sprite 與幀動畫
    │   ├── Enemies3D/         # 探索地圖上的 3D 敵人外觀（3D Model 或 Billboard 立繪，形式待定）
    │   └── Enemies2D/         # 小怪、精英、組長、Boss 2D 戰鬥 Sprite 與動畫
    ├── NPCs/
    │   ├── MapSprites/        # 地圖內站立用 2D 立繪（Billboard 用）
    │   └── Portraits/         # 對話框 UI 專用半身立繪（含不同表情）
    ├── Environments/
    │   ├── Common/            # 跨場景通用 2.5D 物件（門、補給點、投擲物）
    │   ├── SC001_Home/        # 各關卡專屬 2.5D 圖層堆疊素材（背景/中景/地面/前景）
    │   ├── SC002_AntiqueYard/
    │   ├── SC003_Guild/
    │   ├── SC004_Checkpoint/
    │   ├── SC005_Wasteland/
    │   ├── SC006_SodaFactory/
    │   ├── SC007_BossChamber/
    │   └── BattleBackgrounds/ # 2D 戰鬥場景背景圖層
    ├── UI/                    # 按鈕、血條、圖示、標題底圖
    ├── Fonts/                 # Noto Sans TC 原檔、OFL.txt 與 TMP 字型資產
    ├── VFX/                   # 特效貼圖、粒子材質
    └── Audio/
        ├── BGM/               # 背景音樂
        └── SFX/               # 音效（打擊、格擋、水閥門、UI）
```

### 3.1 非美術資產的資料夾（程式端負責）

```text
Assets/
├── Scenes/                    # Bootstrap、Title、SC001～SC007、Battle_*
├── Scripts/                   # Core / Exploration / Combat / Dialogue / UI（各自 .asmdef）
├── Tests/EditMode/            # EdenFall.Tests.EditMode
├── Prefabs/
│   ├── Core/                  # Bootstrap 常駐物件、常駐 UI Canvas
│   ├── Exploration/           # Portal、SpawnPoint、ExplorationEnemy、PickupItem、NPC
│   └── Combat/                # 2D 玩家、2D 敵人、水閥門、投射物
├── Data/                      # ScriptableObject 資產
│   ├── Enemies/               # EnemyData_<名稱>.asset
│   ├── Encounters/            # Encounter_<場景>_<編號>.asset（BattleEncounterProfile）
│   └── Dialogue/              # Dlg_<場景>_<NPC>_<編號>.asset（DialogueData）
└── Settings/                  # URP Asset、Renderer Data、AudioMixer
```

---

## 4. 檔案命名規範（讓人與 AI 一看就懂）

**基本公式**：`[類別前綴]_[所屬場景或角色]_[描述]_[編號或表情].[副檔名]`  
（一律使用 **英文／底線 `_`**，禁止空白鍵與中文檔名，避免打包或跨平台路徑錯誤。）

| 資產類型 | 存放資料夾 | 命名格式範例 | 說明 |
|---|---|---|---|
| **地圖內 NPC 立繪** | `Art/NPCs/MapSprites/` | `NPC_SC003_Quinnie_Map.png`<br/>`NPC_SC004_Guard_Map.png` | 清楚標示哪一關的哪個 NPC（地圖站立用） |
| **對話 UI 立繪** | `Art/NPCs/Portraits/` | `Portrait_Quinnie_Normal.png`<br/>`Portrait_Quinnie_Happy.png`<br/>`Portrait_RebelLeader_Angry.png` | 標示角色名與情緒表情，供對話系統依表情切換 |
| **2.5D 場景圖層物件** | `Art/Environments/SC00X_.../` | `Env_SC002_BG_Sky.png`<br/>`Env_SC002_Mid_Shelf_01.png`<br/>`Env_SC002_FG_Pillar_01.png` | 建議加上 `BG`（遠景）、`Mid`（中景）、`FG`（前景）方便圖層堆疊 |
| **共通互動物件** | `Art/Environments/Common/` | `Prop_Portal_Gate.png`<br/>`Prop_SupplyPoint.png`<br/>`Prop_Throwable_Can.png` | 傳送門、補給點、可投擲道具 |
| **主角探索動畫** | `Art/Characters/PlayerMap/` | `Map_Player_Idle_Front.png`<br/>`Map_Player_Run_BackSide.png` | `Map_Player_[動作]_[方向].png`，規格見 §1 |
| **2D 戰鬥角色圖** | `Art/Characters/Enemies2D/`<br/>`Art/Characters/Player2D/` | `Cbt_SodaBoss_Idle.png`<br/>`Cbt_Elite_Shield.png`<br/>`Cbt_Player_Attack_01.png` | 2D 戰鬥專用 Sprite / Sprite Sheet |
| **3D 探索敵人** | `Art/Characters/Enemies3D/` | `Map_Enemy_SC005_Patrol.fbx`（或 `.png`） | 探索地圖上的敵人外觀，形式待定 |
| **字型** | `Art/Fonts/` | `NotoSansTC-Regular.ttf`（保留官方檔名）<br/>`OFL.txt`<br/>`Font_Main_SDF.asset` | 原始字型保留官方檔名以利授權追溯；TMP 資產依本表命名 |
| **UI 介面圖** | `Art/UI/` | `UI_Btn_Primary.png`<br/>`UI_Icon_WetDebuff.png` | 按鈕、狀態圖示、血條框 |
| **音效與音樂** | `Art/Audio/BGM/` 或 `SFX/` | `BGM_Factory.ogg`<br/>`SFX_Parry_Perfect.wav` | BGM 與各類事件音效 |
