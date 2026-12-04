using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>
    /// 戰前快照（純記憶體，不落盤）：開戰瞬間建立，敗北時依此還原玩家與該組 3D 敵人（docs/01 §5.2）。
    /// 投擲開戰時該顆投擲物已扣除，不納入返還。
    /// </summary>
    public sealed class PreBattleSnapshot
    {
        /// <summary>3D 玩家位置。</summary>
        public Vector3 PlayerPosition { get; set; }
        /// <summary>3D 玩家朝向（度）。</summary>
        public float PlayerYaw { get; set; }
        /// <summary>戰前 HP。</summary>
        public int PlayerHp { get; set; }
        /// <summary>戰前補品數。</summary>
        public int Potions { get; set; }
        /// <summary>戰前投擲物數。</summary>
        public int Throwables { get; set; }
        /// <summary>觸發戰鬥的 3D 敵人 PersistentId（劇情戰為空）。</summary>
        public string EnemyPersistentId { get; set; } = string.Empty;
        /// <summary>3D 敵人戰前位置。</summary>
        public Vector3 EnemyPosition { get; set; }
        /// <summary>3D 敵人戰前朝向（度）。</summary>
        public float EnemyYaw { get; set; }

        /// <summary>從 Core 單例擷取玩家部分（位置、HP、補品、投擲物）。</summary>
        public static PreBattleSnapshot CapturePlayer()
        {
            var snapshot = new PreBattleSnapshot();
            if (CoreServices.TryGet(out IPlayerAvatar avatar))
            {
                snapshot.PlayerPosition = avatar.Position;
                snapshot.PlayerYaw = avatar.Yaw;
            }
            if (CoreServices.TryGet(out PlayerStats stats)) snapshot.PlayerHp = stats.Hp;
            if (CoreServices.TryGet(out InventoryManager inventory))
            {
                snapshot.Potions = inventory.Potions;
                snapshot.Throwables = inventory.Throwables;
            }
            return snapshot;
        }

        /// <summary>把 HP、補品、投擲物還原到 Core 單例（位置由 Exploration 端處理）。</summary>
        public void RestoreResources()
        {
            if (CoreServices.TryGet(out PlayerStats stats)) stats.SetHp(PlayerHp);
            if (CoreServices.TryGet(out InventoryManager inventory))
            {
                inventory.SetPotions(Potions);
                inventory.SetThrowables(Throwables);
            }
        }
    }
}
