using System;

namespace EdenFall.Combat
{
    /// <summary>困難模式組長的招式（順序即招式表索引）。</summary>
    public enum EliteDuelMove
    {
        /// <summary>斬擊。</summary>
        Slash,
        /// <summary>慢半拍斬：起手同斬擊，抓太早閃避或格擋的人。</summary>
        DelayedSlash,
        /// <summary>二連斬。</summary>
        Twin,
        /// <summary>三連斬，尾刀拖慢。</summary>
        Triple,
        /// <summary>假動作：收手後立刻接別招。</summary>
        Feint,
        /// <summary>盾擊：最快。</summary>
        Bash,
        /// <summary>破防踢（紅光）：懲罰一直格擋。</summary>
        GuardCrush,
        /// <summary>突進斬：拉近距離、懲罰喝藥。</summary>
        Lunge,
        /// <summary>紅光衝刺。</summary>
        RedDash,
        /// <summary>回馬槍：繞背轉身或閃到背後時接。</summary>
        Backhand,
        /// <summary>盾反反擊。</summary>
        Riposte,
        /// <summary>四連狂斬（激怒後）。</summary>
        Flurry,
        /// <summary>穿身斬（激怒後）。</summary>
        PassingSlash,
        /// <summary>折返紅光雙衝（激怒後）。</summary>
        DoubleDash,
    }

    /// <summary>看到玩家動作後的反應。</summary>
    public enum EliteReaction
    {
        /// <summary>不反應。</summary>
        None,
        /// <summary>突進斬。</summary>
        Lunge,
        /// <summary>破防踢。</summary>
        GuardCrush,
        /// <summary>盾擊。</summary>
        Bash,
        /// <summary>二連斬（追擊閃避落地）。</summary>
        Twin,
        /// <summary>擺出盾反架勢。</summary>
        Counter,
        /// <summary>後撤閃避。</summary>
        EvadeBack,
        /// <summary>閃到玩家背後並反砍。</summary>
        EvadeBehind,
    }

    /// <summary>選招當下的情況。</summary>
    public struct EliteDuelContext
    {
        /// <summary>與玩家的水平距離。</summary>
        public float Distance;
        /// <summary>是否激怒。</summary>
        public bool Enraged;
        /// <summary>盾是否還在（沒被破甲）。</summary>
        public bool HasShield;
        /// <summary>閃避是否就緒。</summary>
        public bool EvadeReady;
        /// <summary>盾反是否就緒。</summary>
        public bool CounterReady;
        /// <summary>玩家格擋習慣。</summary>
        public float GuardHabit;
        /// <summary>玩家閃避習慣。</summary>
        public float DodgeHabit;
        /// <summary>玩家完美格擋習慣。</summary>
        public float ParryHabit;
    }

    /// <summary>困難模式組長的招式表、選招權重與反應（純 C#，供 EditMode 測試）。</summary>
    public static class EliteDuelRules
    {
        /// <summary>
        /// 預設招式表。連段中下一下的前搖都不短於玩家受擊硬直（0.35 秒），完美格擋後來得及再按一次格擋。
        /// </summary>
        public static DuelMove[] CreateMoves()
        {
            var moves = new DuelMove[Enum.GetValues(typeof(EliteDuelMove)).Length];
            void Set(EliteDuelMove id, string name, float min, float max, float recovery, float cooldown, params DuelStrike[] strikes) =>
                moves[(int)id] = new DuelMove { name = name, minRange = min, maxRange = max, recovery = recovery, cooldown = cooldown, strikes = strikes };

            Set(EliteDuelMove.Slash, "斬擊", 0f, 2.6f, 0.6f, 0f, Hit(0.5f, 1f, 8f));
            Set(EliteDuelMove.DelayedSlash, "慢半拍斬", 0f, 2.6f, 0.7f, 0f, Hit(0.95f, 1.1f, 8f));
            Set(EliteDuelMove.Twin, "二連斬", 0f, 2.6f, 0.7f, 0f, Hit(0.45f, 0.85f, 8f), Hit(0.4f, 0.85f, 6f));
            Set(EliteDuelMove.Triple, "三連斬", 0f, 2.6f, 1.1f, 0f, Hit(0.45f, 0.75f, 8f), Hit(0.4f, 0.75f, 6f), Hit(0.8f, 1.1f, 8f));
            Set(EliteDuelMove.Feint, "假動作", 0f, 2.4f, 0.12f, 3f, Hit(0.5f, 0f, 0f));
            moves[(int)EliteDuelMove.Feint].feint = true;
            Set(EliteDuelMove.Bash, "盾擊", 0f, 1.9f, 0.6f, 2f, Hit(0.38f, 0.7f, 6f));
            Set(EliteDuelMove.GuardCrush, "破防踢", 0f, 2.2f, 0.9f, 3.5f, Hit(0.7f, 1.1f, 6f, red: true));
            Set(EliteDuelMove.Lunge, "突進斬", 2.6f, 6.5f, 0.8f, 2.5f, Hit(0.45f, 1f, 13f, active: 0.35f));
            Set(EliteDuelMove.RedDash, "紅光衝刺", 3f, 7.5f, 1.1f, 5f, Dash(0.65f, 1.25f));
            Set(EliteDuelMove.Backhand, "回馬槍", 0f, 2.4f, 0.6f, 0f, Hit(0.42f, 0.9f, 4f));
            Set(EliteDuelMove.Riposte, "盾反反擊", 0f, 9f, 0.7f, 0f, Hit(0.3f, 1f, 6f));
            Set(EliteDuelMove.Flurry, "四連狂斬", 0f, 2.6f, 1.3f, 5f, Hit(0.42f, 0.7f, 8f), Hit(0.38f, 0.7f, 6f), Hit(0.38f, 0.7f, 6f), Hit(0.75f, 1.1f, 8f));
            Set(EliteDuelMove.PassingSlash, "穿身斬", 1.5f, 4.5f, 0.9f, 3.5f, Hit(0.6f, 1f, 15f, active: 0.35f, pass: true));
            Set(EliteDuelMove.DoubleDash, "折返雙衝", 2.5f, 7.5f, 1.4f, 7f, Dash(0.65f, 1.1f), Dash(0.6f, 1.1f));
            return moves;
        }

        private static DuelStrike Hit(float startup, float damage, float lunge, float active = 0.15f, bool red = false, bool pass = false) =>
            new DuelStrike { startup = startup, active = active, damage = damage, lungeSpeed = lunge, unblockable = red, passThrough = pass };

        private static DuelStrike Dash(float startup, float damage) =>
            new DuelStrike { startup = startup, active = 0.55f, damage = damage, lungeSpeed = 9f, unblockable = true, kind = DuelStrikeKind.Dash, passThrough = true };

        /// <summary>主動選招的權重（不含距離與冷卻）；依玩家習慣調整。回馬槍與盾反反擊只由反應觸發。</summary>
        public static float Weight(EliteDuelMove move, in EliteDuelContext c)
        {
            switch (move)
            {
                case EliteDuelMove.Slash: return 0.7f;
                case EliteDuelMove.DelayedSlash: return 0.5f + c.DodgeHabit * 0.5f + c.ParryHabit * 0.4f;
                case EliteDuelMove.Twin: return 1.2f;
                case EliteDuelMove.Triple: return 1.2f;
                case EliteDuelMove.Feint: return 0.4f + c.ParryHabit * 0.4f + c.GuardHabit * 0.15f;
                case EliteDuelMove.Bash: return c.HasShield ? 0.7f : 0f;
                case EliteDuelMove.GuardCrush: return 0.25f + c.GuardHabit * 0.5f + c.ParryHabit * 0.15f;
                case EliteDuelMove.Lunge: return 1f;
                case EliteDuelMove.RedDash: return c.Enraged ? 0f : 0.9f;
                case EliteDuelMove.Flurry: return c.Enraged ? 1.4f : 0f;
                case EliteDuelMove.PassingSlash: return c.Enraged ? 1.2f : 0f;
                case EliteDuelMove.DoubleDash: return c.Enraged ? 1.1f : 0f;
                default: return 0f;
            }
        }

        /// <summary>
        /// 看到玩家動作後怎麼反應；<paramref name="roll"/> 為 0～1 亂數，保留一部分「沒反應過來」讓玩家有機可乘。
        /// </summary>
        public static EliteReaction React(PlayerIntent intent, in EliteDuelContext c, float roll)
        {
            switch (intent)
            {
                case PlayerIntent.Healing:
                    return c.Distance <= 6.5f && roll < 0.9f ? EliteReaction.Lunge : EliteReaction.None;

                case PlayerIntent.Charging:
                    if (c.Distance > 2.6f) return EliteReaction.None;
                    if (c.EvadeReady && roll < 0.7f) return EliteReaction.EvadeBehind;
                    return c.HasShield && roll < 0.9f ? EliteReaction.Bash : EliteReaction.None;

                case PlayerIntent.Turtling:
                    return c.Distance <= 2.4f && roll < 0.85f ? EliteReaction.GuardCrush : EliteReaction.None;

                case PlayerIntent.Attacking:
                    if (c.Distance > 2.2f) return EliteReaction.None;
                    if (c.HasShield && c.CounterReady && roll < 0.5f) return EliteReaction.Counter;
                    if (c.EvadeReady && roll < 0.7f) return c.Enraged ? EliteReaction.EvadeBehind : EliteReaction.EvadeBack;
                    return EliteReaction.None;

                case PlayerIntent.Dodging:
                    return c.Distance <= 2.6f && roll < 0.65f ? EliteReaction.Twin : EliteReaction.None;

                default:
                    return EliteReaction.None;
            }
        }
    }
}
