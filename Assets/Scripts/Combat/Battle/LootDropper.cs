using EdenFall.Core;

namespace EdenFall.Combat
{
    /// <summary>
    /// 勝利掉落：依 <see cref="BattleEncounterProfile.PotionDrop"/> 固定發放補品（不用亂數），
    /// 超過上限的部分不發放，並以 <see cref="BattleEvents.LootGranted"/> 通知 UI 提示「補品已滿」。
    /// 撤退、敗北、強制中止都不會呼叫。
    /// </summary>
    public static class LootDropper
    {
        /// <summary>發放掉落；回傳實際發放數。</summary>
        public static int Grant(BattleEncounterProfile profile)
        {
            if (profile == null || profile.PotionDrop <= 0) return 0;
            if (!CoreServices.TryGet(out InventoryManager inventory)) return 0;
            int granted = inventory.AddPotions(profile.PotionDrop);
            BattleEvents.RaiseLootGranted(granted, profile.PotionDrop - granted);
            return granted;
        }
    }
}
