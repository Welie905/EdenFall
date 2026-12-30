using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 精英敵人的困難模式「戰鬥大腦」：看玩家動作反應、依習慣加權選招、閃避、盾反、架勢崩潰、激怒。
    /// 招式與權重在 <see cref="EliteDuelRules"/>；出招流程、架勢、閱讀玩家是共用零件（<c>Logic/DuelLogic.cs</c>）；
    /// 本檔只負責把它們接到移動、判定框、攻擊權與表現（<see cref="DuelistCue"/>）。
    /// </summary>
    public sealed partial class EliteEnemyAI
    {
        private enum DuelState { Neutral, Move, Evade, EvadeRecovery, Counter, CounterRecovery, Enrage }

        private const int NoMove = -1;
        private const int GroundLayerMask = 1 << 10; // Battle2D：牆與地面

        [Header("困難模式：招式表（順序同 EliteDuelMove）")]
        [SerializeField, Tooltip("每一招的前搖、判定、倍率、距離與破綻。")]
        private DuelMove[] duelMoves = EliteDuelRules.CreateMoves();

        [Header("困難模式：架勢")]
        [SerializeField, Tooltip("架勢上限。")]
        private float postureMax = 100f;

        [SerializeField, Tooltip("多久沒被打才開始回復（秒）。")]
        private float postureRegenDelay = 1.8f;

        [SerializeField, Tooltip("每秒回復的架勢。")]
        private float postureRegen = 14f;

        [SerializeField, Tooltip("普攻命中累積的架勢。")]
        private float postureLight = 8f;

        [SerializeField, Tooltip("蓄力重擊命中（含被盾擋下）累積的架勢。")]
        private float postureHeavy = 24f;

        [SerializeField, Tooltip("玩家完美格擋累積的架勢。")]
        private float postureParry = 24f;

        [SerializeField, Tooltip("打在破綻上的架勢倍率。")]
        private float posturePunishMultiplier = 1.5f;

        [SerializeField, Tooltip("被盾擋下（或硬換血）的普攻架勢倍率：亂砍崩不了他，要靠完美格擋與抓破綻。")]
        private float postureGuardedMultiplier = 0.4f;

        [SerializeField, Tooltip("架勢崩潰的暈眩秒數（盾放下，正面蓄力可破甲）。")]
        private float postureBreakStun = 2.2f;

        [Header("困難模式：反應與節奏")]
        [SerializeField, Tooltip("看到玩家動作的反應時間（秒）。")]
        private float reactionTime = 0.2f;

        [SerializeField, Tooltip("玩家連續按住格擋多久算「龜縮」（秒）。")]
        private float turtleTime = 0.8f;

        [SerializeField, Tooltip("玩家習慣的淡忘半衰期（秒）。")]
        private float habitHalfLife = 6f;

        [SerializeField, Tooltip("兩招之間的思考間隔（最短, 最長；秒）。")]
        private Vector2 thinkPause = new Vector2(0.05f, 0.4f);

        [SerializeField, Tooltip("轉身延遲倍率（相對 turnDelay）。")]
        private float duelTurnScale = 0.3f;

        [SerializeField, Tooltip("困難模式移動速度倍率。")]
        private float duelSpeedMultiplier = 1.6f;

        [SerializeField, Range(0f, 1f), Tooltip("玩家提早閃避時，收住這一刀等他落地的機率。")]
        private float dodgeCatchChance = 0.85f;

        [SerializeField, Range(0f, 1f), Tooltip("收招時直接接下一招的機率（激怒後另加 0.2）。")]
        private float chainChance = 0.45f;

        [SerializeField, Tooltip("一口氣最多額外接幾招；之後一定露出破綻。")]
        private int maxChain = 2;

        [Header("困難模式：舉盾格擋")]
        [SerializeField, Range(0f, 1f), Tooltip("舉盾時正面普攻的傷害倍率。")]
        private float guardDamageScale = 0.15f;

        [SerializeField, Range(0f, 1f), Tooltip("出手途中（收招破綻以外）正面普攻的傷害倍率：硬換血不划算。破甲後失效。")]
        private float swingDamageScale = 0.4f;

        [SerializeField, Tooltip("擋下幾刀後彈開反擊（最少, 最多）。")]
        private Vector2Int guardHitsToRiposte = new Vector2Int(2, 3);

        [Header("困難模式：閃避與盾反")]
        [SerializeField, Tooltip("後撤閃避距離（公尺）。")]
        private float evadeDistance = 2.8f;

        [SerializeField, Tooltip("閃避秒數（期間無敵）。")]
        private float evadeDuration = 0.28f;

        [SerializeField, Tooltip("閃避落地後的破綻秒數。")]
        private float evadeRecovery = 0.22f;

        [SerializeField, Tooltip("閃避冷卻秒數。")]
        private float evadeCooldown = 2.4f;

        [SerializeField, Tooltip("盾反架勢維持秒數。")]
        private float counterDuration = 0.9f;

        [SerializeField, Tooltip("盾反沒人上鉤時的破綻秒數。")]
        private float counterRecovery = 0.45f;

        [SerializeField, Tooltip("盾反冷卻秒數。")]
        private float counterCooldown = 3.5f;

        [Header("困難模式：激怒")]
        [SerializeField, Range(0f, 1f), Tooltip("HP 低於此比例（或被破甲）時激怒。")]
        private float enrageHpFraction = 0.5f;

        [SerializeField, Tooltip("激怒演出秒數（不攻擊）。")]
        private float enrageDuration = 0.6f;

        [SerializeField, Tooltip("激怒後思考間隔與閃避冷卻的倍率。")]
        private float enragedTempo = 0.7f;

        private readonly DuelMoveRunner _runner = new DuelMoveRunner();
        private readonly float[] _weights = new float[System.Enum.GetValues(typeof(EliteDuelMove)).Length];
        private readonly float[] _moveCooldowns = new float[System.Enum.GetValues(typeof(EliteDuelMove)).Length];
        private PostureMeter _posture;
        private PlayerReader _reader;
        private MovePicker _picker;
        private DuelistCue _cue;
        private CombatStateMachine _watched;
        private bool _dueling;
        private DuelState _duelState;
        private float _duelTime;
        private float _pause;
        private float _evadeCooldownLeft;
        private float _counterCooldownLeft;
        private float _spacing = 2.4f;
        private float _spacingLeft;
        private float _recentHitsLeft;
        private int _recentHits;
        private int _handledIntent;
        private int _queuedMove = NoMove;
        private float _queueLeft;
        private int _guardedHits;
        private int _guardLimit = 2;
        private int _chain;
        private int _landed;
        private bool _catchesDodge;
        private bool _counterTriggered;
        private bool _enraged;

        /// <summary>招式開始時觸發（供量測工具統計招式變化）。</summary>
        public event System.Action<EliteDuelMove> DuelMoveStarted;
        /// <summary>每一下判定前 <see cref="DuelMoveRunner.FlashLead"/> 秒觸發（參數為是否紅光）。</summary>
        public event System.Action<bool> DuelStrikeIncoming;
        /// <summary>閃避開始時觸發。</summary>
        public event System.Action DuelEvaded;
        /// <summary>架勢崩潰時觸發。</summary>
        public event System.Action PostureBroken;

        // 沒在破綻中：普攻不會打斷他。
        private bool IsExposed => _duelState == DuelState.EvadeRecovery || _duelState == DuelState.CounterRecovery
                                  || (_duelState == DuelState.Move && _runner.Phase == DuelPhase.Recovery);

        private void AwakeDuel()
        {
            _posture = new PostureMeter(postureMax, postureRegenDelay, postureRegen);
            _reader = new PlayerReader(reactionTime, turtleTime, habitHalfLife);
            _picker = new MovePicker(() => Random.value);
            Self.HitReceived += HandleDuelHit;
            Self.Parried += HandleDuelParried;
        }

        private void DestroyDuel()
        {
            if (_watched != null) _watched.HitResolved -= HandleStrikeResolved;
            if (Self == null) return;
            Self.HitReceived -= HandleDuelHit;
            Self.Parried -= HandleDuelParried;
        }

        // ------------------------------------------------------------------ 每幀

        private void ThinkDuel(float dt)
        {
            if (!_dueling) EnterDuel();
            if (!IsHardMode && _duelState == DuelState.Neutral)
            {
                ExitDuel();
                return;
            }

            _posture.Tick(dt);
            _cue.SetPosture(_posture.Normalized);
            if (TargetCombat != null) _reader.Tick(dt, TargetCombat.Brain.State);
            if (_evadeCooldownLeft > 0f) _evadeCooldownLeft -= dt;
            if (_counterCooldownLeft > 0f) _counterCooldownLeft -= dt;
            if (_recentHitsLeft > 0f && (_recentHitsLeft -= dt) <= 0f) _recentHits = 0;
            for (int i = 0; i < _moveCooldowns.Length; i++) _moveCooldowns[i] -= dt;
            Self.ResistsFlinch = !IsExposed;
            bool guarding = _duelState == DuelState.Counter || (_duelState == DuelState.Neutral && Self.ShieldRaised);
            Self.FrontGuardScale = Self.ArmorBroken || Self.IsStunned || IsExposed ? 1f
                : guarding ? guardDamageScale
                : _duelState == DuelState.Move ? swingDamageScale : 1f;
            if (!Self.CanAct || Target == null) return;

            _duelTime += dt;
            switch (_duelState)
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
                    _cue.Recover();
                    EnterDuelState(DuelState.EvadeRecovery);
                    break;
                case DuelState.EvadeRecovery:
                    Self.Move(0f);
                    if (_duelTime >= evadeRecovery) EnterDuelState(DuelState.Neutral);
                    break;
                case DuelState.Counter:
                    Self.Move(0f);
                    FaceTargetNow();
                    if (_counterTriggered)
                    {
                        _cue.Stance(false);
                        EnterDuelState(DuelState.Neutral);
                        BeginMove(EliteDuelMove.Riposte);
                    }
                    else if (_duelTime >= counterDuration)
                    {
                        _cue.Stance(false);
                        _cue.Recover();
                        EnterDuelState(DuelState.CounterRecovery);
                    }
                    break;
                case DuelState.CounterRecovery:
                    if (_duelTime < counterRecovery) break;
                    ReleaseAttackToken();
                    Rest();
                    break;
                case DuelState.Enrage:
                    Self.Move(0f);
                    if (_duelTime < enrageDuration) break;
                    Rest();
                    Queue((int)(InRange(EliteDuelMove.Flurry, Mathf.Abs(DeltaXToTarget)) ? EliteDuelMove.Flurry : EliteDuelMove.PassingSlash));
                    break;
            }
        }

        private void EnterDuel()
        {
            _dueling = true;
            if (_cue == null)
            {
                _cue = gameObject.AddComponent<DuelistCue>();
                _cue.Build(Self);
            }
            _cue.enabled = true;
            if (_watched == null && TargetCombat != null)
            {
                _watched = TargetCombat;
                _watched.HitResolved += HandleStrikeResolved;
            }
            Rest();
        }

        private void ExitDuel()
        {
            _dueling = false;
            _queuedMove = NoMove;
            Self.ResistsFlinch = false;
            Self.FrontGuardScale = 1f;
            Self.ParryStaggers = true;
            _cue.enabled = false;
        }

        // ------------------------------------------------------------------ 對峙：反應、選招、走位

        private void TickNeutral(float dt)
        {
            float dx = DeltaXToTarget;
            float distance = Mathf.Abs(dx);

            if (!_enraged && (Self.ArmorBroken || Self.Hp <= Self.Data.MaxHp * enrageHpFraction))
            {
                _enraged = true;
                _cue.Enrage();
                BattleEvents.RaiseEnemyCue(EnemyCueEvent.HardBossOverpressure);
                EnterDuelState(DuelState.Enrage);
                return;
            }

            // 真的吃到兩刀就閃開，不讓玩家用同一招一直磨。
            if (_recentHits >= 2 && TryEvade(_enraged, _enraged ? (int)EliteDuelMove.Backhand : (int)EliteDuelMove.Lunge)) return;

            if (_turn.Tick(dt, dx, duelTurnScale))
            {
                Self.SetFacing(_turn.Facing);
                if (InRange(EliteDuelMove.Backhand, distance) && Random.value < 0.8f && BeginOrQueue(EliteDuelMove.Backhand)) return;
            }
            if (_turn.IsTurning)
            {
                Self.Move(0f); // 繞背窗口
                return;
            }

            if (_queuedMove != NoMove)
            {
                // 攻擊權剛交還時要等交接間隔，期間保留這一招。
                if (BeginMove((EliteDuelMove)_queuedMove)) return;
                if ((_queueLeft -= dt) <= 0f) _queuedMove = NoMove;
            }

            EliteDuelContext context = BuildContext(distance);
            if (_reader.Perceived != PlayerIntent.None && _reader.Serial != _handledIntent)
            {
                _handledIntent = _reader.Serial;
                if (React(EliteDuelRules.React(_reader.Perceived, context, Random.value))) return;
            }

            _pause -= dt;
            if (_pause <= 0f)
            {
                if (BeginPickedMove(context)) return;
                _spacing = 1.4f; // 沒有招搆得到：舉盾逼近
                _spacingLeft = 0.5f;
            }
            Footwork(dt, dx, distance);
        }

        private bool BeginPickedMove(in EliteDuelContext context)
        {
            for (int i = 0; i < _weights.Length; i++)
            {
                var move = (EliteDuelMove)i;
                _weights[i] = _moveCooldowns[i] <= 0f && InRange(move, context.Distance) ? EliteDuelRules.Weight(move, context) : 0f;
            }
            int pick = _picker.Pick(_weights);
            return pick != NoMove && BeginMove((EliteDuelMove)pick);
        }

        private EliteDuelContext BuildContext(float distance) => new EliteDuelContext
        {
            Distance = distance,
            Enraged = _enraged,
            HasShield = !Self.ArmorBroken,
            EvadeReady = _evadeCooldownLeft <= 0f,
            CounterReady = _counterCooldownLeft <= 0f,
            GuardHabit = _reader.GuardHabit,
            DodgeHabit = _reader.DodgeHabit,
            ParryHabit = _reader.ParryHabit,
        };

        private bool React(EliteReaction reaction)
        {
            switch (reaction)
            {
                case EliteReaction.Lunge: return BeginOrQueue(EliteDuelMove.Lunge);
                case EliteReaction.GuardCrush: return _moveCooldowns[(int)EliteDuelMove.GuardCrush] <= 0f && BeginOrQueue(EliteDuelMove.GuardCrush);
                case EliteReaction.Bash: return BeginOrQueue(EliteDuelMove.Bash);
                case EliteReaction.Twin: return BeginOrQueue(EliteDuelMove.Twin);
                case EliteReaction.EvadeBack: return TryEvade(false, Random.value < 0.6f ? (int)EliteDuelMove.Lunge : NoMove);
                case EliteReaction.EvadeBehind: return TryEvade(true, (int)EliteDuelMove.Backhand);
                case EliteReaction.Counter:
                    if (!RequestAttackToken()) return false;
                    NotifyAttackStarted();
                    _turn.CancelTurn();
                    _counterTriggered = false;
                    _counterCooldownLeft = counterCooldown;
                    _cue.Stance(true);
                    BattleEvents.RaiseEnemyCue(EnemyCueEvent.HardShieldBash);
                    EnterDuelState(DuelState.Counter);
                    return true;
                default: return false;
            }
        }

        // 不站樁：在逼近、對峙、拉開三種距離之間換節奏。
        private void Footwork(float dt, float dx, float distance)
        {
            _spacingLeft -= dt;
            if (_spacingLeft <= 0f)
            {
                float roll = Random.value;
                _spacing = roll < (_enraged ? 0.75f : 0.55f) ? 1.5f : roll < 0.88f ? 2.4f : 3.4f;
                _spacingLeft = Random.Range(0.5f, 1.2f);
            }
            float speed = moveSpeed * duelSpeedMultiplier;
            if (distance > _spacing + 0.2f) Self.Move(Mathf.Sign(dx) * speed * (distance > 4.5f ? 1.4f : 1f));
            else if (distance < _spacing - 0.4f) Self.Move(-Mathf.Sign(dx) * speed * 0.7f);
            else Self.Move(0f);
        }

        // ------------------------------------------------------------------ 出招

        private bool InRange(EliteDuelMove move, float distance)
        {
            DuelMove data = duelMoves[(int)move];
            return distance >= data.minRange && distance <= data.maxRange;
        }

        private bool BeginOrQueue(EliteDuelMove id)
        {
            if (BeginMove(id)) return true;
            Queue((int)id);
            return false;
        }

        private void Queue(int move)
        {
            _queuedMove = move;
            _queueLeft = 0.4f;
        }

        private bool BeginMove(EliteDuelMove id)
        {
            if (!RequestAttackToken()) return false;
            _queuedMove = NoMove;
            DuelMove move = duelMoves[(int)id];
            Self.Move(0f);
            _turn.CancelTurn();
            _shield.BeginAttack();
            ApplyShield();
            NotifyAttackStarted();
            _runner.Begin(move);
            _picker.Note((int)id);
            _moveCooldowns[(int)id] = move.cooldown;
            FaceTargetNow();
            EnterDuelState(DuelState.Move);
            Windup(_runner.Strike);
            if (id == EliteDuelMove.DoubleDash) BattleEvents.RaiseEnemyCue(EnemyCueEvent.HardDoubleDash);
            else if (id == EliteDuelMove.Bash) BattleEvents.RaiseEnemyCue(EnemyCueEvent.HardShieldBash);
            else if (move.strikes.Length > 1) BattleEvents.RaiseEnemyCue(EnemyCueEvent.HardComboTelegraph);
            DuelMoveStarted?.Invoke(id);
#if UNITY_EDITOR || DEBUG
            Debug.Log($"[EliteDuel] {move.name}（{move.strikes.Length} 下，距離 {Mathf.Abs(DeltaXToTarget):F1}m，看到 {_reader.Perceived}，t={Time.time:F2}）");
#endif
            return true;
        }

        private void TickMove(float dt)
        {
            bool aiming = _runner.Phase == DuelPhase.Startup && !_runner.HasFlashed;
            if (aiming) FaceTargetNow(); // 閃光前一直盯著玩家：太早閃到背後沒有用
            bool holdForDodge = aiming && _catchesDodge && !_runner.Strike.unblockable
                                && TargetCombat != null && TargetCombat.Brain.State == PlayerCombatState.Dodging;
            DuelSignal signal = _runner.Tick(dt, holdForDodge);
            switch (signal)
            {
                case DuelSignal.Flash:
                    if (!_runner.Strike.unblockable) _cue.Flash();
                    DuelStrikeIncoming?.Invoke(_runner.Strike.unblockable);
                    break;
                case DuelSignal.Strike:
                    DuelStrike strike = _runner.Strike;
                    Self.ParryStaggers = _runner.IsLastStrike;
                    Self.SetPassThrough(strike.passThrough);
                    _cue.Strike();
                    ActivateHitbox(strike.dashHitbox ? dashHitbox : slashHitbox, strike.damage, strike.unblockable);
                    break;
                case DuelSignal.NextStrike:
                    EndStrike();
                    Windup(_runner.Strike);
                    break;
                case DuelSignal.Recover:
                    EndStrike();
                    if (TryChain()) return;
                    _cue.Recover();
                    break;
                case DuelSignal.Finished:
                    FinishMove();
                    return;
            }

            // 這一下當場被彈反到架勢崩潰時，整招已經取消。
            if (_duelState != DuelState.Move) return;
            if (_runner.Phase != DuelPhase.Active)
            {
                Self.Move(0f);
                return;
            }
            // 突進貼到玩家就停，不推著玩家跑。
            bool reached = !_runner.Strike.passThrough && Mathf.Abs(DeltaXToTarget) < 0.95f;
            Self.Move(reached ? 0f : Self.Facing * _runner.Strike.lungeSpeed);
        }

        // 收招時直接接下一招，讓玩家不能每次都等固定的破綻；已經打中兩下就放過他。
        private bool TryChain()
        {
            if (_runner.Move.feint || _landed >= 2 || _chain >= maxChain) return false;
            if (Random.value >= chainChance + (_enraged ? 0.2f : 0f)) return false;
            float dx = DeltaXToTarget;
            bool behind = dx * Self.Facing < 0f && InRange(EliteDuelMove.Backhand, Mathf.Abs(dx));
            if (!(behind ? BeginMove(EliteDuelMove.Backhand) : BeginPickedMove(BuildContext(Mathf.Abs(dx))))) return false;
            _chain++;
            return true;
        }

        private void Windup(DuelStrike strike)
        {
            _cue.Windup();
            _catchesDodge = Random.value < dodgeCatchChance;
            if (strike.unblockable && telegraph != null) telegraph.Begin(strike.startup);
        }

        private void EndStrike()
        {
            if (slashHitbox != null) slashHitbox.Deactivate();
            if (dashHitbox != null) dashHitbox.Deactivate();
            if (telegraph != null) telegraph.End();
            Self.SetPassThrough(false);
            Self.ParryStaggers = true;
        }

        private void FinishMove()
        {
            // 假動作不交還攻擊權，立刻接招：騙到格擋就踢，否則用最快的招。
            if (_picker.Last == (int)EliteDuelMove.Feint
                && BeginMove(_reader.Perceived == PlayerIntent.Turtling ? EliteDuelMove.GuardCrush : EliteDuelMove.Bash)) return;
            _shield.EndAttack();
            ReleaseAttackToken();
            Rest();
        }

        // 回到對峙並決定下一次出手前的停頓。
        private void Rest()
        {
            _pause = Random.Range(thinkPause.x, thinkPause.y) * (_enraged ? enragedTempo : 1f);
            _chain = 0;
            _landed = 0;
            _cue.Relax();
            EnterDuelState(DuelState.Neutral);
        }

        // ------------------------------------------------------------------ 閃避

        private bool TryEvade(bool behind, int followUp)
        {
            if (_evadeCooldownLeft > 0f) return false;
            float dx = DeltaXToTarget;
            int toTarget = dx >= 0f ? 1 : -1;
            float throughDistance = Mathf.Abs(dx) + 1.4f;
            if (!behind && IsWalled(-toTarget, evadeDistance)) behind = true;
            if (behind && IsWalled(toTarget, throughDistance))
            {
                if (IsWalled(-toTarget, evadeDistance)) return false;
                behind = false;
                followUp = NoMove;
            }
            _evadeCooldownLeft = evadeCooldown * (_enraged ? enragedTempo : 1f);
            _recentHits = 0;
            Queue(followUp);
            _turn.CancelTurn();
            _cue.Evade();
            Self.Evade(behind ? toTarget : -toTarget, behind ? throughDistance : evadeDistance, evadeDuration);
            EnterDuelState(DuelState.Evade);
            DuelEvaded?.Invoke();
            return true;
        }

        private bool IsWalled(int direction, float distance)
        {
            Vector2 origin = (Vector2)transform.position + Vector2.up * 0.9f;
            return Physics2D.Raycast(origin, Vector2.right * direction, distance + 0.5f, GroundLayerMask);
        }

        // ------------------------------------------------------------------ 受擊、彈反、架勢

        private void HandleDuelHit(EnemyHitReport hit)
        {
            if (!_dueling) return;
            if (hit.Guarded)
            {
                _cue.Guard();
                if (_duelState == DuelState.Neutral && ++_guardedHits >= _guardLimit)
                {
                    _guardedHits = 0;
                    _guardLimit = Random.Range(guardHitsToRiposte.x, guardHitsToRiposte.y + 1);
                    Queue((int)EliteDuelMove.Riposte);
                }
            }
            else
            {
                _recentHits++;
                _recentHitsLeft = 2.5f;
            }
            if (_duelState == DuelState.Counter && !hit.FromBehind) _counterTriggered = true;
            AddPosture((hit.Heavy ? postureHeavy : postureLight) * (hit.Guarded ? postureGuardedMultiplier : IsExposed || hit.FromBehind ? posturePunishMultiplier : 1f));
        }

        private void HandleDuelParried(ICombatant _)
        {
            if (!_dueling) return;
            _reader.NoteParry();
            AddPosture(postureParry);
        }

        private void HandleStrikeResolved(HitOutcome outcome, AttackInfo info)
        {
            if (_dueling && outcome == HitOutcome.Hit && info.Source as Object == Self && ++_landed >= 2) _runner.CutShort();
        }

        private void AddPosture(float amount)
        {
            if (Self.IsStunned || !_posture.Add(amount)) return;
            Self.Stun(postureBreakStun); // 會觸發 OnInterrupted → InterruptDuel
            _cue.Broken(postureBreakStun);
            BattleEvents.RaiseEnemyCue(EnemyCueEvent.HardShieldBash);
            if (CoreServices.TryGet(out IHitStopService hitStop)) hitStop.Request(0.12f, 0.05f);
            PostureBroken?.Invoke();
#if UNITY_EDITOR || DEBUG
            Debug.Log($"[EliteDuel] 架勢崩潰！{postureBreakStun:F1}s（t={Time.time:F2}）");
#endif
        }

        // 被打斷：判定框、紅光與攻擊權由 OnInterrupted／EnemyBrainBase 先處理。
        private void InterruptDuel()
        {
            _runner.Cancel();
            _queuedMove = NoMove;
            Self.SetPassThrough(false);
            Self.ParryStaggers = true;
            _shield.EndAttack();
            _cue.Stance(false);
            Rest();
        }

        private void FaceTargetNow()
        {
            FaceTarget();
            _turn.SnapTo(Self.Facing);
        }

        private void EnterDuelState(DuelState state)
        {
            _duelState = state;
            _duelTime = 0f;
        }
    }
}
