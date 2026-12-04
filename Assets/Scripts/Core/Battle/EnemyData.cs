using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>敵人階級（決定破甲與暈眩規則，docs/02 §4.2）。</summary>
    public enum EnemyTier
    {
        /// <summary>普通小怪：正反面蓄力皆可破甲＋暈眩。</summary>
        Normal,
        /// <summary>精英（含反叛幫組長）：正面舉盾擋蓄力，繞背才破甲。</summary>
        Elite,
        /// <summary>Boss：免疫破甲與暈眩。</summary>
        Boss,
    }

    /// <summary>
    /// 敵人數值（docs/02 §4.3 為唯一資料來源；調平衡改此資產，不改程式）。
    /// </summary>
    [CreateAssetMenu(fileName = "Enemy_", menuName = "EdenFall/Enemy Data")]
    public sealed class EnemyData : ScriptableObject
    {
        [SerializeField, Tooltip("顯示名稱。")]
        private string displayName = string.Empty;

        [SerializeField, Tooltip("最大 HP。")]
        private int maxHp = 45;

        [SerializeField, Tooltip("基礎攻擊力。")]
        private int attack = 12;

        [SerializeField, Tooltip("基礎防禦力。")]
        private int defense = 2;

        [SerializeField, Tooltip("階級（破甲與暈眩規則）。")]
        private EnemyTier tier = EnemyTier.Normal;

        [SerializeField, Tooltip("汽水系（受淋濕影響，Phase 3）。")]
        private bool isSoda;

        [SerializeField, Tooltip("蓄力重擊破甲後的暈眩秒數（普通 2.0、精英 1.0）。")]
        private float breakStunDuration = 2f;

        [SerializeField, Tooltip("3D 投擲命中先制開戰時，第 1 隻敵人的暈眩秒數。")]
        private float preemptiveStunDuration = 3f;

        [SerializeField, Tooltip("被玩家攻擊或彈反時的擊退距離（公尺）。")]
        private float knockbackDistance = 1f;

        [SerializeField, Tooltip("2D 戰場生成用的 Prefab（Root 掛 Combat 敵人腳本）。")]
        private GameObject battlePrefab;

        /// <summary>顯示名稱；未設定時回傳資產名。</summary>
        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
        /// <summary>最大 HP。</summary>
        public int MaxHp => maxHp;
        /// <summary>基礎攻擊力。</summary>
        public int Attack => attack;
        /// <summary>基礎防禦力。</summary>
        public int Defense => defense;
        /// <summary>階級。</summary>
        public EnemyTier Tier => tier;
        /// <summary>是否汽水系。</summary>
        public bool IsSoda => isSoda;
        /// <summary>破甲暈眩秒數。</summary>
        public float BreakStunDuration => breakStunDuration;
        /// <summary>先制暈眩秒數。</summary>
        public float PreemptiveStunDuration => preemptiveStunDuration;
        /// <summary>擊退距離。</summary>
        public float KnockbackDistance => knockbackDistance;
        /// <summary>2D 戰場 Prefab。</summary>
        public GameObject BattlePrefab => battlePrefab;
    }
}
