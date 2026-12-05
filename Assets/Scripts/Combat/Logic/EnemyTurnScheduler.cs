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
    /// 同一時間只有一隻敵人持有攻擊權，申請者依先來後到排隊。
    /// 持有者進入硬直／暈眩，或取得後超過 <see cref="TokenTimeout"/> 仍未開始出招，強制回收並轉交下一隻；
    /// 出招後超過 <see cref="MaxAttackHold"/> 仍未歸還也會回收（保底，避免 AI 漏還造成全場罰站）。
    /// 歸還或回收後隔 <see cref="HandoffGap"/> 秒才發給下一隻，讓出招節奏可讀。
    /// </summary>
    public sealed class EnemyTurnScheduler
    {
        private readonly List<IEnemyTurnTaker> _members = new List<IEnemyTurnTaker>();
        private readonly List<IEnemyTurnTaker> _queue = new List<IEnemyTurnTaker>();
        private float _holdTime;
        private float _gapLeft;
        private bool _attackStarted;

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
        /// <summary>轉交間隔（秒）。</summary>
        public float HandoffGap { get; }
        /// <summary>目前持有者；沒有時為 null。</summary>
        public IEnemyTurnTaker Holder { get; private set; }
        /// <summary>目前排隊數（不含持有者）。</summary>
        public int QueueCount => _queue.Count;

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
        }

        /// <summary>是否持有攻擊權。</summary>
        public bool HasToken(IEnemyTurnTaker taker) => taker != null && Holder == taker;

        /// <summary>申請攻擊權（重複申請不會重複排隊）；回傳目前是否持有。</summary>
        public bool RequestToken(IEnemyTurnTaker taker)
        {
            if (taker == null || !_members.Contains(taker)) return false;
            if (Holder == taker) return true;
            if (!_queue.Contains(taker)) _queue.Add(taker);
            TryGrant();
            return Holder == taker;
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
        }

        /// <summary>出招結束，自行歸還攻擊權。</summary>
        public void ReleaseToken(IEnemyTurnTaker taker)
        {
            if (Holder == taker) ClearHolder(false);
        }

        /// <summary>每幀推進：檢查持有者是否失能或逾時，並發給下一隻。</summary>
        public void Tick(float deltaTime)
        {
            float dt = Math.Max(0f, deltaTime);
            if (Holder != null)
            {
                _holdTime += dt;
                float limit = _attackStarted ? MaxAttackHold : TokenTimeout;
                if (!Holder.CanHoldToken || _holdTime > limit) ClearHolder(true);
            }
            else if (_gapLeft > 0f)
            {
                _gapLeft = Math.Max(0f, _gapLeft - dt);
            }
            TryGrant();
        }

        /// <summary>戰鬥結束：清空所有狀態。</summary>
        public void Clear()
        {
            _members.Clear();
            _queue.Clear();
            Holder = null;
            _holdTime = 0f;
            _gapLeft = 0f;
            _attackStarted = false;
        }

        private void ClearHolder(bool revoked)
        {
            IEnemyTurnTaker previous = Holder;
            Holder = null;
            _holdTime = 0f;
            _attackStarted = false;
            _gapLeft = HandoffGap;
            if (revoked && previous != null) TokenRevoked?.Invoke(previous);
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
                TokenGranted?.Invoke(candidate);
                return;
            }
        }
    }
}
