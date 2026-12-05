using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>陣營：Hitbox 只打不同陣營的 Hurtbox。</summary>
    public enum CombatTeam
    {
        /// <summary>玩家。</summary>
        Player,
        /// <summary>敵人。</summary>
        Enemy,
    }

    /// <summary>一次攻擊判定的資料（由攻擊方在判定開始時組裝）。</summary>
    public readonly struct AttackInfo
    {
        /// <summary>攻擊方。</summary>
        public ICombatant Source { get; }
        /// <summary>攻擊方攻擊力（含裝備）。</summary>
        public int Attack { get; }
        /// <summary>是否為蓄力重擊（玩家）。</summary>
        public bool Heavy { get; }
        /// <summary>是否為紅光（不可格擋）攻擊。</summary>
        public bool Unblockable { get; }

        /// <summary>建立攻擊資料。</summary>
        public AttackInfo(ICombatant source, int attack, bool heavy, bool unblockable)
        {
            Source = source;
            Attack = attack;
            Heavy = heavy;
            Unblockable = unblockable;
        }
    }

    /// <summary>可被 Hitbox 命中的戰鬥單位（Combat 模組內部契約）。</summary>
    public interface ICombatant
    {
        /// <summary>陣營。</summary>
        CombatTeam Team { get; }
        /// <summary>是否存活。</summary>
        bool IsAlive { get; }
        /// <summary>面朝方向（+1 右、-1 左）。</summary>
        int Facing { get; }
        /// <summary>Root Transform（位置判定用）。</summary>
        Transform Root { get; }
        /// <summary>被攻擊命中；回傳 false 代表這次攻擊無效（閃避穿身、已死亡），投射物可繼續飛行。</summary>
        bool ReceiveAttack(in AttackInfo info);
        /// <summary>自己的攻擊被對方完美格擋：震退並進短硬直。</summary>
        void OnParried(ICombatant parrier);
    }
}
