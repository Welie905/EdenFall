using System;

namespace EdenFall.Combat
{
    /// <summary>汽水怪 Boss 的階段（docs/02 §4.3）。</summary>
    public enum BossPhase
    {
        /// <summary>第一階段（HP 300 → 151）。</summary>
        One,
        /// <summary>轉階段咆哮（演出，不造成傷害）。</summary>
        Roar,
        /// <summary>第二階段（HP ≤ 150）。</summary>
        Two,
    }

    /// <summary>Boss 招式。</summary>
    public enum BossMove
    {
        /// <summary>不出招（靠近或等待）。</summary>
        None,
        /// <summary>拍擊：近戰一般攻擊 ×1.0，可格擋。</summary>
        Slam,
        /// <summary>汽水噴吐：慢速投射物 ×0.8（第二階段 3 發扇形），可完美格擋反彈。</summary>
        Spit,
        /// <summary>衝撞：紅光 ×1.3，只能閃避或跳躍。</summary>
        Charge,
        /// <summary>氣泡爆裂：紅光地面衝擊波 ×1.2，跳躍躲過（僅第二階段）。</summary>
        BubbleBurst,
    }

    /// <summary>
    /// Boss 階段追蹤（純 C#）：HP 降到門檻（含）以下時進入咆哮，咆哮秒數結束後進第二階段；
    /// 第二階段出招間隔乘上 <see cref="IntervalMultiplier"/>。
    /// </summary>
    public sealed class BossPhaseTracker
    {
        private readonly int _phaseTwoHpThreshold;
        private readonly float _roarDuration;
        private readonly float _phaseTwoIntervalMultiplier;
        private float _roarLeft;

        /// <summary>建立追蹤器。</summary>
        /// <param name="phaseTwoHpThreshold">HP 小於等於此值轉第二階段（docs：150）。</param>
        /// <param name="roarDuration">咆哮秒數（docs：1.5）。</param>
        /// <param name="phaseTwoIntervalMultiplier">第二階段出招間隔倍率（docs：縮短 20% = 0.8）。</param>
        public BossPhaseTracker(int phaseTwoHpThreshold, float roarDuration, float phaseTwoIntervalMultiplier)
        {
            _phaseTwoHpThreshold = phaseTwoHpThreshold;
            _roarDuration = Math.Max(0f, roarDuration);
            _phaseTwoIntervalMultiplier = Math.Max(0f, phaseTwoIntervalMultiplier);
        }

        /// <summary>目前階段。</summary>
        public BossPhase Phase { get; private set; } = BossPhase.One;

        /// <summary>咆哮剩餘秒數。</summary>
        public float RoarRemaining => Phase == BossPhase.Roar ? _roarLeft : 0f;

        /// <summary>出招間隔倍率（第一階段 1；第二階段縮短）。</summary>
        public float IntervalMultiplier => Phase == BossPhase.Two ? _phaseTwoIntervalMultiplier : 1f;

        /// <summary>是否已進入（或正在進入）第二階段：第二階段招式表生效。</summary>
        public bool IsPhaseTwoMoveset => Phase != BossPhase.One;

        /// <summary>回報目前 HP；第一次降到門檻以下（且仍存活）時進入咆哮並回傳 true。</summary>
        public bool NotifyHp(int hp)
        {
            if (Phase != BossPhase.One || hp <= 0 || hp > _phaseTwoHpThreshold) return false;
            Phase = BossPhase.Roar;
            _roarLeft = _roarDuration;
            if (_roarLeft <= 0f) Phase = BossPhase.Two;
            return true;
        }

        /// <summary>經過 <paramref name="deltaTime"/> 秒；咆哮結束、進入第二階段時回傳 true。</summary>
        public bool Tick(float deltaTime)
        {
            if (Phase != BossPhase.Roar) return false;
            _roarLeft -= Math.Max(0f, deltaTime);
            if (_roarLeft > 1e-4f) return false; // 容許浮點誤差（1.5 − 1.4 − 0.1 不會剛好是 0）
            _roarLeft = 0f;
            Phase = BossPhase.Two;
            return true;
        }
    }

    /// <summary>Boss 招式選擇的輸入（每次輪到出招時由 BossController 組裝）。</summary>
    public struct BossMoveContext
    {
        /// <summary>與目標的水平距離（公尺，非負）。</summary>
        public float Distance;
        /// <summary>是否第二階段（含氣泡爆裂、扇形噴吐）。</summary>
        public bool PhaseTwo;
        /// <summary>拍擊距離。</summary>
        public float SlamRange;
        /// <summary>噴吐最遠距離（超過就靠近）。</summary>
        public float SpitMaxRange;
        /// <summary>衝撞最近距離（太近不衝）。</summary>
        public float ChargeMinRange;
        /// <summary>衝撞最遠距離。</summary>
        public float ChargeMaxRange;
        /// <summary>氣泡爆裂最遠距離（衝擊波覆蓋範圍）。</summary>
        public float BubbleMaxRange;
        /// <summary>噴吐冷卻完畢。</summary>
        public bool SpitReady;
        /// <summary>衝撞冷卻完畢。</summary>
        public bool ChargeReady;
        /// <summary>氣泡爆裂冷卻完畢。</summary>
        public bool BubbleReady;
        /// <summary>上次紅光招（衝撞或氣泡爆裂）之後已出幾招一般招式。</summary>
        public int NormalMovesSinceRed;
        /// <summary>一般招式出滿幾次後，下一招優先改出紅光招（0 = 不強制）。</summary>
        public int NormalMovesBeforeRed;
    }

    /// <summary>
    /// Boss 招式選擇（純 C#，不使用亂數，方便測試與平衡）：
    /// 1. 一般招出滿次數時優先紅光招（第二階段優先氣泡爆裂，其次衝撞）；
    /// 2. 第二階段氣泡爆裂可用、且目標不在拍擊距離內就出；
    /// 3. 距離在衝撞範圍且可用 → 衝撞；
    /// 4. 近身 → 拍擊；5. 噴吐範圍內且可用 → 噴吐；6. 否則靠近（<see cref="BossMove.None"/>）。
    /// </summary>
    public static class BossMoveSelector
    {
        /// <summary>依目前狀況選擇下一招。</summary>
        public static BossMove Choose(in BossMoveContext c)
        {
            bool bubbleOk = c.PhaseTwo && c.BubbleReady && c.Distance <= c.BubbleMaxRange;
            bool chargeOk = c.ChargeReady && c.Distance >= c.ChargeMinRange && c.Distance <= c.ChargeMaxRange;
            bool redDue = c.NormalMovesBeforeRed > 0 && c.NormalMovesSinceRed >= c.NormalMovesBeforeRed;

            if (redDue)
            {
                if (bubbleOk) return BossMove.BubbleBurst;
                // 一般招出滿時，近身也允許衝撞（穿過玩家），避免只會拍擊。
                if (c.ChargeReady && c.Distance <= c.ChargeMaxRange) return BossMove.Charge;
            }
            if (bubbleOk && c.Distance > c.SlamRange) return BossMove.BubbleBurst;
            if (chargeOk) return BossMove.Charge;
            if (c.Distance <= c.SlamRange) return BossMove.Slam;
            if (c.SpitReady && c.Distance <= c.SpitMaxRange) return BossMove.Spit;
            return BossMove.None;
        }

        /// <summary>是否為紅光（不可格擋）招式。</summary>
        public static bool IsRed(BossMove move) => move == BossMove.Charge || move == BossMove.BubbleBurst;
    }
}
