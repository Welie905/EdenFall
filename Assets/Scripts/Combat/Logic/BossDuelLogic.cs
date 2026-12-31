using System;

namespace EdenFall.Combat
{
    /// <summary>困難模式汽水怪 Boss 的招式（順序即招式表索引）。</summary>
    public enum BossDuelMove
    {
        /// <summary>拍擊。</summary>
        Slam,
        /// <summary>慢半拍重拍：起手同拍擊。</summary>
        DelayedSlam,
        /// <summary>二連拍。</summary>
        Twin,
        /// <summary>三連拍，尾拍拖慢。</summary>
        Triple,
        /// <summary>假動作。</summary>
        Feint,
        /// <summary>回身掃：玩家繞到背後時。</summary>
        BackSwipe,
        /// <summary>跳砸：拉近距離、懲罰喝藥。</summary>
        HopSlam,
        /// <summary>跳砸接地面震波：先格擋、再跳。</summary>
        HopQuake,
        /// <summary>交錯噴吐。</summary>
        SpitCross,
        /// <summary>三連噴吐：一發一發彈回去。</summary>
        SpitBurst,
        /// <summary>紅光衝撞。</summary>
        Charge,
        /// <summary>氣泡爆裂：紅光地面震波，跳（第二階段）。</summary>
        BubbleBurst,
        /// <summary>兩波扇形噴吐（第二階段）。</summary>
        SpitWaves,
        /// <summary>衝撞接震波：先閃、再跳（第二階段）。</summary>
        ChargeQuake,
        /// <summary>折返雙衝撞（第二階段）。</summary>
        DoubleCharge,
        /// <summary>噴吐後跟著衝撞（第二階段）。</summary>
        SpitCharge,
        /// <summary>狂拍四連收震波（第二階段）。</summary>
        Flurry,
        /// <summary>連續兩次震波（殘血過壓）。</summary>
        DoubleQuake,
    }

    /// <summary>看到玩家動作後的反應。</summary>
    public enum BossReaction
    {
        /// <summary>不反應。</summary>
        None,
        /// <summary>跳砸。</summary>
        HopSlam,
        /// <summary>紅光衝撞。</summary>
        Charge,
        /// <summary>二連拍。</summary>
        Twin,
        /// <summary>回身掃（最快）。</summary>
        BackSwipe,
        /// <summary>化成汽水往後滑開。</summary>
        EvadeBack,
        /// <summary>化成汽水滑到背後。</summary>
        EvadeBehind,
    }

    /// <summary>選招當下的情況。</summary>
    public struct BossDuelContext
    {
        /// <summary>與玩家的水平距離。</summary>
        public float Distance;
        /// <summary>是否第二階段。</summary>
        public bool PhaseTwo;
        /// <summary>是否殘血過壓。</summary>
        public bool Overpressured;
        /// <summary>是否淋濕（護甲減半，怕被打）。</summary>
        public bool Wet;
        /// <summary>乾燥且站在就緒閥門的潑水範圍（想離開）。</summary>
        public bool NearReadyValve;
        /// <summary>閃避是否就緒。</summary>
        public bool EvadeReady;
        /// <summary>玩家格擋習慣。</summary>
        public float GuardHabit;
        /// <summary>玩家閃避習慣。</summary>
        public float DodgeHabit;
        /// <summary>玩家完美格擋習慣。</summary>
        public float ParryHabit;
    }

    /// <summary>困難模式汽水怪 Boss 的招式表、選招權重與反應（純 C#，供 EditMode 測試）。</summary>
    public static class BossDuelRules
    {
        /// <summary>預設招式表。連段每一下的前搖都長於玩家受擊硬直；連段傷害壓低，懲罰的是一直失誤。</summary>
        public static DuelMove[] CreateMoves()
        {
            var moves = new DuelMove[Enum.GetValues(typeof(BossDuelMove)).Length];
            void Set(BossDuelMove id, string name, float min, float max, float recovery, float cooldown, params DuelStrike[] strikes) =>
                moves[(int)id] = new DuelMove { name = name, minRange = min, maxRange = max, recovery = recovery, cooldown = cooldown, strikes = strikes };

            Set(BossDuelMove.Slam, "拍擊", 0f, 3.2f, 0.8f, 0f, Hit(0.55f, 0.8f, 7f));
            Set(BossDuelMove.DelayedSlam, "慢半拍重拍", 0f, 3.2f, 0.9f, 0f, Hit(1.05f, 0.95f, 8f));
            Set(BossDuelMove.Twin, "二連拍", 0f, 3.2f, 0.85f, 0f, Hit(0.52f, 0.6f, 7f), Hit(0.45f, 0.65f, 6f));
            Set(BossDuelMove.Triple, "三連拍", 0f, 3.2f, 1.2f, 0f, Hit(0.52f, 0.55f, 7f), Hit(0.42f, 0.55f, 6f), Hit(0.85f, 0.85f, 8f));
            Set(BossDuelMove.Feint, "假動作", 0f, 3.4f, 0.15f, 4f, Hit(0.55f, 0f, 0f));
            moves[(int)BossDuelMove.Feint].feint = true;
            Set(BossDuelMove.BackSwipe, "回身掃", 0f, 3.2f, 0.8f, 0f, Hit(0.42f, 0.65f, 6f));
            Set(BossDuelMove.HopSlam, "跳砸", 2.8f, 7f, 0.95f, 2.5f, Hit(0.48f, 0.85f, 14f, 0.4f));
            Set(BossDuelMove.HopQuake, "跳砸震波", 2.6f, 6.5f, 1.4f, 6f, Hit(0.55f, 0.7f, 14f, 0.4f), Quake(0.7f, 0.8f));
            Set(BossDuelMove.SpitCross, "交錯噴吐", 3f, 9f, 0.6f, 3f, Spit(0.6f, 0.5f, 6f, -6f));
            Set(BossDuelMove.SpitBurst, "三連噴吐", 3f, 9f, 0.8f, 5f, Spit(0.6f, 0.5f, 0f), Spit(0.42f, 0.5f, 0f), Spit(0.6f, 0.5f, 0f));
            Set(BossDuelMove.Charge, "衝撞", 2.5f, 9f, 1.2f, 5f, Charge(0.8f, 1.1f));
            Set(BossDuelMove.BubbleBurst, "氣泡爆裂", 0f, 8f, 1.1f, 6f, Quake(0.85f, 1f));
            Set(BossDuelMove.SpitWaves, "兩波扇形噴吐", 2.5f, 9f, 0.9f, 5f, Spit(0.6f, 0.5f, 14f, 0f, -14f), Spit(0.45f, 0.5f, 7f, -7f));
            Set(BossDuelMove.ChargeQuake, "衝撞震波", 2f, 9f, 1.6f, 8f, Charge(0.75f, 0.95f), Quake(0.65f, 0.85f));
            Set(BossDuelMove.DoubleCharge, "折返雙衝撞", 2.5f, 9f, 1.5f, 8f, Charge(0.75f, 0.95f), Charge(0.65f, 0.95f));
            Set(BossDuelMove.SpitCharge, "噴吐衝撞", 4f, 9f, 1.3f, 7f, Spit(0.55f, 0.5f, 0f), Charge(0.6f, 0.95f));
            Set(BossDuelMove.Flurry, "狂拍震波", 0f, 3.2f, 1.7f, 8f, Hit(0.5f, 0.5f, 7f), Hit(0.4f, 0.5f, 6f), Hit(0.4f, 0.5f, 6f), Hit(0.75f, 0.75f, 8f), Quake(0.65f, 0.85f));
            Set(BossDuelMove.DoubleQuake, "連續震波", 0f, 8f, 1.7f, 9f, Quake(0.8f, 0.85f), Quake(1.2f, 0.85f));
            return moves;
        }

        private static DuelStrike Hit(float startup, float damage, float lunge, float active = 0.15f) =>
            new DuelStrike { startup = startup, active = active, damage = damage, lungeSpeed = lunge };

        private static DuelStrike Charge(float startup, float damage) => new DuelStrike
        {
            kind = DuelStrikeKind.Dash, startup = startup, active = 0.7f, damage = damage, lungeSpeed = 9f, unblockable = true, passThrough = true,
        };

        private static DuelStrike Quake(float startup, float damage) =>
            new DuelStrike { kind = DuelStrikeKind.Ground, startup = startup, active = 0.2f, damage = damage, unblockable = true };

        private static DuelStrike Spit(float startup, float damage, params float[] angles) =>
            new DuelStrike { kind = DuelStrikeKind.Projectile, startup = startup, active = 0.05f, damage = damage, angles = angles };

        /// <summary>主動選招的權重（不含距離與冷卻）；依階段與玩家習慣調整。</summary>
        public static float Weight(BossDuelMove move, in BossDuelContext c)
        {
            float leave = c.NearReadyValve ? 2f : 1f; // 不想被潑水：優先用會離開原地的招
            switch (move)
            {
                case BossDuelMove.Slam: return 0.8f;
                case BossDuelMove.DelayedSlam: return 0.5f + c.DodgeHabit * 0.5f + c.ParryHabit * 0.3f;
                case BossDuelMove.Twin: return 1.1f;
                case BossDuelMove.Triple: return 1.1f;
                case BossDuelMove.Feint: return 0.35f + c.ParryHabit * 0.35f + c.GuardHabit * 0.15f;
                case BossDuelMove.HopSlam: return 1f * leave;
                case BossDuelMove.HopQuake: return 1f * leave;
                case BossDuelMove.SpitCross: return c.PhaseTwo ? 0.3f : 0.7f;
                case BossDuelMove.SpitBurst: return 0.8f;
                case BossDuelMove.Charge: return (c.PhaseTwo ? 0.3f : 0.8f) * leave + c.GuardHabit * 0.4f;
                case BossDuelMove.BubbleBurst: return c.PhaseTwo ? 0.6f + c.GuardHabit * 0.4f : 0f;
                case BossDuelMove.SpitWaves: return c.PhaseTwo ? 0.8f : 0f;
                case BossDuelMove.ChargeQuake: return c.PhaseTwo ? 1f * leave : 0f;
                case BossDuelMove.DoubleCharge: return c.PhaseTwo ? 0.9f * leave : 0f;
                case BossDuelMove.SpitCharge: return c.PhaseTwo ? 0.9f * leave : 0f;
                case BossDuelMove.Flurry: return c.PhaseTwo ? 1.2f : 0f;
                case BossDuelMove.DoubleQuake: return c.Overpressured ? 1.3f : 0f;
                default: return 0f; // 回身掃只由反應觸發
            }
        }

        /// <summary>看到玩家動作後怎麼反應；<paramref name="roll"/> 為 0～1 亂數，保留失誤空間。</summary>
        public static BossReaction React(PlayerIntent intent, in BossDuelContext c, float roll)
        {
            switch (intent)
            {
                case PlayerIntent.Healing:
                    return c.Distance <= 7f && roll < 0.85f ? BossReaction.HopSlam : BossReaction.None;

                case PlayerIntent.Charging:
                    if (c.Distance > 3.2f) return BossReaction.None;
                    if (c.EvadeReady && roll < 0.6f) return BossReaction.EvadeBehind;
                    return roll < 0.85f ? BossReaction.BackSwipe : BossReaction.None;

                case PlayerIntent.Turtling:
                    return roll < 0.8f ? BossReaction.Charge : BossReaction.None;

                case PlayerIntent.Attacking:
                    if (c.Distance > 3f) return BossReaction.None;
                    if (c.EvadeReady && roll < (c.Wet ? 0.5f : 0.15f)) return BossReaction.EvadeBack;
                    return roll < 0.75f ? BossReaction.BackSwipe : BossReaction.None;

                case PlayerIntent.Dodging:
                    return c.Distance <= 3.2f && roll < 0.55f ? BossReaction.Twin : BossReaction.None;

                default:
                    return BossReaction.None;
            }
        }
    }
}
