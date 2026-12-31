using System;

namespace EdenFall.Combat
{
    /// <summary>困難模式近戰小怪（小弟與老鼠共用）的招式，順序即招式表索引。</summary>
    public enum MobDuelMove
    {
        /// <summary>揮砍。</summary>
        Swing,
        /// <summary>慢半拍揮砍：抓太早閃避或格擋的人。</summary>
        DelayedSwing,
        /// <summary>二連。</summary>
        Twin,
        /// <summary>假動作：收手後立刻接別招。</summary>
        Feint,
        /// <summary>突進：拉近距離、懲罰喝藥。老鼠的版本會撲過玩家頭上，落在背後。</summary>
        Rush,
        /// <summary>破防撞（紅光）：懲罰一直格擋。老鼠不用。</summary>
        Shove,
        /// <summary>回身打：玩家跑到背後，或自己閃到玩家背後時接。</summary>
        Backswing,
    }

    /// <summary>近戰小怪看到玩家動作後的反應。</summary>
    public enum MobReaction
    {
        /// <summary>不反應。</summary>
        None,
        /// <summary>突進。</summary>
        Rush,
        /// <summary>二連。</summary>
        Twin,
        /// <summary>破防撞。</summary>
        Shove,
        /// <summary>後撤閃避。</summary>
        EvadeBack,
        /// <summary>閃到玩家背後並反打。</summary>
        EvadeBehind,
    }

    /// <summary>困難模式遠程小怪的招式（順序即招式表索引）。</summary>
    public enum RangedDuelMove
    {
        /// <summary>單發。</summary>
        Shot,
        /// <summary>慢半拍單發。</summary>
        DelayedShot,
        /// <summary>兩連發。</summary>
        Burst,
        /// <summary>三連發，最後一發拖慢。</summary>
        Triple,
        /// <summary>假動作：收手後接兩連發。</summary>
        Feint,
        /// <summary>貼身速射：玩家靠近，或剛閃開時接。</summary>
        PointBlank,
    }

    /// <summary>遠程小怪看到玩家動作後的反應。</summary>
    public enum RangedReaction
    {
        /// <summary>不反應。</summary>
        None,
        /// <summary>立刻開一槍。</summary>
        Shot,
        /// <summary>後撤閃避。</summary>
        EvadeBack,
    }

    /// <summary>小怪選招當下的情況。</summary>
    public struct MobDuelContext
    {
        /// <summary>與玩家的水平距離。</summary>
        public float Distance;
        /// <summary>閃避是否就緒。</summary>
        public bool EvadeReady;
        /// <summary>隊友正在主攻，自己只能掩護（遠程用）。</summary>
        public bool Assisting;
        /// <summary>玩家格擋習慣。</summary>
        public float GuardHabit;
        /// <summary>玩家閃避習慣。</summary>
        public float DodgeHabit;
        /// <summary>玩家完美格擋習慣。</summary>
        public float ParryHabit;
    }

    /// <summary>困難模式近戰小怪的招式表、權重、反應與包夾站位（純 C#，供 EditMode 測試）。</summary>
    public static class HardMeleeRules
    {
        /// <summary>小弟的招式表。</summary>
        public static DuelMove[] CreateGruntMoves()
        {
            var moves = new DuelMove[Enum.GetValues(typeof(MobDuelMove)).Length];
            Set(moves, MobDuelMove.Swing, "揮砍", 0f, 2.3f, 0.65f, 0f, Hit(0.5f, 1f, 7f));
            Set(moves, MobDuelMove.DelayedSwing, "慢半拍揮砍", 0f, 2.3f, 0.7f, 0f, Hit(0.9f, 1.05f, 7f));
            Set(moves, MobDuelMove.Twin, "二連砍", 0f, 2.3f, 0.8f, 0f, Hit(0.48f, 0.75f, 7f), Hit(0.42f, 0.75f, 6f));
            Set(moves, MobDuelMove.Feint, "假動作", 0f, 2.2f, 0.12f, 5f, Hit(0.5f, 0f, 0f));
            moves[(int)MobDuelMove.Feint].feint = true;
            Set(moves, MobDuelMove.Rush, "突進砍", 2.4f, 5.5f, 0.85f, 6f, Hit(0.5f, 1f, 12f, active: 0.32f));
            Set(moves, MobDuelMove.Shove, "破防撞", 0f, 2f, 0.95f, 4f, Hit(0.7f, 0.9f, 6f, red: true));
            Set(moves, MobDuelMove.Backswing, "回身砍", 0f, 2.3f, 0.6f, 0f, Hit(0.45f, 0.85f, 4f));
            return moves;
        }

        /// <summary>老鼠的招式表：單下輕、收招短，沒有紅光招。</summary>
        public static DuelMove[] CreateRatMoves()
        {
            var moves = new DuelMove[Enum.GetValues(typeof(MobDuelMove)).Length];
            Set(moves, MobDuelMove.Swing, "啃咬", 0f, 2f, 0.6f, 0f, Hit(0.48f, 1f, 7f));
            Set(moves, MobDuelMove.DelayedSwing, "慢半拍啃咬", 0f, 2f, 0.65f, 0f, Hit(0.85f, 1f, 7f));
            Set(moves, MobDuelMove.Twin, "連咬", 0f, 2f, 0.75f, 0f, Hit(0.46f, 0.8f, 7f), Hit(0.42f, 0.8f, 6f));
            Set(moves, MobDuelMove.Feint, "假動作", 0f, 2f, 0.12f, 6f, Hit(0.45f, 0f, 0f));
            moves[(int)MobDuelMove.Feint].feint = true;
            Set(moves, MobDuelMove.Rush, "飛撲", 2f, 5f, 0.8f, 4f, Hit(0.55f, 1f, 13f, active: 0.35f, pass: true));
            Set(moves, MobDuelMove.Shove, "（不使用）", 0f, 2f, 0.95f, 4f, Hit(0.7f, 0.9f, 6f, red: true));
            Set(moves, MobDuelMove.Backswing, "甩尾", 0f, 2f, 0.6f, 0f, Hit(0.42f, 0.8f, 4f));
            return moves;
        }

        private static void Set(DuelMove[] moves, MobDuelMove id, string name, float min, float max, float recovery, float cooldown, params DuelStrike[] strikes) =>
            moves[(int)id] = new DuelMove { name = name, minRange = min, maxRange = max, recovery = recovery, cooldown = cooldown, strikes = strikes };

        private static DuelStrike Hit(float startup, float damage, float lunge, float active = 0.15f, bool red = false, bool pass = false) =>
            new DuelStrike { startup = startup, active = active, damage = damage, lungeSpeed = lunge, unblockable = red, passThrough = pass };

        /// <summary>主動選招的權重（不含距離與冷卻）；<paramref name="nimble"/> 為老鼠。回身打只由反應觸發。</summary>
        public static float Weight(MobDuelMove move, bool nimble, in MobDuelContext c)
        {
            switch (move)
            {
                case MobDuelMove.Swing: return 1f;
                case MobDuelMove.DelayedSwing: return 0.35f + c.DodgeHabit * 0.4f + c.ParryHabit * 0.4f;
                case MobDuelMove.Twin: return nimble ? 0.8f : 1.1f;
                case MobDuelMove.Feint: return 0.25f + c.ParryHabit * 0.3f + c.GuardHabit * 0.1f;
                case MobDuelMove.Rush: return nimble ? 1.4f : 1f;
                case MobDuelMove.Shove: return nimble ? 0f : 0.2f + c.GuardHabit * 0.5f;
                default: return 0f;
            }
        }

        /// <summary>看到玩家動作後怎麼反應；<paramref name="roll"/> 為 0～1 亂數，保留失誤空間。</summary>
        public static MobReaction React(PlayerIntent intent, bool nimble, in MobDuelContext c, float roll)
        {
            switch (intent)
            {
                case PlayerIntent.Healing:
                    if (c.Distance > 5.5f || roll >= 0.85f) return MobReaction.None;
                    return c.Distance >= 2.2f ? MobReaction.Rush : MobReaction.Twin;

                case PlayerIntent.Charging:
                    return c.Distance <= 2.6f && c.EvadeReady && roll < 0.65f ? MobReaction.EvadeBehind : MobReaction.None;

                case PlayerIntent.Turtling:
                    return !nimble && c.Distance <= 2.2f && roll < 0.8f ? MobReaction.Shove : MobReaction.None;

                case PlayerIntent.Attacking:
                    // 玩家在遠處揮刀（多半在打隊友）：趁機從旁邊衝上來。
                    if (c.Distance >= 2.4f) return c.Distance <= 5.5f && roll < (nimble ? 0.35f : 0.6f) ? MobReaction.Rush : MobReaction.None;
                    if (!c.EvadeReady || roll >= 0.55f) return MobReaction.None;
                    return nimble && roll < 0.2f ? MobReaction.EvadeBehind : MobReaction.EvadeBack;

                case PlayerIntent.Dodging:
                    return c.Distance <= 2.4f && roll < 0.45f ? MobReaction.Twin : MobReaction.None;

                default:
                    return MobReaction.None;
            }
        }

        /// <summary>沒輪到攻擊權時該站玩家哪一側（+1 右、-1 左）：同側已有隊友就繞到另一側包夾。</summary>
        public static float ComputeDesiredWaitSide(float selfOffsetFromPlayer, bool hasAllyOnSameSide)
        {
            float currentSide = selfOffsetFromPlayer >= 0f ? 1f : -1f;
            return hasAllyOnSameSide ? -currentSide : currentSide;
        }
    }

    /// <summary>困難模式遠程小怪的招式表、權重、反應與彈道（純 C#，供 EditMode 測試）。</summary>
    public static class HardRangedRules
    {
        /// <summary>預設招式表。連發的間隔長於玩家受擊硬直，每一發都來得及重新格擋。</summary>
        public static DuelMove[] CreateMoves()
        {
            var moves = new DuelMove[Enum.GetValues(typeof(RangedDuelMove)).Length];
            void Set(RangedDuelMove id, string name, float min, float max, float recovery, float cooldown, params DuelStrike[] strikes) =>
                moves[(int)id] = new DuelMove { name = name, minRange = min, maxRange = max, recovery = recovery, cooldown = cooldown, strikes = strikes };

            Set(RangedDuelMove.Shot, "單發", 1.5f, 9f, 0.7f, 0f, Fire(0.55f, 1f));
            Set(RangedDuelMove.DelayedShot, "慢半拍單發", 1.5f, 9f, 0.7f, 0f, Fire(0.95f, 1f));
            Set(RangedDuelMove.Burst, "兩連發", 2f, 9f, 0.9f, 2f, Fire(0.55f, 0.75f), Fire(0.45f, 0.75f));
            Set(RangedDuelMove.Triple, "三連發", 3f, 9f, 1.2f, 5f, Fire(0.55f, 0.6f), Fire(0.45f, 0.6f), Fire(0.8f, 0.75f));
            Set(RangedDuelMove.Feint, "假動作", 2f, 9f, 0.12f, 6f, Fire(0.5f, 0f));
            moves[(int)RangedDuelMove.Feint].feint = true;
            Set(RangedDuelMove.PointBlank, "貼身速射", 0f, 2.6f, 0.8f, 1.5f, Fire(0.42f, 0.8f));
            return moves;
        }

        private static DuelStrike Fire(float startup, float damage) =>
            new DuelStrike { startup = startup, active = 0.05f, damage = damage, kind = DuelStrikeKind.Projectile };

        /// <summary>主動選招的權重；掩護隊友時只打單發，讓玩家應付得來。</summary>
        public static float Weight(RangedDuelMove move, in MobDuelContext c)
        {
            switch (move)
            {
                case RangedDuelMove.Shot: return 1f;
                case RangedDuelMove.DelayedShot: return 0.4f + c.DodgeHabit * 0.3f + c.ParryHabit * 0.4f;
                case RangedDuelMove.PointBlank: return 1.5f;
                case RangedDuelMove.Burst: return c.Assisting ? 0f : 1.1f;
                case RangedDuelMove.Triple: return c.Assisting ? 0f : 0.7f + c.GuardHabit * 0.3f;
                case RangedDuelMove.Feint: return c.Assisting ? 0f : 0.25f + c.ParryHabit * 0.3f;
                default: return 0f;
            }
        }

        /// <summary>看到玩家動作後怎麼反應。</summary>
        public static RangedReaction React(PlayerIntent intent, in MobDuelContext c, float roll)
        {
            switch (intent)
            {
                case PlayerIntent.Healing:
                    return roll < 0.8f ? RangedReaction.Shot : RangedReaction.None;
                case PlayerIntent.Attacking:
                case PlayerIntent.Charging:
                    return c.Distance <= 2.6f && c.EvadeReady && roll < 0.6f ? RangedReaction.EvadeBack : RangedReaction.None;
                default:
                    return RangedReaction.None;
            }
        }

        /// <summary>射擊仰角（度，0 = 水平）：玩家跳到高處時往上打。</summary>
        public static float ComputeShotAngleDeg(float targetDeltaY, float antiAirThresholdY, float antiAirAngleDeg) =>
            targetDeltaY >= antiAirThresholdY ? Math.Max(0f, antiAirAngleDeg) : 0f;
    }
}
