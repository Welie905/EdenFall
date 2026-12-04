namespace EdenFall.Core
{
    /// <summary>飲用補品的判定結果。</summary>
    public enum PotionUseResult
    {
        /// <summary>可以（或已）飲用。</summary>
        Ok,
        /// <summary>HP 已滿。</summary>
        HpFull,
        /// <summary>沒有補品。</summary>
        NoPotion,
        /// <summary>系統未就緒。</summary>
        Unavailable,
    }

    /// <summary>補品規則（純函式）：HP 已滿或補品為 0 時不可使用。</summary>
    public static class PotionRules
    {
        /// <summary>判斷可否飲用。</summary>
        public static PotionUseResult Check(int hp, int maxHp, int potions)
        {
            if (potions <= 0) return PotionUseResult.NoPotion;
            if (hp >= maxHp) return PotionUseResult.HpFull;
            return PotionUseResult.Ok;
        }
    }
}
