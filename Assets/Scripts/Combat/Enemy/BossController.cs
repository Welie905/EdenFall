using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 汽水怪 Boss AI（一般模式 12 狀態；困難模式 18 狀態）：
    /// - 一般模式：一階段拍擊／單發噴吐／紅光衝撞 → 半血咆哮 → 二階段 3 發扇形＋紅光氣泡爆裂＋間隔縮短 20%。
    /// - 困難模式新增：
    ///   1) 快慢變奏二連拍（<c>SlamComboStartup / SlamComboActive</c>），彈反任一拍照樣打斷霸體；
    ///   2) 噴吐升級：一階段 2 發交錯、二階段 3+2 兩波扇形（<c>SpitWaveGap / SpitWaveTwo</c>）；
    ///   3) 二階段紅光連攜（<c>ComboBubbleTelegraph</c>）：衝撞後接縮短前搖的氣泡爆裂，結尾送 1.6s 大破綻；
    ///   4) 水閥門博弈：乾燥且站進就緒閥門區時，主動衝撞或噴吐脫離；
    ///   5) 25% 殘血過壓（<c>OverpressureRoar</c>）：短咆哮 0.8s，前搖再快 10%、每 2 招必出紅光；
    ///   6) 技巧正向獎賞：完美格擋拍擊或反彈噴吐命中 Boss 時，延長淋濕 +1.5s。
    /// 純邏輯在 <see cref="BossPhaseTracker"/>、<see cref="BossMoveSelector"/>、<see cref="HardBossRules"/>。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossController : EnemyBrainBase
    {
        private enum State
        {
            Idle,
            SlamStartup, SlamActive, SlamRecovery,
            SlamComboStartup, SlamComboActive,
            SpitStartup, SpitWaveGap, SpitWaveTwo, SpitRecovery,
            ChargeTelegraph, ChargeActive, ChargeRecovery,
            BubbleTelegraph, ComboBubbleTelegraph, BubbleActive, BubbleRecovery,
            OverpressureRoar,
        }

        [Header("參照")]
        [SerializeField, Tooltip("拍擊判定框（一般攻擊）。")]
        private Hitbox2D slamHitbox;

        [SerializeField, Tooltip("衝撞判定框（紅光，衝撞期間持續開啟）。")]
        private Hitbox2D chargeHitbox;

        [SerializeField, Tooltip("氣泡爆裂判定框（紅光地面衝擊波：寬而低，站在地上會被打到，跳起來可躲過）。")]
        private Hitbox2D bubbleHitbox;

        [SerializeField, Tooltip("紅光預警驅動（衝撞、氣泡爆裂共用；可留空：只是看不到預警）。")]
        private TelegraphController telegraph;

        [SerializeField, Tooltip("汽水噴吐的投射物 Prefab（與遠程小怪共用 EnemyProjectile2D）。")]
        private EnemyProjectile2D projectilePrefab;

        [SerializeField, Tooltip("噴吐發射點相對 Root 的偏移（朝右時；朝左自動鏡像）。")]
        private Vector2 muzzleOffset = new Vector2(1.0f, 0.4f);

        [SerializeField, Tooltip("咆哮期間播放的提示（可留空）。")]
        private CombatCue roarCue;

        [Header("階段（docs/02 §4.3）")]
        [SerializeField, Tooltip("HP 小於等於此值時轉第二階段。")]
        private int phaseTwoHpThreshold = 150;

        [SerializeField, Tooltip("轉階段咆哮秒數（演出，不造成傷害）。")]
        private float roarDuration = 1.5f;

        [SerializeField, Tooltip("第二階段出招間隔倍率（0.8 = 縮短 20%）。")]
        private float phaseTwoIntervalMultiplier = 0.8f;

        [Header("移動與節奏")]
        [SerializeField, Tooltip("靠近目標的移動速度（公尺／秒）。")]
        private float moveSpeed = 1.8f;

        [SerializeField, Tooltip("每招結束後到下一招的間隔秒數（第二階段乘上階段倍率）。")]
        private float attackInterval = 1.2f;

        [SerializeField, Tooltip("一般招（拍擊、噴吐）出滿幾次後，下一招優先紅光招（0 = 不強制）。")]
        private int normalMovesBeforeRed = 3;

        [Header("拍擊（近戰，一般攻擊）")]
        [SerializeField, Tooltip("拍擊 Atk 倍率。")]
        private float slamDamageMultiplier = 1.0f;

        [SerializeField, Tooltip("進入拍擊的距離（公尺，水平）。")]
        private float slamRange = 1.8f;

        [SerializeField, Tooltip("拍擊前搖秒數（淋濕時 ÷0.75）。")]
        private float slamStartup = 0.6f;

        [SerializeField, Tooltip("拍擊判定秒數。")]
        private float slamActive = 0.15f;

        [SerializeField, Tooltip("拍擊後搖秒數。")]
        private float slamRecovery = 0.8f;

        [Header("汽水噴吐（投射物，一般攻擊）")]
        [SerializeField, Tooltip("噴吐 Atk 倍率。")]
        private float spitDamageMultiplier = 0.8f;

        [SerializeField, Tooltip("噴吐最遠距離（超過就先靠近，公尺，水平）。")]
        private float spitMaxRange = 9f;

        [SerializeField, Tooltip("噴吐前搖秒數（淋濕時 ÷0.75）。")]
        private float spitStartup = 0.7f;

        [SerializeField, Tooltip("噴吐後搖秒數。")]
        private float spitRecovery = 0.7f;

        [SerializeField, Tooltip("噴吐冷卻秒數。")]
        private float spitCooldown = 3f;

        [SerializeField, Tooltip("第二階段扇形噴吐各發的角度（度，0 = 水平，正值往上）；第一階段只發水平 1 發。")]
        private float[] phaseTwoSpreadAngles = { 12f, 0f, -12f };

        [Header("衝撞（紅光，不可格擋）")]
        [SerializeField, Tooltip("衝撞 Atk 倍率。")]
        private float chargeDamageMultiplier = 1.3f;

        [SerializeField, Tooltip("紅光預警秒數（站定閃爍，淋濕時 ÷0.75）。")]
        private float chargeTelegraphDuration = 0.9f;

        [SerializeField, Tooltip("衝撞速度（公尺／秒；淋濕時移速倍率也會套用）。")]
        private float chargeSpeed = 8f;

        [SerializeField, Tooltip("衝撞距離（公尺；以未淋濕速度換算衝撞秒數）。")]
        private float chargeDistance = 6f;

        [SerializeField, Tooltip("衝撞後搖秒數（主要的輸出窗口）。")]
        private float chargeRecovery = 1.4f;

        [SerializeField, Tooltip("衝撞冷卻秒數。")]
        private float chargeCooldown = 5f;

        [SerializeField, Tooltip("目標至少這麼遠才優先衝撞（公尺，水平）。")]
        private float chargeMinRange = 3f;

        [SerializeField, Tooltip("目標超過這個距離不衝撞（公尺，水平）。")]
        private float chargeMaxRange = 9f;

        [Header("氣泡爆裂（第二階段，紅光地面衝擊波）")]
        [SerializeField, Tooltip("氣泡爆裂 Atk 倍率。")]
        private float bubbleDamageMultiplier = 1.2f;

        [SerializeField, Tooltip("紅光預警秒數（淋濕時 ÷0.75）。")]
        private float bubbleTelegraphDuration = 1.0f;

        [SerializeField, Tooltip("衝擊波判定秒數（玩家需在這段時間內離地）。")]
        private float bubbleActive = 0.25f;

        [SerializeField, Tooltip("氣泡爆裂後搖秒數。")]
        private float bubbleRecovery = 1.2f;

        [SerializeField, Tooltip("氣泡爆裂冷卻秒數。")]
        private float bubbleCooldown = 6f;

        [SerializeField, Tooltip("目標在此距離內才會使用氣泡爆裂（衝擊波覆蓋範圍，公尺，水平）。")]
        private float bubbleMaxRange = 8f;

        [Header("困難模式進階參數（一般模式不啟用）")]
        [SerializeField, Tooltip("困難模式延遲二連拍第二拍前搖秒數（慢半拍變奏，可完美格擋打斷）。")]
        private float hardSlamComboStartup = 0.48f;

        [SerializeField, Tooltip("困難模式二階段衝撞接氣泡爆裂連攜的預警秒數。")]
        private float hardComboBubbleTelegraph = 0.65f;

        [SerializeField, Tooltip("困難模式 25% 殘血過壓短咆哮秒數。")]
        private float hardOverpressureRoarDuration = 0.8f;

        private BossPhaseTracker _tracker;
        private WaterValveMechanism[] _arenaValves = new WaterValveMechanism[0];
        private State _state = State.Idle;
        private float _stateTime;
        private float _attackCooldownLeft;
        private float _spitCooldownLeft;
        private float _chargeCooldownLeft;
        private float _bubbleCooldownLeft;
        private int _normalMovesSinceRed;
        private int _slamCount;
        private int _chargeCount;
        private bool _overpressureTriggered;
        private bool _lastBubbleWasCombo;

        /// <summary>目前階段（供 Debug 面板／HUD 讀取）。</summary>
        public BossPhase Phase => _tracker != null ? _tracker.Phase : BossPhase.One;

        /// <summary>困難模式是否已進入 25% 殘血過壓狀態。</summary>
        public bool IsOverpressured => IsHardMode && _overpressureTriggered;

        /// <inheritdoc />
        protected override void Awake()
        {
            base.Awake();
            _tracker = new BossPhaseTracker(phaseTwoHpThreshold, roarDuration, phaseTwoIntervalMultiplier);
            Self.Parried += HandleParried;
            Self.HitReceived += HandleHitReceived;
        }

        /// <inheritdoc />
        protected override void OnDestroy()
        {
            if (Self != null)
            {
                Self.Parried -= HandleParried;
                Self.HitReceived -= HandleHitReceived;
            }
            base.OnDestroy();
        }

        // 生成後第一幀（EnemyCombatant.Initialize 之後）向 HUD 回報起始階段並快取場內水閥門。
        private void Start()
        {
            PublishPhase();
            if (transform.parent != null)
            {
                _arenaValves = transform.parent.GetComponentsInChildren<WaterValveMechanism>(true);
            }
        }

        private void HandleParried(ICombatant _)
        {
            RewardSkillfulCounter("完美格擋拍擊");
        }

        private void HandleHitReceived(bool fromBehind, bool blockedByShield, bool fromReflectedProjectile)
        {
            if (fromReflectedProjectile) RewardSkillfulCounter("反彈噴吐命中");
        }

        private void RewardSkillfulCounter(string reason)
        {
            if (!IsHardMode) return;
            if (Self.ExtendWet(HardBossRules.ParryOrReflectWetBonusSeconds))
            {
                BattleEvents.RaiseEnemyCue(EnemyCueEvent.HardWetExtended);
#if UNITY_EDITOR || DEBUG
                Debug.Log($"[Boss] 困難技巧獎賞（{reason}）：淋濕延長 +{HardBossRules.ParryOrReflectWetBonusSeconds:F1}s！");
#endif
            }
        }

        /// <summary>以 Core 端鏡像發布目前階段給 HUD（<see cref="BattleEvents.BossPhaseChanged"/>）。</summary>
        private void PublishPhase()
        {
            BossHudPhase hudPhase = _tracker.Phase switch
            {
                BossPhase.Roar => BossHudPhase.Roar,
                BossPhase.Two => BossHudPhase.Two,
                _ => BossHudPhase.One,
            };
            BattleEvents.RaiseBossPhaseChanged(Self.HudId, hudPhase);
        }

        /// <inheritdoc />
        protected override void Think(float dt)
        {
            if (_attackCooldownLeft > 0f) _attackCooldownLeft -= dt;
            if (_spitCooldownLeft > 0f) _spitCooldownLeft -= dt;
            if (_chargeCooldownLeft > 0f) _chargeCooldownLeft -= dt;
            if (_bubbleCooldownLeft > 0f) _bubbleCooldownLeft -= dt;
            if (!Self.IsAlive || Target == null) return;

            // 霸體：出招中也會被扣血，所以每幀檢查轉階段，跨過門檻立刻中止目前招式並咆哮。
            if (_tracker.NotifyHp(Self.Hp)) BeginRoar();
            if (_tracker.Phase == BossPhase.Roar)
            {
                Self.Move(0f);
                if (_tracker.Tick(dt)) EndRoar();
                return;
            }

            // 困難模式 25% 殘血過壓短咆哮（僅觸發一次）
            int maxHp = Self.Data != null ? Self.Data.MaxHp : 300;
            if (!_overpressureTriggered && _tracker.Phase == BossPhase.Two && HardBossRules.IsOverpressureHp(IsHardMode, Self.Hp, maxHp))
            {
                BeginOverpressureRoar();
                return;
            }

            if (!Self.CanAct) return;

            _stateTime += dt;
            float startupScale = EffectiveStartupScale();
            switch (_state)
            {
                case State.Idle:
                    TickIdle();
                    break;

                // ---- 殘血過壓短咆哮（困難模式） ----
                case State.OverpressureRoar:
                    Self.Move(0f);
                    if (_stateTime >= hardOverpressureRoarDuration)
                    {
                        if (roarCue != null) roarCue.Stop();
                        _attackCooldownLeft = Mathf.Min(_attackCooldownLeft, attackInterval * 0.4f);
                        EnterState(State.Idle);
                    }
                    break;

                // ---- 拍擊與困難延遲二連拍 ----
                case State.SlamStartup:
                    Self.Move(0f);
                    if (_stateTime >= slamStartup * startupScale)
                    {
                        EnterState(State.SlamActive);
                        ActivateHitbox(slamHitbox, slamDamageMultiplier, false);
                    }
                    break;
                case State.SlamActive:
                    if (_stateTime >= slamActive)
                    {
                        if (slamHitbox != null) slamHitbox.Deactivate();
                        float dist = Mathf.Abs(DeltaXToTarget);
                        if (HardBossRules.ShouldChainSlamCombo(IsHardMode, _slamCount, dist, slamRange))
                        {
                            FaceTarget();
                            BattleEvents.RaiseEnemyCue(EnemyCueEvent.HardComboTelegraph);
                            EnterState(State.SlamComboStartup);
                        }
                        else
                        {
                            _slamCount++;
                            EnterState(State.SlamRecovery);
                        }
                    }
                    break;
                case State.SlamComboStartup:
                    Self.Move(0f);
                    if (_stateTime >= hardSlamComboStartup * startupScale)
                    {
                        EnterState(State.SlamComboActive);
                        ActivateHitbox(slamHitbox, slamDamageMultiplier * 1.1f, false);
                    }
                    break;
                case State.SlamComboActive:
                    if (_stateTime >= slamActive)
                    {
                        if (slamHitbox != null) slamHitbox.Deactivate();
                        _slamCount++;
                        EnterState(State.SlamRecovery);
                    }
                    break;
                case State.SlamRecovery:
                    if (_stateTime >= slamRecovery) FinishMove(false);
                    break;

                // ---- 汽水噴吐與困難兩波扇形 ----
                case State.SpitStartup:
                    Self.Move(0f);
                    if (_stateTime >= spitStartup * startupScale)
                    {
                        FireSpitWaveOne();
                        if (HardBossRules.ShouldFireSpitWaveTwo(IsHardMode, _tracker.IsPhaseTwoMoveset))
                        {
                            EnterState(State.SpitWaveGap);
                        }
                        else
                        {
                            EnterState(State.SpitRecovery);
                        }
                    }
                    break;
                case State.SpitWaveGap:
                    Self.Move(0f);
                    if (_stateTime >= HardBossRules.SpitWaveGapSeconds * Self.StartupTimeScale)
                    {
                        FaceTarget();
                        EnterState(State.SpitWaveTwo);
                    }
                    break;
                case State.SpitWaveTwo:
                    FireSpitAngles(HardBossRules.PhaseTwoHardWaveTwoAngles);
                    EnterState(State.SpitRecovery);
                    break;
                case State.SpitRecovery:
                    if (_stateTime >= spitRecovery)
                    {
                        _spitCooldownLeft = spitCooldown;
                        FinishMove(false);
                    }
                    break;

                // ---- 衝撞（紅光）與二階段紅光連攜 ----
                case State.ChargeTelegraph:
                    Self.Move(0f);
                    if (_stateTime >= chargeTelegraphDuration * startupScale)
                    {
                        EnterState(State.ChargeActive);
                        ActivateHitbox(chargeHitbox, chargeDamageMultiplier, true);
                    }
                    break;
                case State.ChargeActive:
                    Self.Move(Self.Facing * chargeSpeed);
                    if (_stateTime >= ChargeDuration)
                    {
                        Self.Move(0f);
                        if (chargeHitbox != null) chargeHitbox.Deactivate();
                        if (telegraph != null) telegraph.End();

                        if (HardBossRules.ShouldChainChargeToBubble(IsHardMode, _tracker.IsPhaseTwoMoveset, _chargeCount))
                        {
                            _chargeCount++;
                            _chargeCooldownLeft = chargeCooldown;
                            _lastBubbleWasCombo = true;
                            float comboTele = hardComboBubbleTelegraph * startupScale;
                            if (telegraph != null) telegraph.Begin(comboTele);
                            BattleEvents.RaiseEnemyCue(EnemyCueEvent.HardBossComboRed);
                            EnterState(State.ComboBubbleTelegraph);
#if UNITY_EDITOR || DEBUG
                            Debug.Log($"[Boss] 困難紅光連攜！衝撞接氣泡爆裂（預警 {comboTele:F2}s；先閃後跳；t={Time.time:F2}）");
#endif
                        }
                        else
                        {
                            _chargeCount++;
                            EnterState(State.ChargeRecovery);
                        }
                    }
                    break;
                case State.ChargeRecovery:
                    Self.Move(0f);
                    if (_stateTime >= chargeRecovery)
                    {
                        _chargeCooldownLeft = chargeCooldown;
                        FinishMove(true);
                    }
                    break;

                // ---- 氣泡爆裂（紅光地面衝擊波） ----
                case State.BubbleTelegraph:
                    Self.Move(0f);
                    if (_stateTime >= bubbleTelegraphDuration * startupScale)
                    {
                        EnterState(State.BubbleActive);
                        ActivateHitbox(bubbleHitbox, bubbleDamageMultiplier, true);
#if UNITY_EDITOR || DEBUG
                        Debug.Log($"[Boss] 氣泡爆裂！地面衝擊波判定 {bubbleActive:F2}s（跳躍躲過；t={Time.time:F2}）");
#endif
                    }
                    break;
                case State.ComboBubbleTelegraph:
                    Self.Move(0f);
                    if (_stateTime >= hardComboBubbleTelegraph * startupScale)
                    {
                        EnterState(State.BubbleActive);
                        ActivateHitbox(bubbleHitbox, bubbleDamageMultiplier, true);
                    }
                    break;
                case State.BubbleActive:
                    Self.Move(0f);
                    if (_stateTime >= bubbleActive)
                    {
                        if (bubbleHitbox != null) bubbleHitbox.Deactivate();
                        if (telegraph != null) telegraph.End();
                        EnterState(State.BubbleRecovery);
                    }
                    break;
                case State.BubbleRecovery:
                    float recovery = _lastBubbleWasCombo ? HardBossRules.ComboBubbleRecoverySeconds : bubbleRecovery;
                    if (_stateTime >= recovery)
                    {
                        _lastBubbleWasCombo = false;
                        _bubbleCooldownLeft = bubbleCooldown;
                        FinishMove(true);
                    }
                    break;
            }
        }

        private float EffectiveStartupScale()
        {
            float scale = Self.StartupTimeScale;
            if (IsOverpressured) scale *= HardBossRules.OverpressureStartupScale;
            return scale;
        }

        private float ChargeDuration => chargeSpeed > 0f ? Mathf.Max(0.05f, chargeDistance / chargeSpeed) : 0.05f;

        private void TickIdle()
        {
            FaceTarget();
            float dx = DeltaXToTarget;
            float distance = Mathf.Abs(dx);

            if (_attackCooldownLeft <= 0f && RequestAttackToken())
            {
                // 困難模式水閥門博弈：乾燥且站進就緒閥門潑水區時，優先衝撞脫離或噴吐逼退
                BossMove escape = HardBossRules.ChooseValveEscapeMove(
                    IsHardMode, Self.IsWet, IsInsideReadyValveZone(), _chargeCooldownLeft <= 0f, _spitCooldownLeft <= 0f);
                if (escape != BossMove.None)
                {
                    BeginMove(escape);
                    return;
                }

                int effectiveNormalsBeforeRed = IsOverpressured
                    ? HardBossRules.OverpressureNormalMovesBeforeRed
                    : normalMovesBeforeRed;

                var context = new BossMoveContext
                {
                    Distance = distance,
                    PhaseTwo = _tracker.IsPhaseTwoMoveset,
                    SlamRange = slamRange,
                    SpitMaxRange = spitMaxRange,
                    ChargeMinRange = chargeMinRange,
                    ChargeMaxRange = chargeMaxRange,
                    BubbleMaxRange = bubbleMaxRange,
                    SpitReady = _spitCooldownLeft <= 0f,
                    ChargeReady = _chargeCooldownLeft <= 0f,
                    BubbleReady = _bubbleCooldownLeft <= 0f,
                    NormalMovesSinceRed = _normalMovesSinceRed,
                    NormalMovesBeforeRed = effectiveNormalsBeforeRed,
                };
                BossMove move = BossMoveSelector.Choose(context);
                if (move != BossMove.None)
                {
                    BeginMove(move);
                    return;
                }
                Self.Move(Mathf.Sign(dx) * moveSpeed);
                return;
            }

            // 間隔中：太遠就慢慢靠近，近身則站定。
            if (distance > slamRange) Self.Move(Mathf.Sign(dx) * moveSpeed * 0.6f);
            else Self.Move(0f);
        }

        private bool IsInsideReadyValveZone()
        {
            if (_arenaValves == null || _arenaValves.Length == 0) return false;
            Vector2 pos = transform.position;
            for (int i = 0; i < _arenaValves.Length; i++)
            {
                WaterValveMechanism valve = _arenaValves[i];
                if (valve != null && valve.IsReady && valve.ContainsSplashPoint(pos)) return true;
            }
            return false;
        }

        private void BeginMove(BossMove move)
        {
            Self.Move(0f);
            NotifyAttackStarted();
            float scale = EffectiveStartupScale();
            switch (move)
            {
                case BossMove.Slam:
                    EnterState(State.SlamStartup);
                    LogMove("拍擊", slamDamageMultiplier, slamStartup * scale, false);
                    break;
                case BossMove.Spit:
                    EnterState(State.SpitStartup);
                    LogMove(_tracker.IsPhaseTwoMoveset ? (IsHardMode ? "汽水噴吐 3+2 兩波扇形" : $"汽水噴吐 ×{SpitCount} 扇形") : (IsHardMode ? "汽水噴吐 ×2 交錯" : "汽水噴吐"), spitDamageMultiplier, spitStartup * scale, false);
                    break;
                case BossMove.Charge:
                    EnterState(State.ChargeTelegraph);
                    if (telegraph != null) telegraph.Begin(chargeTelegraphDuration * scale);
                    LogMove("衝撞", chargeDamageMultiplier, chargeTelegraphDuration * scale, true);
                    break;
                case BossMove.BubbleBurst:
                    _lastBubbleWasCombo = false;
                    EnterState(State.BubbleTelegraph);
                    if (telegraph != null) telegraph.Begin(bubbleTelegraphDuration * scale);
                    LogMove("氣泡爆裂", bubbleDamageMultiplier, bubbleTelegraphDuration * scale, true);
                    break;
            }
        }

        private void FinishMove(bool wasRed)
        {
            if (wasRed) _normalMovesSinceRed = 0;
            else _normalMovesSinceRed++;
            float interval = attackInterval * _tracker.IntervalMultiplier;
            if (IsHardMode) interval *= 0.9f;
            _attackCooldownLeft = interval;
            ReleaseAttackToken();
            EnterState(State.Idle);
        }

        private int SpitCount => _tracker.IsPhaseTwoMoveset && phaseTwoSpreadAngles != null && phaseTwoSpreadAngles.Length > 0
            ? phaseTwoSpreadAngles.Length
            : 1;

        private void FireSpitWaveOne()
        {
            if (IsHardMode)
            {
                FireSpitAngles(_tracker.IsPhaseTwoMoveset
                    ? HardBossRules.PhaseTwoHardWaveOneAngles
                    : HardBossRules.PhaseOneHardAngles);
                return;
            }
            if (SpitCount == 1)
            {
                FireSpitAngles(null);
                return;
            }
            FireSpitAngles(phaseTwoSpreadAngles);
        }

        private void FireSpitAngles(float[] angles)
        {
            if (projectilePrefab == null || Self.Data == null)
            {
#if UNITY_EDITOR || DEBUG
                Debug.LogWarning("[Boss] 未指定噴吐投射物 Prefab 或 EnemyData，略過發射。", this);
#endif
                return;
            }
            int facing = Self.Facing;
            int attack = CalculateMoveAttack(spitDamageMultiplier);
            Vector3 origin = transform.position + new Vector3(muzzleOffset.x * facing, muzzleOffset.y, 0f);
            if (angles == null || angles.Length == 0)
            {
                Instantiate(projectilePrefab, origin, Quaternion.identity, transform.parent).Launch(attack, facing);
                return;
            }
            foreach (float angle in angles)
            {
                float rad = angle * Mathf.Deg2Rad;
                var heading = new Vector2(Mathf.Cos(rad) * facing, Mathf.Sin(rad));
                Instantiate(projectilePrefab, origin, Quaternion.identity, transform.parent).Launch(attack, heading);
            }
        }

        private void ActivateHitbox(Hitbox2D hitbox, float multiplier, bool unblockable)
        {
            if (hitbox == null || Self.Data == null) return;
            int attack = CalculateMoveAttack(multiplier);
            hitbox.Activate(new AttackInfo(Self, attack, false, unblockable), Self.Facing);
        }

        private void BeginRoar()
        {
            CancelCurrentMove();
            ReleaseAttackToken();
            if (roarCue != null) roarCue.Play();
            PublishPhase();
#if UNITY_EDITOR || DEBUG
            Debug.Log($"[Boss] HP {Self.Hp} ≤ {phaseTwoHpThreshold} → 轉階段咆哮 {roarDuration:F1}s（不造成傷害；t={Time.time:F2}）");
#endif
        }

        private void EndRoar()
        {
            if (roarCue != null) roarCue.Stop();
            PublishPhase();
            _attackCooldownLeft = Mathf.Min(_attackCooldownLeft, attackInterval * _tracker.IntervalMultiplier * 0.5f);
#if UNITY_EDITOR || DEBUG
            Debug.Log($"[Boss] 第二階段開始：噴吐升級、加入氣泡爆裂、出招間隔 ×{_tracker.IntervalMultiplier:F2}（t={Time.time:F2}）");
#endif
        }

        private void BeginOverpressureRoar()
        {
            _overpressureTriggered = true;
            CancelCurrentMove();
            ReleaseAttackToken();
            if (roarCue != null) roarCue.Play();
            BattleEvents.RaiseEnemyCue(EnemyCueEvent.HardBossOverpressure);
            EnterState(State.OverpressureRoar);
#if UNITY_EDITOR || DEBUG
            Debug.Log($"[Boss] 困難殘血過壓啟動（HP {Self.Hp} ≤ 25%）！前搖 ×{HardBossRules.OverpressureStartupScale:F2}、每 2 招必出紅光！");
#endif
        }

        private void CancelCurrentMove()
        {
            if (slamHitbox != null) slamHitbox.Deactivate();
            if (chargeHitbox != null) chargeHitbox.Deactivate();
            if (bubbleHitbox != null) bubbleHitbox.Deactivate();
            if (telegraph != null) telegraph.End(true);
            _lastBubbleWasCombo = false;
            EnterState(State.Idle);
        }

        private void EnterState(State state)
        {
            _state = state;
            _stateTime = 0f;
        }

        private void LogMove(string moveName, float multiplier, float startup, bool red)
        {
#if UNITY_EDITOR || DEBUG
            int attack = Self.Data != null ? CalculateMoveAttack(multiplier) : 0;
            string phase = IsOverpressured ? "過壓階段" : (_tracker.IsPhaseTwoMoveset ? "第二階段" : "第一階段");
            string wet = Self.IsWet ? $"［淋濕 剩 {Self.WetRemaining:F1}s］" : string.Empty;
            Debug.Log($"[Boss] {phase}｜{moveName}{(red ? "（紅光，不可格擋）" : string.Empty)} 前搖 {startup:F2}s，招式攻擊力 {attack}（×{multiplier:F1}）{wet}，HP {Self.Hp}（t={Time.time:F2}）");
#endif
        }

        /// <inheritdoc />
        protected override void OnInterrupted()
        {
            // 霸體下只有完美格擋（拍擊）與死亡會走到這裡。
            bool wasAttacking = _state != State.Idle && _state != State.OverpressureRoar;
            CancelCurrentMove();
            if (roarCue != null && (!Self.IsAlive || _tracker == null || _tracker.Phase != BossPhase.Roar)) roarCue.Stop();
            if (wasAttacking) _attackCooldownLeft = Mathf.Max(_attackCooldownLeft, attackInterval * 0.5f);
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 p = transform.position;
            Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.6f);
            Gizmos.DrawLine(p + Vector3.left * slamRange, p + Vector3.right * slamRange);
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.6f);
            Gizmos.DrawLine(p + Vector3.left * chargeMinRange + Vector3.up * 0.15f, p + Vector3.right * chargeMinRange + Vector3.up * 0.15f);
            Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.6f);
            Gizmos.DrawLine(p + Vector3.left * bubbleMaxRange + Vector3.down * 0.15f, p + Vector3.right * bubbleMaxRange + Vector3.down * 0.15f);
        }
    }
}
