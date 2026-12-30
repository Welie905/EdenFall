using System;

namespace EdenFall.Combat
{
    /// <summary>
    /// 精英轉身延遲（純 C#，供 EditMode 測試；docs/02 §4.2）：
    /// 目標跑到背後後，必須「持續」待在背後滿 <see cref="TurnDelay"/> 秒才轉身；
    /// 期間目標回到正面就重新計時。這段延遲就是玩家繞背蓄力的窗口。
    /// </summary>
    public sealed class EliteTurnTracker
    {
        private float _pending;

        /// <summary>建立追蹤器。</summary>
        /// <param name="turnDelay">轉身延遲秒數（0 = 立即轉身）。</param>
        /// <param name="deadZone">目標水平距離小於此值時不判定方向（避免貼身抖動）。</param>
        /// <param name="initialFacing">初始面向（+1 右、-1 左）。</param>
        public EliteTurnTracker(float turnDelay, float deadZone, int initialFacing)
        {
            TurnDelay = Math.Max(0f, turnDelay);
            DeadZone = Math.Max(0f, deadZone);
            Facing = initialFacing >= 0 ? 1 : -1;
        }

        /// <summary>轉身延遲秒數。</summary>
        public float TurnDelay { get; }
        /// <summary>方向判定死區（公尺）。</summary>
        public float DeadZone { get; }
        /// <summary>目前面向（+1 右、-1 左）。</summary>
        public int Facing { get; private set; }
        /// <summary>目標在背後、正在等待轉身。</summary>
        public bool IsTurning => _pending > 0f;
        /// <summary>轉身進度（0～1）。</summary>
        public float TurnProgress01 => TurnDelay <= 0f ? 0f : Math.Min(1f, _pending / TurnDelay);

        /// <summary>
        /// 推進一幀：<paramref name="deltaXToTarget"/> 為 (目標.X − 自己.X)。
        /// 回傳 true 代表這一幀完成轉身。
        /// </summary>
        public bool Tick(float deltaTime, float deltaXToTarget)
        {
            return Tick(deltaTime, deltaXToTarget, 1f);
        }

        /// <summary>
        /// 含難度轉身延遲倍率的推進（一般 1.0；困難 0.65，縮短繞背窗口但仍保留操作空間）。
        /// </summary>
        public bool Tick(float deltaTime, float deltaXToTarget, float turnDelayScale)
        {
            int desired = DesiredFacing(deltaXToTarget);
            if (desired == Facing)
            {
                _pending = 0f;
                return false;
            }

            float effectiveDelay = TurnDelay * Math.Max(0.1f, turnDelayScale);
            _pending += Math.Max(0f, deltaTime);
            if (_pending + 0.00001f < effectiveDelay) return false;
            Facing = desired;
            _pending = 0f;
            return true;
        }

        /// <summary>立即設定面向並清除等待（外部強制轉向、出招鎖定時用）。</summary>
        public void SnapTo(int facing)
        {
            Facing = facing >= 0 ? 1 : -1;
            _pending = 0f;
        }

        /// <summary>清除轉身等待（例如被打斷、出招中不轉身）。</summary>
        public void CancelTurn()
        {
            _pending = 0f;
        }

        /// <summary>目標在面前（含死區內）時回傳目前面向，否則回傳目標方向。</summary>
        public int DesiredFacing(float deltaXToTarget)
        {
            if (Math.Abs(deltaXToTarget) <= DeadZone) return Facing;
            return deltaXToTarget > 0f ? 1 : -1;
        }
    }

    /// <summary>
    /// 精英舉盾狀態（純 C#，供 EditMode 測試；docs/02 §4.2）：
    /// 平時舉盾；自己出招期間收盾；出招結束（或被打斷）後隔 <see cref="RaiseDelay"/> 秒才重新舉盾（收盾空檔）；
    /// 暈眩中收盾；破甲後永久失去舉盾。受擊硬直不會讓盾放下。
    /// </summary>
    public sealed class EliteShieldLogic
    {
        private bool _attacking;
        private float _raiseLeft;

        /// <summary>建立舉盾狀態（初始為舉盾）。</summary>
        public EliteShieldLogic(float raiseDelay)
        {
            RaiseDelay = Math.Max(0f, raiseDelay);
        }

        /// <summary>出招結束後重新舉盾的延遲秒數。</summary>
        public float RaiseDelay { get; }
        /// <summary>是否已破甲（永久收盾）。</summary>
        public bool Broken { get; private set; }
        /// <summary>是否暈眩中。</summary>
        public bool Stunned { get; private set; }
        /// <summary>目前是否舉盾。</summary>
        public bool Raised => !Broken && !Stunned && !_attacking && _raiseLeft <= 0f;

        /// <summary>開始出招：收盾。</summary>
        public void BeginAttack()
        {
            _attacking = true;
        }

        /// <summary>出招結束或被打斷：開始計算重新舉盾的延遲。</summary>
        public void EndAttack()
        {
            if (!_attacking) return;
            _attacking = false;
            _raiseLeft = RaiseDelay;
        }

        /// <summary>永久破甲：之後不再舉盾。</summary>
        public void Break()
        {
            Broken = true;
        }

        /// <summary>強制收盾指定秒數（困難模式：玩家完美彈反盾擊時震開正面破甲窗口）。</summary>
        public void ForceOpen(float openSeconds)
        {
            if (Broken || openSeconds <= 0f) return;
            _attacking = false;
            _raiseLeft = Math.Max(_raiseLeft, openSeconds);
        }

        /// <summary>推進一幀；暈眩結束後同樣要等 <see cref="RaiseDelay"/> 才舉盾。</summary>
        public void Tick(float deltaTime, bool stunned)
        {
            if (stunned)
            {
                Stunned = true;
                _raiseLeft = RaiseDelay;
                return;
            }
            Stunned = false;
            if (_raiseLeft > 0f) _raiseLeft = Math.Max(0f, _raiseLeft - Math.Max(0f, deltaTime));
        }
    }

    /// <summary>精英取得攻擊權後要出的招。</summary>
    public enum EliteMove
    {
        /// <summary>靠近（還不能出招）。</summary>
        Approach,
        /// <summary>近戰斬擊（一般攻擊，可格擋）。</summary>
        Slash,
        /// <summary>紅光衝刺（不可格擋）。</summary>
        RedDash,
    }

    /// <summary>
    /// 精英招式選擇（純 C#，不使用亂數，方便測試與平衡）：
    /// 衝刺冷卻好且（距離夠遠，或已連續斬擊滿 <paramref name="slashesBeforeDash"/> 次）→ 紅光衝刺；
    /// 否則在斬擊距離內 → 斬擊；再否則靠近。
    /// </summary>
    public static class EliteMoveSelector
    {
        /// <summary>決定這次攻擊權要出的招。</summary>
        public static EliteMove Choose(float distance, float slashRange, float dashMinRange, float dashMaxRange,
            bool dashReady, int slashesSinceDash, int slashesBeforeDash)
        {
            bool dashInRange = distance <= dashMaxRange;
            bool farEnough = distance >= dashMinRange;
            bool slashQuotaMet = slashesBeforeDash > 0 && slashesSinceDash >= slashesBeforeDash;
            if (dashReady && dashInRange && (farEnough || slashQuotaMet)) return EliteMove.RedDash;
            if (distance <= slashRange) return EliteMove.Slash;
            return EliteMove.Approach;
        }
    }
}
