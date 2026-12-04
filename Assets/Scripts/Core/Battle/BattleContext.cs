using System.Collections.Generic;

namespace EdenFall.Core
{
    /// <summary>開戰型態（docs/01_WORLD_AND_FLOW.md §5.1）。</summary>
    public enum EncounterType
    {
        /// <summary>正面接觸：雙方無減益。</summary>
        Normal,
        /// <summary>投擲命中：第 1 隻敵人帶先制暈眩。</summary>
        PlayerFirstStrike,
        /// <summary>敵人先碰到玩家（背襲或衝刺）：玩家帶開場硬直。</summary>
        EnemyAmbush,
    }

    /// <summary>戰鬥結算型態。</summary>
    public enum BattleOutcome
    {
        /// <summary>勝利。</summary>
        Victory,
        /// <summary>撤退。</summary>
        Retreat,
        /// <summary>敗北。</summary>
        Defeat,
    }

    /// <summary>
    /// 遇敵載體：由 3D 端組裝，經 <see cref="BattleEvents"/> 傳給 2D 端；戰鬥期間由 <see cref="BattleSession"/> 持有。
    /// </summary>
    public sealed class BattleContext
    {
        private readonly List<EnemyData> _enemies = new List<EnemyData>();

        /// <summary>敵群（上限 <see cref="BattleEncounterProfile.MaxEnemies"/>）。</summary>
        public IReadOnlyList<EnemyData> Enemies => _enemies;
        /// <summary>來源編隊設定（掉落表）；Debug 直啟可為 null。</summary>
        public BattleEncounterProfile Profile { get; private set; }
        /// <summary>戰前快照（敗北還原用）；Debug 直啟可為 null。</summary>
        public PreBattleSnapshot Snapshot { get; set; }

        /// <summary>套用編隊：複製敵群（最多 3 隻、略過空項）並記住掉落表。</summary>
        public BattleContext WithProfile(BattleEncounterProfile profile)
        {
            Profile = profile;
            _enemies.Clear();
            if (profile == null) return this;
            foreach (EnemyData enemy in profile.Enemies)
            {
                if (enemy == null) continue;
                if (_enemies.Count >= BattleEncounterProfile.MaxEnemies) break;
                _enemies.Add(enemy);
            }
            return this;
        }

        /// <summary>開戰型態。</summary>
        public EncounterType EncounterType { get; set; } = EncounterType.Normal;
        /// <summary>不可撤退（強制戰）。</summary>
        public bool IsForced { get; set; }
        /// <summary>是否為最終戰（勝利後進 Ending，不寫存檔）。</summary>
        public bool IsFinalBattle { get; set; }
        /// <summary>勝利後要設定的 StoryFlags 鍵；空字串代表不設定。</summary>
        public string VictoryStoryFlag { get; set; } = string.Empty;
        /// <summary>目標 2D 戰鬥場景名（例：Battle_Test）。</summary>
        public string BattleSceneName { get; set; } = string.Empty;
        /// <summary>觸發戰鬥的 3D 實體 PersistentId；劇情戰可為空。</summary>
        public string LinkedPersistentId { get; set; } = string.Empty;
        /// <summary>敗北還原安全點的 SpawnPoint ID（強制戰必填）。</summary>
        public string DefeatSafeSpawnPointId { get; set; } = string.Empty;
    }
}
