using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EdenFall.Core
{
    /// <summary>
    /// 初始化總管（Bootstrap 常駐）：
    /// 1) <c>[BeforeSceneLoad]</c> 偵測 Editor 直啟非 Bootstrap 場景時，同步 Additive 載入 Bootstrap；
    /// 2) 收集 Bootstrap 內所有 <see cref="IResettableSystem"/>，統一執行 Session 重置／讀檔套用／存檔擷取；
    /// 3) 初始化完成後呼叫 <see cref="CoreServices.MarkReady"/> 並交給 SceneFlowController 決定初始流程。
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class GameBootstrap : MonoBehaviour
    {
        /// <summary>常駐場景名（Build Index 0）。</summary>
        public const string BootstrapSceneName = "Bootstrap";

        private static string s_startupSceneName = BootstrapSceneName;

        private readonly List<IResettableSystem> _systems = new List<IResettableSystem>();

        /// <summary>按下 Play 時（或冷啟動時）的起始場景名。</summary>
        public static string StartupSceneName => s_startupSceneName;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_startupSceneName = BootstrapSceneName;
        }

        /// <summary>
        /// 任意場景直啟防呆（僅 Editor；發行版第一個場景固定是 Bootstrap）。
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void EnsureBootstrapLoaded()
        {
#if UNITY_EDITOR
            string startup = null;
            bool bootstrapLoaded = false;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene.name == BootstrapSceneName) bootstrapLoaded = true;
                else if (startup == null) startup = scene.name;
            }

            // 若 Bootstrap 是 ActiveScene 或只開了 Bootstrap，視為冷啟動。
            Scene active = SceneManager.GetActiveScene();
            if (active.name == BootstrapSceneName || startup == null)
            {
                s_startupSceneName = BootstrapSceneName;
            }
            else
            {
                s_startupSceneName = active.name;
            }

            if (bootstrapLoaded) return;
            if (!Application.CanStreamedLevelBeLoaded(BootstrapSceneName))
            {
                Debug.LogError("[GameBootstrap] Build Settings 找不到 Bootstrap 場景，無法直啟。");
                return;
            }
            SceneManager.LoadScene(BootstrapSceneName, LoadSceneMode.Additive);
#endif
        }

        private void Awake()
        {
            CoreServices.Register(this);
            CollectSystems();
        }

        private void Start()
        {
            // 此時 Bootstrap 內所有服務都已在 Awake 註冊完成。
            ResetSession();
            CoreServices.MarkReady();
            CoreServices.Get<SceneFlowController>().BeginStartup(s_startupSceneName);
        }

        private void OnDestroy()
        {
            CoreServices.Unregister(this);
        }

        /// <summary>開始新遊戲：所有常駐系統恢復初始值。</summary>
        public void ResetSession()
        {
            foreach (IResettableSystem system in _systems) system.ResetSession();
        }

        /// <summary>讀檔取代：所有常駐系統套用存檔。</summary>
        public void ApplySaveData(SaveData data)
        {
            foreach (IResettableSystem system in _systems) system.ApplySaveData(data);
        }

        /// <summary>存檔：所有常駐系統把自身欄位寫入 <paramref name="data"/>。</summary>
        public void CaptureSaveData(SaveData data)
        {
            foreach (IResettableSystem system in _systems) system.CaptureSaveData(data);
        }

        private void CollectSystems()
        {
            _systems.Clear();
            foreach (GameObject root in gameObject.scene.GetRootGameObjects())
            {
                _systems.AddRange(root.GetComponentsInChildren<IResettableSystem>(true));
            }
        }
    }
}
