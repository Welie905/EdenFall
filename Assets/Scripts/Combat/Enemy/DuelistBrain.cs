using System;
using EdenFall.Core;
using UnityEngine;
using Random = UnityEngine.Random;

namespace EdenFall.Combat
{
    /// <summary>
    /// 困難模式「戰鬥大腦」的共用流程：對峙走位 → 看玩家動作反應或加權選招 → 播放招式（追蹤、抓閃避、連招）→ 破綻；
    /// 另含閃避與架勢崩潰。各敵人只提供招式表、權重、反應與判定框（見 <c>EliteEnemyAI.Duel.cs</c>、<c>BossController.Duel.cs</c>）。
    /// 一般模式不會進入這裡。
    /// </summary>
    public abstract class DuelistBrain : EnemyBrainBase
    {
        private enum DuelState { Neutral, Move, Evade, EvadeRecovery, Special }

        /// <summary>沒有招式。</summary>
        protected const int NoMove = -1;

        private const int GroundLayerMask = 1 << 10; // Battle2D：牆與地面

        private readonly DuelMoveRunner _runner = new DuelMoveRunner();
        private float[] _weights;
        private float[] _moveCooldowns;
        private PostureMeter _posture;
        private MovePicker _picker;
        private CombatStateMachine _watched;
        private DuelState _state;
        private float _pause;
        private float _evadeCooldownLeft;
        private float _spacing = 2.4f;
        private float _spacingLeft;
        private float _recentHitsLeft;
        private int _handledIntent;
        private int _queuedMove = NoMove;
        private float _queueLeft;
        private int _chain;
        private int _landed;
        private bool _catchesDodge;

        /// <summary>招式開始時觸發（供量測工具統計招式變化）。</summary>
        public event Action<DuelMove> DuelMoveStarted;
        /// <summary>每一下判定前 <see cref="DuelMoveRunner.FlashLead"/> 秒觸發。</summary>
        public event Action<DuelMove, DuelStrike> DuelStrikeIncoming;
        /// <summary>閃避開始時觸發。</summary>
        public event Action DuelEvaded;
        /// <summary>架勢崩潰時觸發。</summary>
        public event Action PostureBroken;

        // ------------------------------------------------------------------ 各敵人提供

        /// <summary>節奏與架勢數值。</summary>
        protected abstract DuelTuning Tuning { get; }
        /// <summary>招式表。</summary>
        protected abstract DuelMove[] Moves { get; }
        /// <summary>紅光預警（可為 null）。</summary>
        protected abstract TelegraphController Telegraph { get; }
        /// <summary>一般模式的移動速度（困難再乘 <see cref="DuelTuning.speedMultiplier"/>）。</summary>
        protected abstract float BaseMoveSpeed { get; }
        /// <summary>主動選招的權重（距離與冷卻已先過濾）。</summary>
        protected abstract float MoveWeight(int move, float distance);
        /// <summary>看到玩家動作後反應；有動作時回傳 true。</summary>
        protected abstract bool React(PlayerIntent intent, float distance, float roll);
        /// <summary>打出一下（開判定框或發射投射物）。</summary>
        protected abstract void OpenStrike(DuelStrike strike);
        /// <summary>關閉所有判定框。</summary>
        protected abstract void CloseStrikes();

        /// <summary>玩家繞到背後時的回身招。</summary>
        protected virtual int BackMove => NoMove;
        /// <summary>慢半拍的招：玩家抓到回身招的節奏時改用它。</summary>
        protected virtual int DelayedMove => NoMove;
        /// <summary>假動作收手後接的招。</summary>
        protected virtual int FeintFollowUp => NoMove;
        /// <summary>停頓與閃避冷卻的倍率（越小越急）。</summary>
        protected virtual float Tempo => 1f;
        /// <summary>收招時直接接下一招的機率。</summary>
        protected virtual float ChainChance => Tuning.chainChance;
        /// <summary>選擇貼近距離的機率。</summary>
        protected virtual float PressChance => 0.55f;
        /// <summary>前搖時間倍率（閃光前有效，閃光後的預警長度固定）。</summary>
        protected virtual float StartupScale => 1f;
        /// <summary>突進時貼到玩家就停的距離（公尺）。</summary>
        protected virtual float ContactDistance => 0.95f;
        /// <summary>身體半寬（公尺，閃避判斷牆面與穿身用）。</summary>
        protected virtual float BodyHalfWidth => 0.5f;
        /// <summary>現在挨普攻是否不中斷。組長與 Boss 只有破綻中會中斷；小怪較好打，見各自覆寫。</summary>
        protected virtual bool ShrugsOffHits => !IsExposed;
        /// <summary>隊友（或投射物）剛打中玩家時，自己至少再等多久才主動出手（秒）；避免一群人接力把玩家打到死。</summary>
        protected virtual float GroupMercy => 0f;
        /// <summary>特殊狀態是否算破綻。</summary>
        protected virtual bool SpecialExposed => false;

        /// <summary>取得出手的機會；回傳是否輪到自己（遠程小怪可改用掩護槽）。</summary>
        protected virtual bool TakeTurn() => RequestAttackToken();
        /// <summary>每幀（含暈眩中）更新，早於行動。</summary>
        protected virtual void OnDuelFrame(float dt) { }
        /// <summary>對峙開始處理前；回傳 true 代表這一幀已有動作。</summary>
        protected virtual bool BeforeNeutral(float dt, float distance) => false;
        /// <summary>特殊狀態（盾反、激怒等）每幀更新。</summary>
        protected virtual void TickSpecial(float dt) { }
        /// <summary>開始出招。</summary>
        protected virtual void OnMoveBegan() { }
        /// <summary>一輪進攻結束或被打斷。</summary>
        protected virtual void OnMoveEnded() { }
        /// <summary>面向玩家之後。</summary>
        protected virtual void OnFaced() { }
        /// <summary>受擊後（尚未累積架勢）。</summary>
        protected virtual void OnDuelHit(EnemyHitReport hit) { }
        /// <summary>架勢崩潰後。</summary>
        protected virtual void OnPostureBroken() { }
        /// <summary>切回一般模式時。</summary>
        protected virtual void OnDuelExited() { }
        /// <summary>出招提示音。</summary>
        protected virtual EnemyCueEvent? CueFor(int move) => Moves[move].strikes.Length > 1 ? EnemyCueEvent.HardComboTelegraph : (EnemyCueEvent?)null;
        /// <summary>這次受擊累積多少架勢。</summary>
        protected virtual float PostureFor(EnemyHitReport hit) =>
            (hit.Heavy ? Tuning.postureHeavy : Tuning.postureLight) * (IsExposed || hit.FromBehind ? Tuning.posturePunishMultiplier : 1f);

        // ------------------------------------------------------------------ 子類別可讀的狀態

        /// <summary>是否由戰鬥大腦接管。</summary>
        protected bool Dueling { get; private set; }
        /// <summary>閱讀玩家。</summary>
        protected PlayerReader Reader { get; private set; }
        /// <summary>佔位表現。</summary>
        protected DuelistCue Cue { get; private set; }
        /// <summary>目前狀態經過的秒數。</summary>
        protected float StateTime { get; private set; }
        /// <summary>最近真的吃到幾刀（被盾擋下的不算）。</summary>
        protected int RecentHits { get; private set; }
        /// <summary>閃避是否就緒。</summary>
        protected bool EvadeReady => _evadeCooldownLeft <= 0f;
        /// <summary>是否在對峙。</summary>
        protected bool InNeutral => _state == DuelState.Neutral;
        /// <summary>是否在出招。</summary>
        protected bool InMove => _state == DuelState.Move;
        /// <summary>是否在特殊狀態。</summary>
        protected bool InSpecial => _state == DuelState.Special;
        /// <summary>是否露出破綻（普攻可打斷、架勢加倍）。</summary>
        protected bool IsExposed => _state == DuelState.EvadeRecovery || (InMove && _runner.Phase == DuelPhase.Recovery) || (InSpecial && SpecialExposed);

        /// <summary>玩家在背後時該用哪一招：不連續用同一招回身，免得被抓到節奏無限躲。</summary>
        protected int BackAnswer => _picker.Last == BackMove && DelayedMove != NoMove ? DelayedMove : BackMove;
        /// <summary>是否有預定要出的招（例如轉階段亮相）。</summary>
        protected bool HasQueuedMove => _queuedMove != NoMove;

        /// <summary>招式是否冷卻完畢。</summary>
        protected bool IsReady(int move) => _moveCooldowns[move] <= 0f;

        /// <summary>距離是否適合這一招。</summary>
        protected bool InRange(int move, float distance) => distance >= Moves[move].minRange && distance <= Moves[move].maxRange;

        // ------------------------------------------------------------------ 生命週期（子類別呼叫）

        /// <summary>子類別 Awake 時呼叫。</summary>
        protected void AwakeDuel()
        {
            _weights = new float[Moves.Length];
            _moveCooldowns = new float[Moves.Length];
            _posture = new PostureMeter(Tuning.postureMax, Tuning.postureRegenDelay, Tuning.postureRegen);
            Reader = new PlayerReader(Tuning.reactionTime, Tuning.turtleTime, Tuning.habitHalfLife);
            _picker = new MovePicker(() => Random.value);
            Self.HitReceived += HandleDuelHit;
            Self.Parried += HandleDuelParried;
        }

        /// <summary>子類別 OnDestroy 時呼叫。</summary>
        protected void DestroyDuel()
        {
            if (_watched != null) _watched.HitResolved -= HandleStrikeResolved;
            if (Self == null) return;
            Self.HitReceived -= HandleDuelHit;
            Self.Parried -= HandleDuelParried;
        }

        /// <summary>困難模式每幀更新；切回一般模式時，等目前這招結束才放手。</summary>
        protected void ThinkDuel(float dt)
        {
            if (!Dueling) EnterDuel();
            if (!IsHardMode && InNeutral)
            {
                ExitDuel();
                return;
            }

            _posture.Tick(dt);
            Cue.SetPosture(_posture.Normalized);
            if (TargetCombat != null) Reader.Tick(dt, TargetCombat.Brain.State);
            if (_evadeCooldownLeft > 0f) _evadeCooldownLeft -= dt;
            if (_recentHitsLeft > 0f && (_recentHitsLeft -= dt) <= 0f) RecentHits = 0;
            for (int i = 0; i < _moveCooldowns.Length; i++) _moveCooldowns[i] -= dt;
            Self.ResistsFlinch = ShrugsOffHits;
            OnDuelFrame(dt);
            if (!Self.CanAct || Target == null) return;

            StateTime += dt;
            switch (_state)
            {
                case DuelState.Neutral:
                    TickNeutral(dt);
                    break;
                case DuelState.Move:
                    TickMove(dt);
                    break;
                case DuelState.Evade:
                    if (Self.IsEvading) break;
                    FaceTargetNow();
                    Cue.Recover();
                    Enter(DuelState.EvadeRecovery);
                    break;
                case DuelState.EvadeRecovery:
                    Self.Move(0f);
                    if (StateTime >= Tuning.evadeRecovery) Enter(DuelState.Neutral);
                    break;
                case DuelState.Special:
                    Self.Move(0f);
                    TickSpecial(dt);
                    break;
            }
        }

        /// <summary>被打斷：取消招式並回到對峙。</summary>
        protected void InterruptDuel()
        {
            _runner.Cancel();
            _queuedMove = NoMove;
            EndStrike();
            OnMoveEnded();
            Cue.Stance(false);
            Rest();
        }

        /// <summary>進入特殊狀態（由 <see cref="TickSpecial"/> 更新）。</summary>
        protected void EnterSpecial() => Enter(DuelState.Special);

        /// <summary>回到對峙並決定下一次出手前的停頓。</summary>
        protected void Rest()
        {
            _pause = Random.Range(Tuning.thinkPause.x, Tuning.thinkPause.y) * Tempo;
            _chain = 0;
            _landed = 0;
            Cue.Relax();
            Enter(DuelState.Neutral);
        }

        private void EnterDuel()
        {
            Dueling = true;
            if (Cue == null)
            {
                Cue = gameObject.AddComponent<DuelistCue>();
                Cue.Build(Self);
            }
            Cue.enabled = true;
            if (_watched == null && TargetCombat != null)
            {
                _watched = TargetCombat;
                _watched.HitResolved += HandleStrikeResolved;
            }
            Rest();
        }

        private void ExitDuel()
        {
            Dueling = false;
            _queuedMove = NoMove;
            Self.ResistsFlinch = false;
            Self.ParryStaggers = true;
            Cue.enabled = false;
            OnDuelExited();
        }

        private void Enter(DuelState state)
        {
            _state = state;
            StateTime = 0f;
        }

        // ------------------------------------------------------------------ 對峙：反應、選招、走位

        private void TickNeutral(float dt)
        {
            float dx = DeltaXToTarget;
            float distance = Mathf.Abs(dx);
            if (BeforeNeutral(dt, distance)) return;

            if (_queuedMove != NoMove)
            {
                // 攻擊權剛交還時要等交接間隔，期間保留這一招。
                if (BeginMove(_queuedMove)) return;
                if ((_queueLeft -= dt) <= 0f) _queuedMove = NoMove;
            }

            if (Reader.Perceived != PlayerIntent.None && Reader.Serial != _handledIntent)
            {
                _handledIntent = Reader.Serial;
                if (React(Reader.Perceived, distance, Random.value)) return;
            }

            _pause -= dt;
            if (_pause <= 0f)
            {
                if (BeginPickedMove(distance)) return;
                _spacing = 1.4f; // 沒有招搆得到：逼近
                _spacingLeft = 0.5f;
            }
            Footwork(dt, dx, distance);
        }

        private bool BeginPickedMove(float distance)
        {
            for (int i = 0; i < _weights.Length; i++)
            {
                _weights[i] = IsReady(i) && InRange(i, distance) ? MoveWeight(i, distance) : 0f;
            }
            int pick = _picker.Pick(_weights);
            return pick != NoMove && BeginMove(pick);
        }

        /// <summary>對峙走位。預設不站樁：在逼近、對峙、拉開三種距離之間換節奏。</summary>
        protected virtual void Footwork(float dt, float dx, float distance)
        {
            _spacingLeft -= dt;
            if (_spacingLeft <= 0f)
            {
                float roll = Random.value;
                _spacing = roll < PressChance ? 1.5f : roll < 0.88f ? 2.4f : 3.4f;
                _spacingLeft = Random.Range(0.5f, 1.2f);
            }
            float speed = BaseMoveSpeed * Tuning.speedMultiplier;
            float spacing = _spacing + ContactDistance - 0.95f; // 大體型站遠一點
            if (distance > spacing + 0.2f) Self.Move(Mathf.Sign(dx) * speed * (distance > 4.5f ? 1.4f : 1f));
            else if (distance < spacing - 0.4f) Self.Move(-Mathf.Sign(dx) * speed * 0.7f);
            else Self.Move(0f);
        }

        // ------------------------------------------------------------------ 出招

        /// <summary>立刻出招；拿不到攻擊權時短暫保留這一招。</summary>
        protected bool BeginOrQueue(int move)
        {
            if (BeginMove(move)) return true;
            Queue(move);
            return false;
        }

        /// <summary>下次對峙時優先出這一招。</summary>
        protected void Queue(int move)
        {
            _queuedMove = move;
            _queueLeft = 0.4f;
        }

        /// <summary>出招；需要攻擊權。</summary>
        protected bool BeginMove(int id)
        {
            if (!TakeTurn()) return false;
            _queuedMove = NoMove;
            DuelMove move = Moves[id];
            Self.Move(0f);
            OnMoveBegan();
            if (HasAttackToken) NotifyAttackStarted(); // 掩護射擊不佔主攻的計時
            _runner.Begin(move);
            _picker.Note(id);
            _moveCooldowns[id] = move.cooldown;
            FaceTargetNow();
            Enter(DuelState.Move);
            Windup(_runner.Strike);
            EnemyCueEvent? cue = CueFor(id);
            if (cue.HasValue) BattleEvents.RaiseEnemyCue(cue.Value);
            DuelMoveStarted?.Invoke(move);
#if UNITY_EDITOR || DEBUG
            Debug.Log($"[Duel] {Self.Data.DisplayName} {move.name}（{move.strikes.Length} 下，距離 {Mathf.Abs(DeltaXToTarget):F1}m，看到 {Reader.Perceived}，t={Time.time:F2}）");
#endif
            return true;
        }

        private void TickMove(float dt)
        {
            bool aiming = _runner.Phase == DuelPhase.Startup && !_runner.HasFlashed;
            if (aiming) FaceTargetNow(); // 閃光前一直盯著玩家：太早閃到背後沒有用
            bool holdForDodge = aiming && _catchesDodge && !_runner.Strike.unblockable && IsPlayerSlipping();
            switch (_runner.Tick(aiming ? dt / StartupScale : dt, holdForDodge))
            {
                case DuelSignal.Flash:
                    if (!_runner.Strike.unblockable) Cue.Flash();
                    DuelStrikeIncoming?.Invoke(_runner.Move, _runner.Strike);
                    break;
                case DuelSignal.Strike:
                    DuelStrike strike = _runner.Strike;
                    Self.ParryStaggers = _runner.IsLastStrike;
                    Self.SetPassThrough(strike.passThrough);
                    Cue.Strike();
                    OpenStrike(strike);
                    break;
                case DuelSignal.NextStrike:
                    EndStrike();
                    Windup(_runner.Strike);
                    break;
                case DuelSignal.Recover:
                    EndStrike();
                    if (TryChain()) return;
                    Cue.Recover();
                    break;
                case DuelSignal.Finished:
                    FinishMove();
                    return;
            }

            // 這一下當場被彈反到架勢崩潰時，整招已經取消。
            if (!InMove) return;
            if (_runner.Phase != DuelPhase.Active)
            {
                Self.Move(0f);
                return;
            }
            // 突進貼到玩家就停，不推著玩家跑。
            bool reached = !_runner.Strike.passThrough && Mathf.Abs(DeltaXToTarget) < ContactDistance;
            Self.Move(reached ? 0f : Self.Facing * _runner.Strike.lungeSpeed);
        }

        // 玩家正在閃避，或（會抓跳躍的敵人）還在高處：這時出手只會落空。
        private bool IsPlayerSlipping()
        {
            if (TargetCombat != null && TargetCombat.Brain.State == PlayerCombatState.Dodging) return true;
            return Tuning.catchesJump && Target.position.y - transform.position.y > 0.9f;
        }

        // 收招時直接接下一招，讓玩家不能每次都等固定的破綻；已經打中兩下就放過他。
        private bool TryChain()
        {
            if (_runner.Move.feint || _landed >= 2 || _chain >= Tuning.maxChain || Random.value >= ChainChance) return false;
            float dx = DeltaXToTarget;
            float distance = Mathf.Abs(dx);
            bool behind = BackMove != NoMove && dx * Self.Facing < 0f && InRange(BackMove, distance);
            if (!(behind ? BeginMove(BackAnswer) : BeginPickedMove(distance))) return false;
            _chain++;
            return true;
        }

        private void Windup(DuelStrike strike)
        {
            Cue.Windup(strike.kind == DuelStrikeKind.Ground);
            _catchesDodge = Random.value < Tuning.dodgeCatchChance;
            if (!strike.unblockable) return;
            if (Telegraph == null)
            {
                Cue.Warn(true);
                return;
            }
            Telegraph.Begin((strike.startup - DuelMoveRunner.FlashLead) * StartupScale + DuelMoveRunner.FlashLead);
        }

        private void EndStrike()
        {
            CloseStrikes();
            Cue.Warn(false);
            if (Telegraph != null) Telegraph.End();
            Self.SetPassThrough(false);
            Self.ParryStaggers = true;
        }

        private void FinishMove()
        {
            // 假動作不交還攻擊權，立刻接招。
            if (Moves[_picker.Last].feint && FeintFollowUp != NoMove && BeginMove(FeintFollowUp)) return;
            OnMoveEnded();
            ReleaseAttackToken();
            Rest();
        }

        // ------------------------------------------------------------------ 閃避

        /// <summary>閃避：後撤，或穿到玩家背後；後面是牆時自動改另一邊。</summary>
        protected bool TryEvade(bool behind, int followUp)
        {
            if (!EvadeReady) return false;
            float dx = DeltaXToTarget;
            int toTarget = dx >= 0f ? 1 : -1;
            float throughDistance = Mathf.Abs(dx) + 0.9f + BodyHalfWidth;
            if (!behind && IsWalled(-toTarget, Tuning.evadeDistance)) behind = true;
            if (behind && IsWalled(toTarget, throughDistance))
            {
                if (IsWalled(-toTarget, Tuning.evadeDistance)) return false;
                behind = false;
                followUp = NoMove;
            }
            _evadeCooldownLeft = Tuning.evadeCooldown * Tempo;
            RecentHits = 0;
            Queue(followUp);
            Cue.Evade();
            Self.Evade(behind ? toTarget : -toTarget, behind ? throughDistance : Tuning.evadeDistance, Tuning.evadeDuration);
            Enter(DuelState.Evade);
            DuelEvaded?.Invoke();
            return true;
        }

        /// <summary>往這個方向走這麼遠會不會撞牆。</summary>
        protected bool IsWalled(int direction, float distance)
        {
            Vector2 origin = (Vector2)transform.position + Vector2.up * 0.9f;
            return Physics2D.Raycast(origin, Vector2.right * direction, distance + BodyHalfWidth, GroundLayerMask);
        }

        // ------------------------------------------------------------------ 受擊、彈反、架勢

        private void HandleDuelHit(EnemyHitReport hit)
        {
            if (!Dueling) return;
            if (hit.Guarded)
            {
                Cue.Guard();
            }
            else
            {
                RecentHits++;
                _recentHitsLeft = 2.5f;
            }
            OnDuelHit(hit);
            AddPosture(PostureFor(hit));
        }

        private void HandleDuelParried(ICombatant _)
        {
            if (!Dueling) return;
            Reader.NoteParry();
            AddPosture(Tuning.postureParry);
        }

        private void HandleStrikeResolved(HitOutcome outcome, AttackInfo info)
        {
            if (!Dueling || outcome != HitOutcome.Hit) return;
            if (info.Source as UnityEngine.Object != Self) _pause = Mathf.Max(_pause, GroupMercy);
            else if (++_landed >= 2) _runner.CutShort();
        }

        private void AddPosture(float amount)
        {
            if (Self.IsStunned || !_posture.Add(amount)) return;
            Self.Stun(Tuning.postureBreakStun); // 會觸發 OnInterrupted → InterruptDuel
            Cue.Broken(Tuning.postureBreakStun);
            BattleEvents.RaiseEnemyCue(EnemyCueEvent.HardShieldBash);
            if (CoreServices.TryGet(out IHitStopService hitStop)) hitStop.Request(0.12f, 0.05f);
            OnPostureBroken();
            PostureBroken?.Invoke();
#if UNITY_EDITOR || DEBUG
            Debug.Log($"[Duel] {Self.Data.DisplayName} 架勢崩潰！{Tuning.postureBreakStun:F1}s（t={Time.time:F2}）");
#endif
        }

        /// <summary>立刻面向玩家。</summary>
        protected void FaceTargetNow()
        {
            FaceTarget();
            OnFaced();
        }
    }
}
