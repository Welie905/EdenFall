using System;
using System.Collections.Generic;
using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>
    /// 存檔資料（欄位唯一定義處見 docs/00_ARCHITECTURE.md §6.1.1）。只存「事實」，不存可推導數值。
    /// </summary>
    [Serializable]
    public class SaveData
    {
        /// <summary>目前程式支援的存檔格式版本。改欄位意義時遞增並補遷移。</summary>
        public const int CurrentVersion = 1;

        /// <summary>存檔格式版本，從 1 起。</summary>
        public int saveVersion = CurrentVersion;
        /// <summary>單調遞增序號，用來判定雙槽中較新者（禁用系統時間比對）。</summary>
        public int saveRevision;
        /// <summary>人類可讀存檔時間，僅供卡片顯示。</summary>
        public string displayTimestamp = string.Empty;
        /// <summary>場景檔名。</summary>
        public string sceneName = string.Empty;
        /// <summary>卡片顯示用場景名稱（取自 SceneInfo）。</summary>
        public string sceneDisplayName = string.Empty;
        /// <summary>自動存檔用：讀檔時對齊此 SpawnPoint；空字串代表改用座標。</summary>
        public string spawnPointId = string.Empty;
        /// <summary>手動存檔用：玩家位置。</summary>
        public Vector3 playerPosition;
        /// <summary>手動存檔用：玩家 Y 軸朝向（度）。</summary>
        public float playerYaw;
        /// <summary>目前 HP。</summary>
        public int playerHp;
        /// <summary>補品數。</summary>
        public int potionCount;
        /// <summary>投擲物數。</summary>
        public int throwableCount;
        /// <summary>關鍵道具 ID（例如 VisaApplication、ExitVisa）。</summary>
        public List<string> keyItems = new List<string>();
        /// <summary>已成立的劇情旗標。</summary>
        public List<string> storyFlags = new List<string>();
        /// <summary>WorldStateRegistry 已登記的 PersistentId。</summary>
        public List<string> worldStateIds = new List<string>();
        /// <summary>累計遊玩秒數。</summary>
        public float playTimeSeconds;
        /// <summary>遊戲難度（0 = 一般、1 = 困難；舊存檔無此欄位時預設為 0 一般）。</summary>
        public int difficulty;

        /// <summary>讀檔時是否應對齊出生點（否則使用座標與朝向）。</summary>
        public bool UsesSpawnPoint => !string.IsNullOrEmpty(spawnPointId);
    }

    /// <summary>存檔槽位：手動 1 格、自動 1 格。</summary>
    public enum SaveSlot
    {
        /// <summary>手動存檔（探索暫停選單觸發）。</summary>
        Manual,
        /// <summary>自動存檔（正向抵達指定 Portal 觸發）。</summary>
        Auto,
    }

    /// <summary>讀取槽位的結果代碼。</summary>
    public enum SaveReadStatus
    {
        /// <summary>讀取成功。</summary>
        Ok,
        /// <summary>槽位沒有檔案。</summary>
        Missing,
        /// <summary>檔案損毀（無法解析）。</summary>
        Corrupt,
        /// <summary>版本不相容。</summary>
        IncompatibleVersion,
    }

    /// <summary>讀取槽位的結果：狀態碼與（成功時的）資料。</summary>
    public readonly struct SaveReadResult
    {
        /// <summary>結果代碼。</summary>
        public readonly SaveReadStatus Status;
        /// <summary>成功時的資料，其餘情況為 null。</summary>
        public readonly SaveData Data;

        /// <summary>建立結果。</summary>
        public SaveReadResult(SaveReadStatus status, SaveData data)
        {
            Status = status;
            Data = data;
        }

        /// <summary>是否讀取成功。</summary>
        public bool IsOk => Status == SaveReadStatus.Ok;
    }
}
