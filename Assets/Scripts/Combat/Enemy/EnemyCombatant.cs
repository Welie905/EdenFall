using System;
using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 2D 敵人的戰鬥本體（Root）：持有 EnemyData 與執行期 HP、破甲、暈眩、硬直；
    /// 受擊時以 <see cref="CombatDamageCalculator"/> 計算傷害與破甲。行為由同物件上的 AI 元件決定（可替換）。
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [DisallowMultipleComponent]
    public sealed class EnemyCombatant : MonoBehaviour, ICombatant
    {
        [SerializeField, Tooltip("敵人數值；由 BattleTransitionManager 生成時覆寫，Prefab 上可留預設值方便單獨測試。")]
        private EnemyData data;

        [SerializeField, Tooltip("被普通攻擊命中時的硬直秒數。")]
        private float hitstunDuration = 0.3f;

        [SerializeField, Tooltip("被完美格擋彈反時的硬直秒數。")]
        private float parriedStunDuration = 0.6f;

        [SerializeField, Tooltip("翻轉面向的視覺子物件（碰撞體留在 Root）。")]
        private Transform visuals;

        [SerializeField, Tooltip("死亡後幾秒移除物件。")]
        private float despawnDelay = 0.6f;

        [SerializeField, Tooltip("淋濕時的移速倍率（docs/02 §5.1：0.75 = 降低 25%）。只有汽水系與 Boss 會淋濕。")]
        private float wetMoveSpeedMultiplier = 0.75f;

        [SerializeField, Tooltip("淋濕時的攻擊前搖動畫速率（docs/02 §5.1：0.75；前搖時間 = 原時間 ÷ 速率）。")]
        private float wetStartupRate = 0.75f;

        [SerializeField, Tooltip("穿身期間不碰撞的圖層（困難模式包夾時穿過玩家與隊友；預設 Player2D＋Enemy2D）。")]
        private LayerMask passThroughLayers = (1 << 11) | (1 << 12);

        private static readonly Collider2D[] s_overlaps = new Collider2D[8];

        private Rigidbody2D _rb;
        private Collider2D _body;
        private bool _passThroughWanted;
        private bool _passingThrough;
        private Collider2D[] _colliders;
        private float _stunLeft;
        private float _hitstunLeft;
        private float _knockbackLeft;
        private float _knockbackSpeed;
        private float _evadeLeft;
        private float _evadeSpeed;
        private WetStatus _wet;

        // HUD 用的敵人編號來源；Domain Reload 關閉，於 SubsystemRegistration 歸零。
        private static int s_nextHudId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => s_nextHudId = 0;

        /// <summary>死亡時觸發。</summary>
        public event Action<EnemyCombatant> Died;

        /// <summary>被攻擊命中或彈反時觸發（AI 用來中斷出招）。Boss（霸體）被一般命中時不觸發。</summary>
        public event Action Interrupted;

        /// <summary>淋濕狀態改變時觸發（true = 開始淋濕、false = 變乾）。重觸發重置倒數不會再次觸發。</summary>
        public event Action<bool> WetChanged;

        /// <summary>存活受擊時觸發，供高階 AI 讀招反制與獎賞。</summary>
        public event Action<EnemyHitReport> HitReceived;

        /// <summary>被玩家完美格擋彈反時觸發。</summary>
        public event Action<ICombatant> Parried;

        /// <summary>本次執行期內唯一的敵人編號（<see cref="EnemyHudStatus.EnemyId"/>）。</summary>
        public int HudId { get; private set; }
        /// <summary>敵人數值。</summary>
        public EnemyData Data => data;
        /// <summary>目前 HP。</summary>
        public int Hp { get; private set; }
        /// <summary>是否已永久破甲。</summary>
        public bool ArmorBroken { get; private set; }
        /// <summary>是否暈眩中。</summary>
        public bool IsStunned => _stunLeft > 0f;
        /// <summary>是否受擊硬直中。</summary>
        public bool IsInHitstun => _hitstunLeft > 0f;
        /// <summary>是否被擊退中。</summary>
        public bool IsKnockedBack => _knockbackLeft > 0f;
        /// <summary>出招中不被一般命中打斷（困難模式 AI 設定；暈眩仍有效）。預設 false。</summary>
        public bool ResistsFlinch { get; set; }
        /// <summary>正面普攻的傷害倍率（困難模式 AI 舉盾格擋時調低）。預設 1 = 不格擋。</summary>
        public float FrontGuardScale { get; set; } = 1f;
        /// <summary>這次攻擊被完美格擋時是否硬直；連段中間的攻擊設為 false。預設 true。</summary>
        public bool ParryStaggers { get; set; } = true;
        /// <summary>是否閃避中（無敵、穿身）。</summary>
        public bool IsEvading => _evadeLeft > 0f;
        /// <summary>翻轉面向的視覺子物件。</summary>
        public Transform Visuals => visuals;
        /// <summary>精英舉盾中（Phase 3 由 EliteEnemyAI 設定；Phase 2 恆為 false）。</summary>
        public bool ShieldRaised { get; set; }
        /// <summary>是否淋濕中（docs/02 §5.1）。</summary>
        public bool IsWet => Wet.IsWet;
        /// <summary>淋濕剩餘秒數（0 = 乾燥）。</summary>
        public float WetRemaining => Wet.Remaining;
        /// <summary>前搖時間倍率（乾燥 1；淋濕 ÷0.75）：AI 計算出招前搖與紅光預警秒數時乘上此值。</summary>
        public float StartupTimeScale => Wet.StartupTimeScale;
        /// <summary>是否會淋濕（汽水系或 Boss）。</summary>
        public bool CanGetWet => data != null && (data.IsSoda || data.Tier == EnemyTier.Boss);
        /// <summary>霸體：Boss 被一般攻擊與蓄力命中時不硬直、不中斷出招（只有完美格擋能打斷）。</summary>
        public bool HasSuperArmor => data != null && data.Tier == EnemyTier.Boss;

        private WetStatus Wet => _wet ??= new WetStatus(wetMoveSpeedMultiplier, wetStartupRate);

        /// <inheritdoc />
        public CombatTeam Team => CombatTeam.Enemy;
        /// <inheritdoc />
        public bool IsAlive => Hp > 0;
        /// <inheritdoc />
        public int Facing { get; private set; } = -1;
        /// <inheritdoc />
        public Transform Root => transform;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _rb.freezeRotation = true;
            _body = GetComponent<Collider2D>();
            _colliders = GetComponentsInChildren<Collider2D>();
            HudId = ++s_nextHudId;
            if (data != null) Hp = data.MaxHp;
            SetFacing(Facing);
        }

        /// <summary>生成後設定數值（BattleTransitionManager 呼叫）。</summary>
        public void Initialize(EnemyData enemyData)
        {
            if (enemyData != null) data = enemyData;
            Hp = data != null ? data.MaxHp : 1;
            ArmorBroken = false;
            _stunLeft = 0f;
            _hitstunLeft = 0f;
            ClearWet();
            PublishHudStatus();
        }

        /// <summary>
        /// 施加【淋濕】<paramref name="duration"/> 秒（水閥門呼叫）：只對汽水系與 Boss 生效；重觸發重置倒數、不疊加。
        /// 回傳是否生效。
        /// </summary>
        public bool ApplyWet(float duration)
        {
            if (!IsAlive || !CanGetWet || duration <= 0f) return false;
            bool started = Wet.Apply(duration);
#if UNITY_EDITOR || DEBUG
            Debug.Log($"[Wet] {data.DisplayName} {(started ? "淋濕" : "淋濕重置")} {duration:F1}s（有效護甲 {CombatDamageCalculator.EffectiveDefense(data.Defense, ArmorBroken, true)}、移速 ×{Wet.MoveSpeedMultiplier:F2}、前搖 ×{Wet.StartupTimeScale:F2}；t={Time.time:F2}）");
#endif
            if (started) WetChanged?.Invoke(true);
            PublishHudStatus();
            return true;
        }

        /// <summary>延長目前淋濕秒數（困難模式彈反／反彈命中獎賞）；乾燥時不生效。</summary>
        public bool ExtendWet(float extraSeconds, float maxRemaining = 12f)
        {
            if (!IsAlive || !CanGetWet || !Wet.Extend(extraSeconds, maxRemaining)) return false;
#if UNITY_EDITOR || DEBUG
            Debug.Log($"[Wet] {data.DisplayName} 淋濕延長 +{extraSeconds:F1}s（剩 {Wet.Remaining:F1}s；t={Time.time:F2}）");
#endif
            PublishHudStatus();
            return true;
        }

        /// <summary>立即清除淋濕（死亡、戰後）。</summary>
        public void ClearWet()
        {
            if (_wet != null && _wet.Clear())
            {
                WetChanged?.Invoke(false);
                PublishHudStatus();
            }
        }

        /// <summary>把目前 HP／破甲／淋濕以純資料快照發布給 HUD（<see cref="BattleEvents.EnemyStatusChanged"/>）。</summary>
        private void PublishHudStatus()
        {
            if (data == null) return;
            int effectiveDef = CombatDamageCalculator.EffectiveDefense(data.Defense, ArmorBroken, IsWet);
            BattleEvents.RaiseEnemyStatusChanged(new EnemyHudStatus(HudId, data.DisplayName, data.Tier, Hp, data.MaxHp, ArmorBroken, IsWet, WetRemaining, effectiveDef));
        }

        /// <summary>設定面向（+1 右、-1 左），只翻轉 Visuals。</summary>
        public void SetFacing(int facing)
        {
            Facing = facing >= 0 ? 1 : -1;
            if (visuals != null)
            {
                Vector3 scale = visuals.localScale;
                scale.x = Mathf.Abs(scale.x) * Facing;
                visuals.localScale = scale;
            }
        }

        /// <summary>進入暈眩（先制暈眩、破甲暈眩）；Boss 免疫由判定端處理。</summary>
        public void Stun(float duration)
        {
            if (!IsAlive || duration <= 0f) return;
            _stunLeft = Mathf.Max(_stunLeft, duration);
            Interrupted?.Invoke();
        }

        /// <summary>水平移動（AI 呼叫；暈眩、硬直、擊退中無效）。淋濕中自動套用移速倍率。</summary>
        public void Move(float speed)
        {
            if (!CanAct || IsKnockedBack || IsEvading) return;
            _rb.linearVelocity = new Vector2(speed * Wet.MoveSpeedMultiplier, _rb.linearVelocity.y);
        }

        /// <summary>要求（或取消）穿身；取消後仍與他人重疊時，會等分開才恢復碰撞，避免被物理彈飛。</summary>
        public void SetPassThrough(bool wanted) => _passThroughWanted = wanted;

        /// <summary>閃避：在 <paramref name="duration"/> 秒內往 <paramref name="direction"/> 移動 <paramref name="distance"/> 公尺，期間無敵並穿過玩家。</summary>
        public void Evade(int direction, float distance, float duration)
        {
            if (!CanAct || duration <= 0f) return;
            _evadeLeft = duration;
            _evadeSpeed = (direction >= 0 ? 1f : -1f) * distance / duration;
            _knockbackLeft = 0f;
        }

        private void UpdatePassThrough()
        {
            bool wanted = _passThroughWanted || IsEvading;
            if (_body == null || wanted == _passingThrough) return;
            if (!wanted && IsOverlappingOthers()) return;
            _passingThrough = wanted;
            if (_passingThrough) _body.excludeLayers |= passThroughLayers;
            else _body.excludeLayers &= ~passThroughLayers;
        }

        private bool IsOverlappingOthers()
        {
            var filter = new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = passThroughLayers };
            Bounds b = _body.bounds;
            int count = Physics2D.OverlapBox(b.center, b.size * 0.95f, 0f, filter, s_overlaps);
            for (int i = 0; i < count; i++)
            {
                if (s_overlaps[i].attachedRigidbody != _rb) return true;
            }
            return false;
        }

        /// <summary>是否可行動（存活且非暈眩／硬直）。</summary>
        public bool CanAct => IsAlive && !IsStunned && !IsInHitstun;

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_stunLeft > 0f) _stunLeft = Mathf.Max(0f, _stunLeft - dt);
            if (_hitstunLeft > 0f) _hitstunLeft = Mathf.Max(0f, _hitstunLeft - dt);
            if (_wet != null && _wet.Tick(dt))
            {
#if UNITY_EDITOR || DEBUG
                Debug.Log($"[Wet] {(data != null ? data.DisplayName : name)} 變乾（t={Time.time:F2}）");
#endif
                WetChanged?.Invoke(false);
                PublishHudStatus();
            }
        }

        private void FixedUpdate()
        {
            UpdatePassThrough();
            if (_evadeLeft > 0f)
            {
                _evadeLeft -= Time.fixedDeltaTime;
                _rb.linearVelocity = new Vector2(_evadeLeft > 0f ? _evadeSpeed : 0f, _rb.linearVelocity.y);
            }
            else if (_knockbackLeft > 0f)
            {
                _knockbackLeft -= Time.fixedDeltaTime;
                _rb.linearVelocity = new Vector2(_knockbackSpeed, _rb.linearVelocity.y);
            }
            else if (!CanAct)
            {
                _rb.linearVelocity = new Vector2(0f, _rb.linearVelocity.y);
            }
        }

        /// <inheritdoc />
        public bool ReceiveAttack(in AttackInfo info)
        {
            if (!IsAlive || data == null || IsEvading) return false;

            bool fromBehind = info.Source != null && CombatDamageCalculator.IsBehind(info.Source.Root.position.x, transform.position.x, Facing);
            int effectiveDef = CombatDamageCalculator.EffectiveDefense(data.Defense, ArmorBroken, IsWet);
            int damage = CombatDamageCalculator.PlayerAttackDamage(info.Attack, effectiveDef, info.Heavy);
            bool guarded = FrontGuardScale < 1f && !info.Heavy && !fromBehind;
            if (guarded) damage = Mathf.Max(1, Mathf.RoundToInt(damage * FrontGuardScale));
            float stun = 0f;
            HeavyHitResolution heavy = default;
            if (info.Heavy)
            {
                heavy = CombatDamageCalculator.ResolveHeavyHit(data.Tier, fromBehind, ShieldRaised, ArmorBroken, data.BreakStunDuration);
                if (heavy.BreaksArmor) ArmorBroken = true;
                stun = heavy.StunDuration;
            }

            Hp = Mathf.Max(0, Hp - damage);
#if UNITY_EDITOR || DEBUG
            string heavyNote = info.Heavy
                ? $"［{(fromBehind ? "背面" : "正面")}｜{(heavy.BlockedByShield ? "舉盾擋下" : heavy.BreaksArmor ? $"破甲＋暈眩 {stun:F1}s" : "無破甲")}］"
                : string.Empty;
            Debug.Log($"[EnemyCombatant] {data.DisplayName} 受到 {damage} 傷害{(info.Heavy ? "（蓄力）" : string.Empty)}{heavyNote}{(ArmorBroken ? "［已破甲］" : string.Empty)}{(IsWet ? $"［淋濕 Def {effectiveDef}］" : string.Empty)}，HP {Hp}/{data.MaxHp}");
#endif
            if (Hp <= 0)
            {
                Die();
                return true;
            }

            if (stun > 0f) Stun(stun);
            bool flinches = !HasSuperArmor && (!ResistsFlinch || stun > 0f);
            if (stun <= 0f && !IsStunned && flinches) _hitstunLeft = hitstunDuration;
            if (info.Source != null && !ResistsFlinch) ApplyKnockback(info.Source.Root.position.x <= transform.position.x ? 1 : -1, hitstunDuration);
            PublishHudStatus();
            HitReceived?.Invoke(new EnemyHitReport(info.Heavy, fromBehind, info.Source is EnemyProjectile2D, guarded));
            if (flinches) Interrupted?.Invoke();
            return true;
        }

        /// <inheritdoc />
        public void OnParried(ICombatant parrier)
        {
            if (!IsAlive) return;
            if (!ParryStaggers)
            {
                Parried?.Invoke(parrier);
                return;
            }
            _hitstunLeft = Mathf.Max(_hitstunLeft, parriedStunDuration);
            if (parrier != null) ApplyKnockback(parrier.Root.position.x <= transform.position.x ? 1 : -1, 0.2f);
            Parried?.Invoke(parrier);
            Interrupted?.Invoke();
        }

        private void ApplyKnockback(int direction, float duration)
        {
            float distance = data != null ? data.KnockbackDistance : 1f;
            if (duration <= 0f || distance <= 0f || data != null && data.Tier == EnemyTier.Boss) return;
            _knockbackSpeed = direction * distance / duration;
            _knockbackLeft = duration;
        }

        private void Die()
        {
            ClearWet();
            _stunLeft = 0f;
            _hitstunLeft = 0f;
            _knockbackLeft = 0f;
            _rb.linearVelocity = Vector2.zero;
            foreach (Collider2D col in _colliders)
            {
                if (col != null) col.enabled = false;
            }
            _rb.bodyType = RigidbodyType2D.Kinematic;
            PublishHudStatus();
            Died?.Invoke(this);
            Destroy(gameObject, despawnDelay);
        }
    }
}
