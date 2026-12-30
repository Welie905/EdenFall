using System;
using System.Collections.Generic;

namespace EdenFall.Combat
{
    /// <summary>可向 <see cref="EnemyTurnScheduler"/> 申請攻擊權的敵人。</summary>
    public interface IEnemyTurnTaker
    {
        /// <summary>目前能否持有攻擊權（存活且不在受擊硬直／暈眩中）。</summary>
        bool CanHoldToken { get; }
    }

    /// <summary>
    /// 敵群攻擊權調度（docs/02 §5.2；純 C#，供 EditMode 測試）：
    /// - 一般模式：同一時間只有一隻敵人持有攻擊權，依先來後到排隊；歸還或回收後隔 <see cref="HandoffGap"/> 秒再發下一隻。
    /// - 困難模式（<see cref="IsHardMode"/>）：縮短轉交空檔至 50%，並開放「遠程掩護槽（Assist Token）」，
    ///   當主攻敵人出招經過至少 <see cref="AssistMinOffsetSeconds"/> 秒後（絕不同幀無解重疊），允許 1 隻遠程敵人發射牽制彈。
    /// </summary>
    public sealed class EnemyTurnScheduler
    {
        /// <summary>困難模式轉交間隔倍率（0.5 = 縮短一半，壓迫節奏更緊湊）。</summary>
        public const float HardHandoffGapMultiplier = 0.5f;

        /// <summary>困難模式遠程掩護出招與主攻出招之間的最短錯開秒數（保證不同幀重疊、保留閃避與彈反空隙）。</summary>
        public const float AssistMinOffsetSeconds = 0.45f;

        /// <summary>困難模式兩次遠程掩護之間的最短冷卻秒數。</summary>
        public const float AssistCooldownSeconds = 2.6f;

        private readonly List<IEnemyTurnTaker> _members = new List<IEnemyTurnTaker>();
        private readonly List<IEnemyTurnTaker> _queue = new List<IEnemyTurnTaker>();
        private float _holdTime;
        private float _gapLeft;
        private bool _attackStarted;

        // 困難模式掩護槽狀態
        private float _timeSincePrimaryAttackStart;
        private float _assistHoldTime;
        private float _assistCooldownLeft;

        /// <summary>建立調度器。</summary>
        /// <param name="tokenTimeout">取得攻擊權後必須開始出招的期限（秒，預設 2.5）。</param>
        /// <param name="maxAttackHold">開始出招後最多持有幾秒（保底）。</param>
        /// <param name="handoffGap">轉交攻擊權的間隔（秒）。</param>
        public EnemyTurnScheduler(float tokenTimeout, float maxAttackHold, float handoffGap)
        {
            TokenTimeout = Math.Max(0.01f, tokenTimeout);
            MaxAttackHold = Math.Max(0.01f, maxAttackHold);
            HandoffGap = Math.Max(0f, handoffGap);
        }

        /// <summary>攻擊權發給某隻敵人時觸發。</summary>
        public event Action<IEnemyTurnTaker> TokenGranted;

        /// <summary>攻擊權被強制回收時觸發（非自行歸還）。</summary>
        public event Action<IEnemyTurnTaker> TokenRevoked;

        /// <summary>取得後必須開始出招的期限（秒）。</summary>
        public float TokenTimeout { get; }
        /// <summary>開始出招後最多持有秒數。</summary>
        public float MaxAttackHold { get; }
        /// <summary>一般模式轉交間隔（秒）。</summary>
        public float HandoffGap { get; }
        /// <summary>目前實際套用的轉交間隔（困難模式減半）。</summary>
        public float EffectiveHandoffGap => IsHardMode ? HandoffGap * HardHandoffGapMultiplier : HandoffGap;
        /// <summary>是否啟用困難模式雙軌協同調度。</summary>
        public bool IsHardMode { get; private set; }
        /// <summary>目前主攻擊權持有者；沒有時為 null。</summary>
        public IEnemyTurnTaker Holder { get; private set; }
        /// <summary>目前困難模式遠程掩護槽持有者；沒有時為 null。</summary>
        public IEnemyTurnTaker AssistHolder { get; private set; }
        /// <summary>目前排隊數（不含持有者）。</summary>
        public int QueueCount => _queue.Count;

        /// <summary>切換困難模式雙軌調度（支援戰鬥中暫停選單即時切換）。</summary>
        public void SetHardMode(bool hardMode)
        {
            if (IsHardMode == hardMode) return;
            IsHardMode = hardMode;
            if (!IsHardMode)
            {
                AssistHolder = null;
                _assistHoldTime = 0f;
            }
        }

        /// <summary>加入戰場。</summary>
        public void Register(IEnemyTurnTaker taker)
        {
            if (taker != null && !_members.Contains(taker)) _members.Add(taker);
        }

        /// <summary>離開戰場（死亡、銷毀）：持有中則立刻轉交。</summary>
        public void Unregister(IEnemyTurnTaker taker)
        {
            if (taker == null) return;
            _members.Remove(taker);
            _queue.Remove(taker);
            if (Holder == taker) ClearHolder(false);
            if (AssistHolder == taker) ClearAssistHolder(false);
        }

        /// <summary>是否持有主攻擊權。</summary>
        public bool HasToken(IEnemyTurnTaker taker) => taker != null && Holder == taker;

        /// <summary>是否持有困難模式遠程掩護槽。</summary>
        public bool HasAssistToken(IEnemyTurnTaker taker) => taker != null && AssistHolder == taker;

        /// <summary>申請主攻擊權（重複申請不會重複排隊）；回傳目前是否持有。</summary>
        public bool RequestToken(IEnemyTurnTaker taker)
        {
            if (taker == null || !_members.Contains(taker)) return false;
            if (Holder == taker) return true;
            if (!_queue.Contains(taker)) _queue.Add(taker);
            TryGrant();
            return Holder == taker;
        }

        /// <summary>
        /// 困難模式申請遠程掩護槽：必須已有另一隻主攻敵人開招並錯開至少 <see cref="AssistMinOffsetSeconds"/> 秒、
        /// 且掩護冷卻完畢才會核發。一般模式恆回傳 false。
        /// </summary>
        public bool RequestAssistToken(IEnemyTurnTaker taker)
        {
            if (!IsHardMode || taker == null || !_members.Contains(taker) || !taker.CanHoldToken) return false;
            if (AssistHolder == taker) return true;
            if (AssistHolder != null || Holder == null || Holder == taker) return false;
            if (!_attackStarted || _timeSincePrimaryAttackStart + 1e-4f < AssistMinOffsetSeconds) return false;
            if (_assistCooldownLeft > 0f) return false;

            // 掩護者若還排在主攻隊伍，會在掩護途中被發到主攻擊權卻無法出招，讓全隊空等。
            _queue.Remove(taker);
            AssistHolder = taker;
            _assistHoldTime = 0f;
            return true;
        }

        /// <summary>歸還困難模式遠程掩護槽並進入掩護冷卻。</summary>
        public void ReleaseAssistToken(IEnemyTurnTaker taker)
        {
            if (AssistHolder == taker) ClearAssistHolder(true);
        }

        /// <summary>撤回申請（例如距離拉遠、改做其他事）。</summary>
        public void CancelRequest(IEnemyTurnTaker taker)
        {
            _queue.Remove(taker);
        }

        /// <summary>持有者開始出招前搖：停止「未出招」逾時計時，改以出招保底計時。</summary>
        public void NotifyAttackStarted(IEnemyTurnTaker taker)
        {
            if (Holder != taker || _attackStarted) return;
            _attackStarted = true;
            _holdTime = 0f;
            _timeSincePrimaryAttackStart = 0f;
        }

        /// <summary>出招結束，自行歸還主攻擊權。</summary>
        public void ReleaseToken(IEnemyTurnTaker taker)
        {
            if (Holder == taker) ClearHolder(false);
        }

        /// <summary>每幀推進：檢查持有者與掩護槽是否失能或逾時，並發給下一隻。</summary>
        public void Tick(float deltaTime)
        {
            float dt = Math.Max(0f, deltaTime);
            if (_assistCooldownLeft > 0f) _assistCooldownLeft = Math.Max(0f, _assistCooldownLeft - dt);

            if (Holder != null)
            {
                _holdTime += dt;
                if (_attackStarted) _timeSincePrimaryAttackStart += dt;
                float limit = _attackStarted ? MaxAttackHold : TokenTimeout;
                if (!Holder.CanHoldToken || _holdTime > limit) ClearHolder(true);
            }
            else if (_gapLeft > 0f)
            {
                _gapLeft = Math.Max(0f, _gapLeft - dt);
            }

            if (AssistHolder != null)
            {
                _assistHoldTime += dt;
                if (!AssistHolder.CanHoldToken || _assistHoldTime > MaxAttackHold) ClearAssistHolder(true);
            }

            TryGrant();
        }

        /// <summary>戰鬥結束：清空所有狀態。</summary>
        public void Clear()
        {
            _members.Clear();
            _queue.Clear();
            Holder = null;
            AssistHolder = null;
            _holdTime = 0f;
            _gapLeft = 0f;
            _attackStarted = false;
            _timeSincePrimaryAttackStart = 0f;
            _assistHoldTime = 0f;
            _assistCooldownLeft = 0f;
        }

        private void ClearHolder(bool revoked)
        {
            IEnemyTurnTaker previous = Holder;
            Holder = null;
            _holdTime = 0f;
            _attackStarted = false;
            _timeSincePrimaryAttackStart = 0f;
            _gapLeft = EffectiveHandoffGap;
            if (revoked && previous != null) TokenRevoked?.Invoke(previous);
        }

        private void ClearAssistHolder(bool applyCooldown)
        {
            AssistHolder = null;
            _assistHoldTime = 0f;
            if (applyCooldown) _assistCooldownLeft = AssistCooldownSeconds;
        }

        private void TryGrant()
        {
            if (Holder != null || _gapLeft > 0f) return;
            for (int i = 0; i < _queue.Count; i++)
            {
                IEnemyTurnTaker candidate = _queue[i];
                if (candidate == null || !candidate.CanHoldToken) continue;
                _queue.RemoveAt(i);
                Holder = candidate;
                _holdTime = 0f;
                _attackStarted = false;
                _timeSincePrimaryAttackStart = 0f;
                TokenGranted?.Invoke(candidate);
                return;
            }
        }
    }
}
