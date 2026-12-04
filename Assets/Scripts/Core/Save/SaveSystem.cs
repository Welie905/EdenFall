using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EdenFall.Core
{
    /// <summary>
    /// 雙槽存檔服務（Bootstrap 常駐）：組裝 <see cref="SaveData"/>、配發 saveRevision、寫入
    /// <c>Application.persistentDataPath</c>。檔案細節委派給 <see cref="SaveFileStore"/>。
    /// </summary>
    public sealed class SaveSystem : MonoBehaviour
    {
        [SerializeField, Tooltip("卡片顯示用的時間格式。")]
        private string timestampFormat = "yyyy/MM/dd HH:mm";

        private SaveFileStore _store;

        /// <summary>寫入成功後觸發（槽位）。</summary>
        public event Action<SaveSlot> Saved;

        private void Awake()
        {
            _store = new SaveFileStore(Application.persistentDataPath);
            CoreServices.Register(this);
        }

        private void OnDestroy()
        {
            CoreServices.Unregister(this);
        }

        /// <summary>槽位是否有檔案（不論能否讀取）。</summary>
        public bool Exists(SaveSlot slot) => _store.Exists(slot);

        /// <summary>任一槽位有檔案（標題「繼續」「讀取」按鈕可用性）。</summary>
        public bool AnyExists() => _store.AnyExists();

        /// <summary>讀取並驗證指定槽位（卡片顯示與指定讀檔用）。</summary>
        public SaveReadResult Read(SaveSlot slot) => _store.Read(slot);

        /// <summary>取得 saveRevision 較高的有效存檔（「繼續遊戲」用）。</summary>
        public bool TryGetLatest(out SaveSlot slot, out SaveData data) => _store.TryGetLatest(out slot, out data);

        /// <summary>
        /// 手動存檔：只有探索暫停時可行，記錄玩家當下位置與朝向。成功回傳 true。
        /// </summary>
        public bool TrySaveManual()
        {
            if (!CoreServices.TryGet(out GameStateManager state) || !state.CanManualSave)
            {
                Debug.LogWarning("[SaveSystem] 目前狀態不允許手動存檔。");
                return false;
            }
            if (!CoreServices.TryGet(out IPlayerAvatar avatar))
            {
                Debug.LogError("[SaveSystem] 找不到玩家，無法手動存檔。");
                return false;
            }

            SaveData data = BuildData(SceneManager.GetActiveScene());
            data.spawnPointId = string.Empty;
            data.playerPosition = avatar.Position;
            data.playerYaw = avatar.Yaw;
            return Write(SaveSlot.Manual, data);
        }

        /// <summary>
        /// 自動存檔：正向抵達指定 Portal 時由 SceneFlowController 呼叫，記錄場景與出生點 ID。
        /// </summary>
        public bool TrySaveAuto(Scene scene, string spawnPointId)
        {
            if (string.IsNullOrEmpty(spawnPointId))
            {
                Debug.LogError("[SaveSystem] 自動存檔需要 SpawnPoint ID。");
                return false;
            }
            SaveData data = BuildData(scene);
            data.spawnPointId = spawnPointId;
            return Write(SaveSlot.Auto, data);
        }

        private SaveData BuildData(Scene scene)
        {
            var data = new SaveData();
            if (CoreServices.TryGet(out GameBootstrap bootstrap)) bootstrap.CaptureSaveData(data);

            SceneInfo info = SceneInfo.FindIn(scene);
            data.sceneName = scene.name;
            data.sceneDisplayName = info != null ? info.SceneDisplayName : scene.name;
            data.displayTimestamp = DateTime.Now.ToString(timestampFormat, CultureInfo.InvariantCulture);
            return data;
        }

        private bool Write(SaveSlot slot, SaveData data)
        {
            try
            {
                data.saveVersion = SaveData.CurrentVersion;
                data.saveRevision = _store.GetNextRevision();
                _store.Write(slot, data);
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveSystem] 寫入 {slot} 槽失敗：{e.Message}");
                return false;
            }
            Saved?.Invoke(slot);
            return true;
        }
    }
}
