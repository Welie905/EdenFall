using System;
using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>
    /// 遊戲難度服務（Bootstrap 常駐，實作 <see cref="IResettableSystem"/>）：
    /// 管理目前難度、存讀檔持久化與暫停選單雙向即時切換。
    /// 其他模組透過 <see cref="CurrentOrDefault"/> 或 <see cref="CoreServices.TryGet{T}"/> 讀取，不直接耦合。
    /// </summary>
    public sealed class DifficultyManager : MonoBehaviour, IResettableSystem
    {
        [SerializeField, Tooltip("未指定或 Editor 直啟場景時的預設難度。")]
        private GameDifficulty defaultDifficulty = GameDifficulty.Normal;

        private GameDifficulty _current = GameDifficulty.Normal;
        private GameDifficulty? _pendingNewGameDifficulty;
        private RefillLimitTracker _refillLimits;

        /// <summary>難度變更時觸發（含開新局、讀檔與暫停選單即時切換）。</summary>
        public event Action<GameDifficulty> DifficultyChanged;

        /// <summary>目前難度。</summary>
        public GameDifficulty Current => _current;

        /// <summary>目前是否為困難模式。</summary>
        public bool IsHard => _current == GameDifficulty.Hard;

        /// <summary>目前難度對應的敵人基礎攻擊倍率。</summary>
        public float EnemyAttackMultiplier => DifficultyRules.EnemyAttackMultiplier(_current);

        /// <summary>困難模式補給點次數追蹤器（與 WorldStateRegistry 整合，戰敗還原、勝利鎖定）。</summary>
        public RefillLimitTracker RefillLimits => _refillLimits ??= CreateTracker();

        /// <summary>安全查詢目前難度；Bootstrap 尚未註冊（如單獨 EditMode 測試）時回傳一般模式。</summary>
        public static GameDifficulty CurrentOrDefault =>
            CoreServices.TryGet(out DifficultyManager manager) ? manager.Current : GameDifficulty.Normal;

        /// <summary>安全查詢目前是否為困難模式。</summary>
        public static bool IsHardActive => CurrentOrDefault == GameDifficulty.Hard;

        private void Awake()
        {
            _current = defaultDifficulty;
            _refillLimits = CreateTracker();
            CoreServices.Register(this);
        }

        private void OnEnable()
        {
            BattleEvents.BattleEnded += HandleBattleEnded;
            BattleEvents.BattleAborted += HandleBattleAborted;
        }

        private void OnDisable()
        {
            BattleEvents.BattleEnded -= HandleBattleEnded;
            BattleEvents.BattleAborted -= HandleBattleAborted;
        }

        private void OnDestroy()
        {
            CoreServices.Unregister(this);
        }

        private static RefillLimitTracker CreateTracker()
        {
            return new RefillLimitTracker(
                key => CoreServices.TryGet(out WorldStateRegistry registry) && registry.IsRegistered(key),
                key =>
                {
                    if (CoreServices.TryGet(out WorldStateRegistry registry)) registry.Register(key);
                },
                key => CoreServices.TryGet(out WorldStateRegistry registry) && registry.Unregister(key));
        }

        private void HandleBattleEnded(BattleOutcome outcome, BattleContext context)
        {
            if (_refillLimits == null) return;
            if (outcome == BattleOutcome.Defeat)
            {
                int restored = _refillLimits.RestorePendingOnDefeat();
#if UNITY_EDITOR || DEBUG
                if (restored > 0) Debug.Log($"[DifficultyManager] 戰敗重生：已還原 {restored} 個困難模式補給點次數。");
#endif
            }
            else if (outcome == BattleOutcome.Victory)
            {
                _refillLimits.CommitPendingOnVictory();
            }
        }

        private void HandleBattleAborted(BattleContext context)
        {
            _refillLimits?.ClearPending();
        }

        /// <summary>
        /// 指定下一次「開始新遊戲」（<see cref="ResetSession"/>）要套用的難度。
        /// 呼叫完 <see cref="ResetSession"/> 後會自動清空，不影響後續預設重置。
        /// </summary>
        public void SetNextNewGameDifficulty(GameDifficulty difficulty)
        {
            _pendingNewGameDifficulty = difficulty;
        }

        /// <summary>即時設定難度（支援一般與困難雙向自由切換）。</summary>
        public void SetDifficulty(GameDifficulty difficulty)
        {
            if (_current == difficulty) return;
            _current = difficulty;
#if UNITY_EDITOR || DEBUG
            Debug.Log($"[DifficultyManager] 難度切換為：{DifficultyRules.DisplayName(_current)}");
#endif
            DifficultyChanged?.Invoke(_current);
        }

        /// <summary>於一般與困難之間雙向切換並回傳切換後難度。</summary>
        public GameDifficulty ToggleDifficulty()
        {
            GameDifficulty next = DifficultyRules.Toggle(_current);
            SetDifficulty(next);
            return next;
        }

        /// <inheritdoc />
        public void ResetSession()
        {
            GameDifficulty target = _pendingNewGameDifficulty ?? defaultDifficulty;
            _pendingNewGameDifficulty = null;
            _refillLimits?.ClearPending();
            bool changed = _current != target;
            _current = target;
            if (changed) DifficultyChanged?.Invoke(_current);
        }

        /// <inheritdoc />
        public void ApplySaveData(SaveData data)
        {
            _pendingNewGameDifficulty = null;
            _refillLimits?.ClearPending();
            GameDifficulty loaded = data != null ? DifficultyRules.Normalize(data.difficulty) : defaultDifficulty;
            bool changed = _current != loaded;
            _current = loaded;
            if (changed) DifficultyChanged?.Invoke(_current);
        }

        /// <inheritdoc />
        public void CaptureSaveData(SaveData data)
        {
            if (data == null) return;
            data.difficulty = (int)_current;
        }
    }
}
