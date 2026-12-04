using UnityEngine;
using UnityEngine.SceneManagement;

namespace EdenFall.Core
{
    /// <summary>
    /// 每個探索場景一份（掛在場景根物件）：顯示名稱、BGM、對應戰場、鏡頭邊界。
    /// 有此元件的場景即視為探索場景。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SceneInfo : MonoBehaviour
    {
        [SerializeField, Tooltip("讀檔卡片與 UI 顯示的區域名稱。")]
        private string sceneDisplayName = string.Empty;

        [SerializeField, Tooltip("進入此場景時播放的 BGM；留空則維持目前 BGM。")]
        private AudioClip bgm;

        [SerializeField, Tooltip("此區域遇敵時使用的 2D 戰鬥場景名（例：Battle_Wild）。")]
        private string battleSceneName = string.Empty;

        [SerializeField, Tooltip("探索鏡頭的局部邊界 Collider（可空）。")]
        private Collider cameraBounds;

        /// <summary>顯示名稱；未設定時回傳場景檔名。</summary>
        public string SceneDisplayName => string.IsNullOrEmpty(sceneDisplayName) ? gameObject.scene.name : sceneDisplayName;
        /// <summary>場景 BGM。</summary>
        public AudioClip Bgm => bgm;
        /// <summary>對應 2D 戰鬥場景名。</summary>
        public string BattleSceneName => battleSceneName;
        /// <summary>鏡頭邊界 Collider。</summary>
        public Collider CameraBounds => cameraBounds;

        /// <summary>在指定場景的根物件中尋找 SceneInfo；沒有時回傳 null。</summary>
        public static SceneInfo FindIn(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                SceneInfo info = root.GetComponentInChildren<SceneInfo>(true);
                if (info != null) return info;
            }
            return null;
        }
    }
}
