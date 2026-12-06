namespace EdenFall.Core
{
    /// <summary>
    /// Boss 階段的 Core 端鏡像（供 HUD 使用；Combat 的 BossPhase 不能被 UI 引用，docs/00 §2）。
    /// </summary>
    public enum BossHudPhase
    {
        /// <summary>不是 Boss，或尚未回報階段。</summary>
        None,
        /// <summary>第一階段。</summary>
        One,
        /// <summary>轉階段咆哮（演出）。</summary>
        Roar,
        /// <summary>第二階段。</summary>
        Two,
    }

    /// <summary>
    /// 敵方 HUD 狀態快照（純資料，經 <see cref="BattleEvents.EnemyStatusChanged"/> 由 Combat 發布給 UI；docs/00 §2.1 第 2 點）。
    /// 在敵人生成、受傷、破甲、淋濕開始／重置／變乾、死亡時各發布一次；淋濕倒數由接收端以 <c>Time.deltaTime</c> 自行遞減。
    /// </summary>
    public readonly struct EnemyHudStatus
    {
        /// <summary>建立快照。</summary>
        public EnemyHudStatus(int enemyId, string displayName, EnemyTier tier, int hp, int maxHp, bool armorBroken, bool isWet, float wetRemaining, int effectiveDefense = -1)
        {
            EnemyId = enemyId;
            DisplayName = displayName ?? string.Empty;
            Tier = tier;
            Hp = hp;
            MaxHp = maxHp;
            ArmorBroken = armorBroken;
            IsWet = isWet;
            WetRemaining = isWet ? wetRemaining : 0f;
            EffectiveDefense = effectiveDefense;
        }

        /// <summary>本次執行期內唯一的敵人編號（區分同場多隻敵人）。</summary>
        public int EnemyId { get; }
        /// <summary>顯示名稱。</summary>
        public string DisplayName { get; }
        /// <summary>敵人階級。</summary>
        public EnemyTier Tier { get; }
        /// <summary>目前 HP。</summary>
        public int Hp { get; }
        /// <summary>最大 HP。</summary>
        public int MaxHp { get; }
        /// <summary>是否已永久破甲。</summary>
        public bool ArmorBroken { get; }
        /// <summary>是否淋濕中。</summary>
        public bool IsWet { get; }
        /// <summary>發布當下的淋濕剩餘秒數（乾燥為 0）。</summary>
        public float WetRemaining { get; }
        /// <summary>發布當下的有效護甲（已套用破甲與淋濕；-1 = 未提供）。Debug 面板使用。</summary>
        public int EffectiveDefense { get; }
        /// <summary>是否存活。</summary>
        public bool IsAlive => Hp > 0;
        /// <summary>是否為 Boss。</summary>
        public bool IsBoss => Tier == EnemyTier.Boss;
    }
}
