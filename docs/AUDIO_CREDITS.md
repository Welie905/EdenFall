# 音效來源與授權紀錄

本檔記錄 `Assets/Art/Audio/` 下每個外部音檔的來源、下載日期與授權條件，發行時一併附上。
新增或替換音檔時，請在對應表格補一列；移除音檔時，把那一列刪掉。

## 來源一：casper.tw 音效庫

- 網站：https://www.casper.tw/sound-effects/zh-tw/
- 授權頁：https://www.casper.tw/sound-effects/zh-tw/license/（2026-12-06 查閱）
- 授權摘要（以授權頁原文為準，此處只是重點整理）：
  - 可用於遊戲，包含付費遊戲。
  - 不強制標示出處；網站建議的標示文字為「音效：www.casper.tw/sound-effects」。
  - 禁止把音檔重新包裝成音效庫轉售或散布、禁止登記 Content ID、禁止拿去訓練 AI。
  - 全部音效由 Stable Audio（AI）生成。網站自己說明 AI 生成內容的著作權狀態並不明確。
- 發行時的標示：建議在製作人員名單寫上「音效：www.casper.tw/sound-effects」。
- 下載方式：網站的 MP3 直連，下載後只改檔名，不改音檔內容。匯入設定為 Force To Mono、Decompress On Load。

### 第一批：2D 戰鬥音效（2026-12-06 下載）

| 專案檔名（`Assets/Art/Audio/SFX/`） | 使用的 SoundCue（`Assets/Data/Audio/`） | 原始檔名（網站上的名稱） | 下載網址 |
|---|---|---|---|
| SFX_Battle_Start.mp3 | SFX_Battle_Start | stinger-synth-hit（合成器重擊） | https://sound-effects.casper.tw/audio/stinger-synth-hit.68c3b1f5.mp3 |
| SFX_Battle_Victory.mp3 | SFX_Battle_Victory | fanfare-stage-clear-arp（像素琶音） | https://sound-effects.casper.tw/audio/fanfare-stage-clear-arp.5017f202.mp3 |
| SFX_Battle_Defeat.mp3 | SFX_Battle_Defeat | life-lost-short-cartoon-fail-tones（失去一命下滑音） | https://sound-effects.casper.tw/audio/life-lost-short-cartoon-fail-tones.23c6ff4b.mp3 |
| SFX_Battle_Retreat.mp3 | SFX_Battle_Retreat | dash-air-burst-whoosh（空中衝刺聲） | https://sound-effects.casper.tw/audio/dash-air-burst-whoosh.e017b0a7.mp3 |
| SFX_Boss_Death.mp3 | SFX_Boss_Death | 8-bit-explosion-crunch（8位元爆炸聲） | https://sound-effects.casper.tw/audio/8-bit-explosion-crunch.34e82c33.mp3 |
| SFX_Boss_Roar.mp3 | SFX_Boss_Roar | roar-cartoon-dragon（卡通龍） | https://sound-effects.casper.tw/audio/roar-cartoon-dragon.f5577e00.mp3 |
| SFX_Enemy_ArmorBreak.mp3 | SFX_Enemy_ArmorBreak | magic-crystal-shatter（魔法水晶碎裂聲） | https://sound-effects.casper.tw/audio/magic-crystal-shatter.8c2f01b4.mp3 |
| SFX_Enemy_Death.mp3 | SFX_Enemy_Death | comic-puff-boom-small（卡通小爆響） | https://sound-effects.casper.tw/audio/comic-puff-boom-small.c5c3f4d0.mp3 |
| SFX_Enemy_Hurt.mp3 | SFX_Enemy_Hurt | impact-punch-chinshot（尖銳脆響） | https://sound-effects.casper.tw/audio/impact-punch-chinshot.238f3de3.mp3 |
| SFX_Enemy_Wet.mp3 | SFX_Enemy_Wet | water-dive-surge（跳水入水聲） | https://sound-effects.casper.tw/audio/water-dive-surge.af596bc4.mp3 |
| SFX_Parry_Perfect.mp3 | SFX_Parry_Perfect | sword-perfect-parry-clang（完美格擋鏗鏘聲） | https://sound-effects.casper.tw/audio/sword-perfect-parry-clang.803ac150.mp3 |
| SFX_Player_AttackLight.mp3 | SFX_Player_AttackLight | whoosh-rapier-flick（刺劍輕揮聲） | https://sound-effects.casper.tw/audio/whoosh-rapier-flick.2450509c.mp3 |
| SFX_Player_AttackHeavy.mp3 | SFX_Player_AttackHeavy | whoosh-arcade-slash（電玩斬擊聲） | https://sound-effects.casper.tw/audio/whoosh-arcade-slash.0c252e15.mp3 |
| SFX_Player_AttackAir.mp3 | SFX_Player_AttackAir | whoosh-sickle-flick（鐮刀甩過聲） | https://sound-effects.casper.tw/audio/whoosh-sickle-flick.e47d9b52.mp3 |
| SFX_Player_Block.mp3 | SFX_Player_Block | sword-wood-shield-hit（刀砍木盾聲） | https://sound-effects.casper.tw/audio/sword-wood-shield-hit.1fccbc50.mp3 |
| SFX_Player_Defeated.mp3 | SFX_Player_Defeated | impact-thud-bodyfall（人體倒地聲） | https://sound-effects.casper.tw/audio/impact-thud-bodyfall.4e3a6bb0.mp3 |
| SFX_Player_Dodge.mp3 | SFX_Player_Dodge | whoosh-chiptune-dash（八位元衝刺） | https://sound-effects.casper.tw/audio/whoosh-chiptune-dash.b927aaac.mp3 |
| SFX_Player_HealComplete.mp3 | SFX_Player_HealComplete | magic-heal-bloom（治癒花開） | https://sound-effects.casper.tw/audio/magic-heal-bloom.6abdfe9e.mp3 |
| SFX_Player_HealInterrupted.mp3 | SFX_Player_HealInterrupted | ui-error-blip-low（低沉錯誤提示音） | https://sound-effects.casper.tw/audio/ui-error-blip-low.129866f5.mp3 |
| SFX_Player_Hurt.mp3 | SFX_Player_Hurt | impact-punch-light（輕快刺拳） | https://sound-effects.casper.tw/audio/impact-punch-light.85b77225.mp3 |
| SFX_Player_Jump.mp3 | SFX_Player_Jump、SFX_Explore_Jump | jump-square-wave-bloop（方波跳躍聲） | https://sound-effects.casper.tw/audio/jump-square-wave-bloop.8a9db656.mp3 |

### 第二批：UI 與 3D 探索音效（2026-12-07 下載）

探索跳躍（SFX_Explore_Jump）沿用第一批的 SFX_Player_Jump.mp3，不另存檔案。

| 專案檔名（`Assets/Art/Audio/SFX/`） | 使用的 SoundCue（`Assets/Data/Audio/`） | 原始檔名（網站上的名稱） | 下載網址 |
|---|---|---|---|
| SFX_UI_Click.mp3 | SFX_UI_Click | ui-click-electronic（電子按鍵聲） | https://sound-effects.casper.tw/audio/ui-click-electronic.1d9eb5ef.mp3 |
| SFX_UI_Hover.mp3 | SFX_UI_Hover | fantasy-marker-crisp（清脆標記音） | https://sound-effects.casper.tw/audio/fantasy-marker-crisp.b432368e.mp3 |
| SFX_Explore_Footstep.mp3 | SFX_Explore_Footstep | step-dress-hall（皮鞋走廊腳步聲） | https://sound-effects.casper.tw/audio/step-dress-hall.eb8f77f4.mp3 |
| SFX_Explore_Land.mp3 | SFX_Explore_Land | react-heartbeat-chest-knock（單次心跳） | https://sound-effects.casper.tw/audio/react-heartbeat-chest-knock.916b70bb.mp3 |
| SFX_Explore_Pickup.mp3 | SFX_Explore_Pickup | arcade-coin-sparkle（硬幣閃亮聲） | https://sound-effects.casper.tw/audio/arcade-coin-sparkle.5af6c262.mp3 |
| SFX_Explore_Refill.mp3 | SFX_Explore_Refill | sleigh-bells-wood-rattle（木板撞鈴） | https://sound-effects.casper.tw/audio/sleigh-bells-wood-rattle.fda53371.mp3 |
| SFX_Explore_Throw.mp3 | SFX_Explore_Throw | whoosh-golf-club（高爾夫揮桿弧線） | https://sound-effects.casper.tw/audio/whoosh-golf-club.049db12b.mp3 |
| SFX_Explore_ThrowImpact.mp3 | SFX_Explore_ThrowImpact | cartoon-bat-swat-boing（卡通球棒打擊聲） | https://sound-effects.casper.tw/audio/cartoon-bat-swat-boing.db191e4c.mp3 |
| SFX_Explore_Portal.mp3 | SFX_Explore_Portal | fantasy-teleport-flash（閃光傳送） | https://sound-effects.casper.tw/audio/fantasy-teleport-flash.262f4e48.mp3 |

## 來源二：earshot 本地生成（公有領域錄音合成）

- 工具：earshot CLI（`earshot make --spec`），本地運算生成，由公有領域（Public Domain）錄音模型重新生成新版本。
- 授權摘要：可免費使用於個人與商業專案，無須強制標示出處。
- 匯入設定：Force To Mono、Decompress On Load。

### 第三批：困難模式戰鬥警示、獎賞與補給點耗盡音效（2026-12-30 生成）

| 專案檔名（`Assets/Art/Audio/SFX/`） | 使用的 SoundCue（`Assets/Data/Audio/`） | earshot 設計 ID | 用途 |
|---|---|---|---|
| SFX_Hard_ComboTelegraph.wav | SFX_Hard_ComboTelegraph | `shine/blade` | 近戰二段變招／墊步反制、精英回馬槍／狂暴斬、Boss 延遲二連拍警示 |
| SFX_Hard_RangedBurst.wav | SFX_Hard_RangedBurst | `switch/small`（2 連擊） | 遠程小怪兩連發節奏彈／後跳射擊／掩護射擊警示 |
| SFX_Hard_ShieldBash.wav | SFX_Hard_ShieldBash | `shield/block` | 精英舉盾反擊金屬震響 |
| SFX_Hard_DoubleDash.wav | SFX_Hard_DoubleDash | `warning/knock` | 精英半血折返二段紅光衝刺警示 |
| SFX_Hard_BossComboRed.wav | SFX_Hard_BossComboRed | `gong/hit` | 汽水怪 Boss 紅光衝撞接氣泡爆裂連攜警報 |
| SFX_Hard_BossOverpressure.wav | SFX_Hard_BossOverpressure | `steam_engine/chuff` | 汽水怪 Boss 殘血 25% 過壓蒸氣短咆哮 |
| SFX_Hard_WetExtended.wav | SFX_Hard_WetExtended | `splash/plunge` | 困難模式完美格擋／反彈噴吐命中延長淋濕獎賞 |
| SFX_Explore_RefillDepleted.wav | SFX_Explore_RefillDepleted | `error/knock` | 困難模式互動已耗盡補給點提示 |
