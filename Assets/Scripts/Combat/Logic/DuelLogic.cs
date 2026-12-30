using System;
using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 架勢值（純 C#，困難模式共用）：受擊與被彈反時累積；一段時間沒事就回復；滿了崩潰並歸零。
    /// </summary>
    public sealed class PostureMeter
    {
        private readonly float _max;
        private readonly float _regenDelay;
        private readonly float _regenPerSecond;
        private float _value;
        private float _quietTime;

        /// <summary>建立架勢值。</summary>
        public PostureMeter(float max, float regenDelay, float regenPerSecond)
        {
            _max = Math.Max(1f, max);
            _regenDelay = Math.Max(0f, regenDelay);
            _regenPerSecond = Math.Max(0f, regenPerSecond);
        }

        /// <summary>目前比例（0～1，供架勢條顯示）。</summary>
        public float Normalized => _value / _max;

        /// <summary>累積架勢；這次剛好滿了回傳 true 並歸零。</summary>
        public bool Add(float amount)
        {
            if (amount <= 0f) return false;
            _quietTime = 0f;
            _value += amount;
            if (_value < _max) return false;
            _value = 0f;
            return true;
        }

        /// <summary>推進時間：安靜滿一段時間後開始回復。</summary>
        public void Tick(float deltaTime)
        {
            _quietTime += deltaTime;
            if (_quietTime >= _regenDelay) _value = Math.Max(0f, _value - _regenPerSecond * deltaTime);
        }
    }

    /// <summary>敵人「看得出來」的玩家意圖。</summary>
    public enum PlayerIntent
    {
        /// <summary>沒有特別的動作（或還沒反應過來）。</summary>
        None,
        /// <summary>連續攻擊中。</summary>
        Attacking,
        /// <summary>蓄力中。</summary>
        Charging,
        /// <summary>喝藥中。</summary>
        Healing,
        /// <summary>長時間按住格擋。</summary>
        Turtling,
        /// <summary>閃避中。</summary>
        Dodging,
    }

    /// <summary>
    /// 閱讀玩家（純 C#，困難模式共用）：同一種動作持續超過反應時間才算「看到」，不是讀按鍵；
    /// 並以會隨時間淡忘的分數記住玩家習慣。
    /// </summary>
    public sealed class PlayerReader
    {
        // 連砍時兩刀之間會短暫回到待機，這段時間內視為同一個動作。
        private const float GapGrace = 0.12f;
        // 同一個動作一直持續（連砍、龜縮）時，每隔這麼久可再反應一次。
        private const float RepeatInterval = 1.5f;

        private readonly float _reactionTime;
        private readonly float _turtleTime;
        private readonly float _memoryHalfLife;
        private PlayerIntent _raw;
        private float _rawTime;
        private float _gapTime;
        private float _seenTime;

        /// <summary>建立閱讀器。</summary>
        public PlayerReader(float reactionTime, float turtleTime, float memoryHalfLife)
        {
            _reactionTime = reactionTime;
            _turtleTime = turtleTime;
            _memoryHalfLife = Math.Max(0.1f, memoryHalfLife);
        }

        /// <summary>目前看到的意圖。</summary>
        public PlayerIntent Perceived { get; private set; }
        /// <summary>每看到一次新的意圖就加一（AI 用來確保同一次動作只反應一次）；持續不停的動作每 1.5 秒再加一。</summary>
        public int Serial { get; private set; }
        /// <summary>最近格擋了多少秒（會淡忘）。</summary>
        public float GuardHabit { get; private set; }
        /// <summary>最近閃避了幾次（會淡忘）。</summary>
        public float DodgeHabit { get; private set; }
        /// <summary>最近完美格擋了幾次（會淡忘）。</summary>
        public float ParryHabit { get; private set; }

        /// <summary>玩家完美格擋成功時呼叫。</summary>
        public void NoteParry() => ParryHabit += 1f;

        /// <summary>每幀更新。</summary>
        public void Tick(float deltaTime, PlayerCombatState state)
        {
            float keep = (float)Math.Pow(0.5, deltaTime / _memoryHalfLife);
            GuardHabit *= keep;
            DodgeHabit *= keep;
            ParryHabit *= keep;

            PlayerIntent raw = Classify(state);
            if (raw == PlayerIntent.None && _raw != PlayerIntent.None && _gapTime < GapGrace)
            {
                _gapTime += deltaTime;
                raw = _raw;
            }
            else
            {
                _gapTime = 0f;
            }
            if (raw != _raw)
            {
                _raw = raw;
                _rawTime = 0f;
                if (raw == PlayerIntent.Dodging) DodgeHabit += 1f;
            }
            _rawTime += deltaTime;
            if (raw == PlayerIntent.Turtling) GuardHabit += deltaTime;

            float needed = raw == PlayerIntent.Turtling ? _turtleTime : _reactionTime;
            PlayerIntent seen = _rawTime >= needed ? raw : PlayerIntent.None;
            if (seen == Perceived && (_seenTime += deltaTime) < RepeatInterval) return;
            _seenTime = 0f;
            Perceived = seen;
            if (seen != PlayerIntent.None) Serial++;
        }

        private static PlayerIntent Classify(PlayerCombatState state)
        {
            switch (state)
            {
                case PlayerCombatState.AttackStartup:
                case PlayerCombatState.AttackActive:
                case PlayerCombatState.AttackRecovery:
                    return PlayerIntent.Attacking;
                case PlayerCombatState.Charging: return PlayerIntent.Charging;
                case PlayerCombatState.Healing: return PlayerIntent.Healing;
                case PlayerCombatState.Blocking: return PlayerIntent.Turtling;
                case PlayerCombatState.Dodging: return PlayerIntent.Dodging;
                default: return PlayerIntent.None;
            }
        }
    }

    /// <summary>加權選招（純 C#，困難模式共用）：剛用過的招大幅降權，讓玩家背不起來。</summary>
    public sealed class MovePicker
    {
        /// <summary>上一招再次出現的權重倍率。</summary>
        public const float LastMoveWeight = 0.15f;
        /// <summary>上上招再次出現的權重倍率。</summary>
        public const float PreviousMoveWeight = 0.5f;

        private readonly Func<float> _random01;
        private int _last = -1;
        private int _previous = -1;

        /// <summary>建立選招器；<paramref name="random01"/> 回傳 0～1 亂數（測試可傳固定值）。</summary>
        public MovePicker(Func<float> random01)
        {
            _random01 = random01;
        }

        /// <summary>上一招（還沒出過為 -1）。</summary>
        public int Last => _last;

        /// <summary>依權重選一招；全部為 0 時回傳 -1。</summary>
        public int Pick(float[] weights)
        {
            float total = 0f;
            for (int i = 0; i < weights.Length; i++) total += Adjusted(weights, i);
            if (total <= 0f) return -1;

            float roll = _random01() * total;
            int chosen = -1;
            for (int i = 0; i < weights.Length; i++)
            {
                float weight = Adjusted(weights, i);
                if (weight <= 0f) continue;
                chosen = i;
                roll -= weight;
                if (roll < 0f) break;
            }
            return chosen;
        }

        /// <summary>記錄實際出了哪一招（含反應招）。</summary>
        public void Note(int move)
        {
            _previous = _last;
            _last = move;
        }

        private float Adjusted(float[] weights, int i)
        {
            float weight = Math.Max(0f, weights[i]);
            if (i == _last) return weight * LastMoveWeight;
            return i == _previous ? weight * PreviousMoveWeight : weight;
        }
    }

    /// <summary>一下攻擊的種類（決定用哪個判定框，以及預備姿勢）。</summary>
    public enum DuelStrikeKind
    {
        /// <summary>一般近戰。</summary>
        Melee,
        /// <summary>衝刺（較大的判定框）。</summary>
        Dash,
        /// <summary>地面震波：要跳。</summary>
        Ground,
        /// <summary>投射物：可彈回去。</summary>
        Projectile,
    }

    /// <summary>一招裡的一下攻擊（資料）。</summary>
    [Serializable]
    public sealed class DuelStrike
    {
        [Tooltip("前搖秒數。")]
        public float startup = 0.5f;

        [Tooltip("判定秒數。")]
        public float active = 0.15f;

        [Tooltip("Atk 倍率。")]
        public float damage = 1f;

        [Tooltip("判定期間的前衝速度（公尺／秒）。")]
        public float lungeSpeed;

        [Tooltip("紅光：不可格擋。")]
        public bool unblockable;

        [Tooltip("種類。")]
        public DuelStrikeKind kind;

        [Tooltip("投射物每一發的角度（度，0 = 水平，正值往上）。")]
        public float[] angles;

        [Tooltip("判定期間穿過玩家（否則貼到玩家就停）。")]
        public bool passThrough;
    }

    /// <summary>一招（資料）：一到多下攻擊加收招破綻。</summary>
    [Serializable]
    public sealed class DuelMove
    {
        [Tooltip("名稱（日誌用）。")]
        public string name;

        [Tooltip("最近使用距離（公尺）。")]
        public float minRange;

        [Tooltip("最遠使用距離（公尺）。")]
        public float maxRange = 1.7f;

        [Tooltip("收招破綻秒數。")]
        public float recovery = 0.7f;

        [Tooltip("冷卻秒數（0 = 只靠選招降權）。")]
        public float cooldown;

        [Tooltip("假動作：在閃光之前收手，不會打出判定。")]
        public bool feint;

        [Tooltip("依序打出的每一下。")]
        public DuelStrike[] strikes = { new DuelStrike() };
    }

    /// <summary>困難模式的節奏與架勢數值（資料；預設值為組長的手感）。</summary>
    [Serializable]
    public sealed class DuelTuning
    {
        [Header("架勢")]
        [Tooltip("架勢上限。")]
        public float postureMax = 100f;

        [Tooltip("多久沒被打才開始回復（秒）。")]
        public float postureRegenDelay = 1.8f;

        [Tooltip("每秒回復的架勢。")]
        public float postureRegen = 14f;

        [Tooltip("普攻命中累積的架勢。")]
        public float postureLight = 8f;

        [Tooltip("蓄力重擊命中（含被盾擋下）累積的架勢。")]
        public float postureHeavy = 24f;

        [Tooltip("玩家完美格擋累積的架勢。")]
        public float postureParry = 24f;

        [Tooltip("打在破綻或背後的架勢倍率。")]
        public float posturePunishMultiplier = 1.5f;

        [Tooltip("架勢崩潰的暈眩秒數。")]
        public float postureBreakStun = 2.2f;

        [Header("反應與節奏")]
        [Tooltip("看到玩家動作的反應時間（秒）。")]
        public float reactionTime = 0.2f;

        [Tooltip("玩家連續按住格擋多久算「龜縮」（秒）。")]
        public float turtleTime = 0.8f;

        [Tooltip("玩家習慣的淡忘半衰期（秒）。")]
        public float habitHalfLife = 6f;

        [Tooltip("兩招之間的思考間隔（最短, 最長；秒）。")]
        public Vector2 thinkPause = new Vector2(0.05f, 0.4f);

        [Tooltip("移動速度倍率。")]
        public float speedMultiplier = 1.6f;

        [Range(0f, 1f), Tooltip("玩家提早閃避時，收住這一刀等他落地的機率。")]
        public float dodgeCatchChance = 0.85f;

        [Tooltip("玩家跳在空中時，是否也收住這一刀等他落地（地面震波除外）。")]
        public bool catchesJump;

        [Range(0f, 1f), Tooltip("收招時直接接下一招的機率。")]
        public float chainChance = 0.45f;

        [Tooltip("一口氣最多額外接幾招；之後一定露出破綻。")]
        public int maxChain = 2;

        [Header("閃避")]
        [Tooltip("後撤閃避距離（公尺）。")]
        public float evadeDistance = 2.8f;

        [Tooltip("閃避秒數（期間無敵）。")]
        public float evadeDuration = 0.28f;

        [Tooltip("閃避落地後的破綻秒數。")]
        public float evadeRecovery = 0.22f;

        [Tooltip("閃避冷卻秒數。")]
        public float evadeCooldown = 2.4f;
    }

    /// <summary>出招階段。</summary>
    public enum DuelPhase
    {
        /// <summary>前搖。</summary>
        Startup,
        /// <summary>判定中。</summary>
        Active,
        /// <summary>收招破綻。</summary>
        Recovery,
    }

    /// <summary>出招流程這一幀發生的事。</summary>
    public enum DuelSignal
    {
        /// <summary>沒事。</summary>
        None,
        /// <summary>即將判定，該閃光提示。</summary>
        Flash,
        /// <summary>開始判定。</summary>
        Strike,
        /// <summary>這一下打完，接下一下的前搖。</summary>
        NextStrike,
        /// <summary>進入收招破綻。</summary>
        Recover,
        /// <summary>整招結束。</summary>
        Finished,
    }

    /// <summary>
    /// 播放一招（純 C#，困難模式共用）：前搖 → 閃光 → 判定 →（下一下）→ 收招破綻。
    /// 只負責時間與順序，移動、判定框與表現由敵人 AI 依 <see cref="DuelSignal"/> 處理。
    /// </summary>
    public sealed class DuelMoveRunner
    {
        /// <summary>每一下判定前多久閃光提示（秒）；所有招式一致，玩家只需要學一個節奏。</summary>
        public const float FlashLead = 0.2f;

        private int _index;
        private float _time;
        private bool _flashed;
        private bool _cutShort;

        /// <summary>目前的招（沒有時為 null）。</summary>
        public DuelMove Move { get; private set; }
        /// <summary>目前階段。</summary>
        public DuelPhase Phase { get; private set; }
        /// <summary>目前這一下。</summary>
        public DuelStrike Strike => Move.strikes[_index];
        /// <summary>這一下是否已經閃光（之後不再轉向，玩家可以閃開）。</summary>
        public bool HasFlashed => _flashed;
        /// <summary>這一下之後就收招。</summary>
        public bool IsLastStrike => _cutShort || _index >= Move.strikes.Length - 1;

        /// <summary>開始一招。</summary>
        public void Begin(DuelMove move)
        {
            Move = move;
            _index = 0;
            _cutShort = false;
            Enter(DuelPhase.Startup);
        }

        /// <summary>打中玩家後呼叫：這一下打完就收招，不讓連段連到死。</summary>
        public void CutShort() => _cutShort = true;

        /// <summary>中斷（受擊、崩潰、死亡）。</summary>
        public void Cancel() => Move = null;

        /// <summary>
        /// 推進時間，回傳這一幀發生的事；<paramref name="holdFlash"/> 為 true 時蓄著不閃光（等玩家閃避落地）。
        /// </summary>
        public DuelSignal Tick(float deltaTime, bool holdFlash = false)
        {
            if (Move == null) return DuelSignal.None;
            _time += deltaTime;
            switch (Phase)
            {
                case DuelPhase.Startup:
                    if (!_flashed && _time >= Strike.startup - FlashLead)
                    {
                        if (Move.feint)
                        {
                            Enter(DuelPhase.Recovery);
                            return DuelSignal.Recover;
                        }
                        if (holdFlash)
                        {
                            _time = Strike.startup - FlashLead;
                            return DuelSignal.None;
                        }
                        _flashed = true;
                        return DuelSignal.Flash;
                    }
                    if (_time < Strike.startup) return DuelSignal.None;
                    Enter(DuelPhase.Active);
                    return DuelSignal.Strike;

                case DuelPhase.Active:
                    if (_time < Strike.active) return DuelSignal.None;
                    if (IsLastStrike)
                    {
                        Enter(DuelPhase.Recovery);
                        return DuelSignal.Recover;
                    }
                    _index++;
                    Enter(DuelPhase.Startup);
                    return DuelSignal.NextStrike;

                default:
                    if (_time < Move.recovery) return DuelSignal.None;
                    Move = null;
                    return DuelSignal.Finished;
            }
        }

        private void Enter(DuelPhase phase)
        {
            Phase = phase;
            _time = 0f;
            _flashed = false;
        }
    }
}
