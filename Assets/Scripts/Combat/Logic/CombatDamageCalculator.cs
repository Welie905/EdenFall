using System;
using EdenFall.Core;

namespace EdenFall.Combat
{
    /// <summary>玩家防禦結果（敵人打玩家時用）。</summary>
    public enum GuardResult
    {
        /// <summary>未格擋。</summary>
        None,
        /// <summary>普通格擋（乘減傷倍率）。</summary>
        NormalBlock,
        /// <summary>完美格擋（0 傷害）。</summary>
        PerfectBlock,
    }

    /// <summary>蓄力重擊命中敵人時的破甲判定結果。</summary>
    public readonly struct HeavyHitResolution
    {
        /// <summary>是否永久破甲。</summary>
        public bool BreaksArmor { get; }
        /// <summary>暈眩秒數（0 代表不暈眩）。</summary>
        public float StunDuration { get; }
        /// <summary>是否被精英正面舉盾擋下（不破甲、不暈眩，依正面 Def 計傷）。</summary>
        public bool BlockedByShield { get; }

        /// <summary>建立判定結果。</summary>
        public HeavyHitResolution(bool breaksArmor, float stunDuration, bool blockedByShield)
        {
            BreaksArmor = breaksArmor;
            StunDuration = stunDuration;
            BlockedByShield = blockedByShield;
        }
    }

    /// <summary>
    /// 傷害公式、護甲削減、破甲與繞背判定（純 C#，供 EditMode 測試；規格見 docs/02 §4）。
    /// 所有結果一律為整數；「四捨五入」採 0.5 進位（不是銀行家捨入）。
    /// </summary>
    public static class CombatDamageCalculator
    {
        /// <summary>蓄力重擊倍率。</summary>
        public const int HeavyMultiplier = 2;

        /// <summary>淋濕時的護甲倍率。</summary>
        public const float WetDefenseMultiplier = 0.5f;

        /// <summary>0.5 進位的四捨五入（只用於非負數）。</summary>
        public static int RoundHalfUp(float value)
        {
            return (int)Math.Floor(value + 0.5f);
        }

        /// <summary>有效護甲：破甲為 0；淋濕為 Def × 0.5（四捨五入）；否則為基礎 Def。</summary>
        public static int EffectiveDefense(int baseDefense, bool armorBroken, bool wet)
        {
            if (armorBroken) return 0;
            int def = Math.Max(0, baseDefense);
            return wet ? RoundHalfUp(def * WetDefenseMultiplier) : def;
        }

        /// <summary>基礎傷害：<c>Max(1, Atk - EffectiveDef)</c>。</summary>
        public static int BaseDamage(int attack, int effectiveDefense)
        {
            return Math.Max(1, attack - effectiveDefense);
        }

        /// <summary>玩家打敵人：一般 = 基礎傷害；蓄力重擊 = 基礎傷害 × 2（先扣護甲再乘倍率）。</summary>
        public static int PlayerAttackDamage(int playerAttack, int enemyEffectiveDefense, bool heavy)
        {
            int damage = BaseDamage(playerAttack, enemyEffectiveDefense);
            return heavy ? damage * HeavyMultiplier : damage;
        }

        /// <summary>
        /// 敵人招式的攻擊力：<c>round(Atk × 招式倍率)</c>（四捨五入、不小於 0；docs/02 §4.3）。
        /// 結果再交給 <see cref="EnemyAttackDamage"/> 扣玩家護甲。
        /// </summary>
        public static int MoveAttack(int baseAttack, float multiplier)
        {
            return Math.Max(0, RoundHalfUp(Math.Max(0, baseAttack) * Math.Max(0f, multiplier)));
        }

        /// <summary>
        /// 含難度倍率的敵人招式攻擊力：<c>round(Atk × 招式倍率 × 難度攻擊倍率)</c>。
        /// 一般模式倍率為 1.0，結果與 <see cref="MoveAttack(int, float)"/> 完全相同；困難模式為 1.3。
        /// </summary>
        public static int MoveAttack(int baseAttack, float multiplier, GameDifficulty difficulty)
        {
            return MoveAttack(baseAttack, multiplier * DifficultyRules.EnemyAttackMultiplier(difficulty));
        }

        /// <summary>
        /// 敵人打玩家：同一條公式；普通格擋先扣護甲再乘倍率、四捨五入且至少 1；完美格擋 0。
        /// </summary>
        public static int EnemyAttackDamage(int enemyAttack, int playerDefense, GuardResult guard, float normalBlockMultiplier)
        {
            int damage = BaseDamage(enemyAttack, playerDefense);
            switch (guard)
            {
                case GuardResult.PerfectBlock:
                    return 0;
                case GuardResult.NormalBlock:
                    return Math.Max(1, RoundHalfUp(damage * Math.Max(0f, normalBlockMultiplier)));
                default:
                    return damage;
            }
        }

        /// <summary>
        /// 攻擊者是否在目標背後：<c>(攻擊者.X - 目標.X)</c> 與目標面朝方向相反。
        /// <paramref name="targetFacing"/> 為 +1（朝右）或 -1（朝左）。
        /// </summary>
        public static bool IsBehind(float attackerX, float targetX, int targetFacing)
        {
            float offset = attackerX - targetX;
            if (Math.Abs(offset) < 0.0001f || targetFacing == 0) return false;
            return Math.Sign(offset) != Math.Sign(targetFacing);
        }

        /// <summary>
        /// 蓄力重擊的破甲判定（docs/02 §4.2）：普通小怪正反面皆破甲＋暈眩；
        /// 精英舉盾時正面擋下、繞背破甲＋暈眩；Boss 免疫。已破甲的敵人不再暈眩。
        /// </summary>
        public static HeavyHitResolution ResolveHeavyHit(EnemyTier tier, bool fromBehind, bool shieldRaised, bool alreadyBroken, float breakStunDuration)
        {
            if (tier == EnemyTier.Boss || alreadyBroken) return new HeavyHitResolution(false, 0f, false);
            if (tier == EnemyTier.Elite && shieldRaised && !fromBehind) return new HeavyHitResolution(false, 0f, true);
            return new HeavyHitResolution(true, Math.Max(0f, breakStunDuration), false);
        }
    }
}
