using System;
using System.Collections.Generic;

namespace EdenFall.Core
{
    /// <summary>
    /// 困難模式補給點使用次數追蹤器（純 C#，供 EditMode 測試）：
    /// - 一般模式：不限制使用次數，永遠可使用。
    /// - 困難模式：每個補給點僅限使用一次，使用後寫入持久化集合（對應 <see cref="WorldStateRegistry"/>）並記為「本命待定」。
    /// - 戰敗回到戰前（<see cref="RestorePendingOnDefeat"/>）：將「本命待定」的補給點從已耗盡集合移除，還原為可使用 1 次，杜絕殘血死檔。
    /// - 戰鬥勝利（<see cref="CommitPendingOnVictory"/>）：清空待定清單，使已耗盡狀態永久鎖定並可隨存檔保存。
    /// </summary>
    public sealed class RefillLimitTracker
    {
        /// <summary>寫入 WorldStateRegistry 時使用的鍵前綴，避免與敵人或道具 GUID 衝突。</summary>
        public const string RegistryKeyPrefix = "refill:";

        private readonly Func<string, bool> _isRegistered;
        private readonly Action<string> _register;
        private readonly Func<string, bool> _unregister;
        private readonly HashSet<string> _pendingThisLife = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>任一補給點可用狀態因消耗、戰敗還原或重置而變動時觸發。</summary>
        public event Action Changed;

        /// <summary>目前待定（若戰敗將還原）的補給點數量。</summary>
        public int PendingCount => _pendingThisLife.Count;

        /// <summary>建立追蹤器，將持久化讀寫委派給外部（執行期為 WorldStateRegistry，測試可傳 HashSet）。</summary>
        public RefillLimitTracker(Func<string, bool> isRegistered, Action<string> register, Func<string, bool> unregister)
        {
            _isRegistered = isRegistered ?? throw new ArgumentNullException(nameof(isRegistered));
            _register = register ?? throw new ArgumentNullException(nameof(register));
            _unregister = unregister ?? throw new ArgumentNullException(nameof(unregister));
        }

        /// <summary>將補給點 ID 轉為 WorldStateRegistry 鍵。</summary>
        public static string ToRegistryKey(string refillId) => RegistryKeyPrefix + refillId;

        /// <summary>在指定難度下，此補給點目前是否可使用。</summary>
        public bool CanUse(string refillId, GameDifficulty difficulty)
        {
            if (difficulty != GameDifficulty.Hard) return true;
            if (string.IsNullOrEmpty(refillId)) return true;
            return !_isRegistered(ToRegistryKey(refillId));
        }

        /// <summary>此補給點在困難模式下是否已耗盡。</summary>
        public bool IsDepleted(string refillId, GameDifficulty difficulty) => !CanUse(refillId, difficulty);

        /// <summary>此補給點現在是否真的補得到東西；全滿時不該用掉困難模式唯一一次機會。</summary>
        public static bool WouldRefill(bool restoreHp, bool hpFull, bool refillPotions, bool potionsFull, bool refillThrowables, bool throwablesFull)
        {
            return (restoreHp && !hpFull) || (refillPotions && !potionsFull) || (refillThrowables && !throwablesFull);
        }

        /// <summary>
        /// 嘗試使用補給點：可用時（困難模式登記已使用並加入本命待定）回傳 true；已耗盡回傳 false。
        /// </summary>
        public bool TryConsume(string refillId, GameDifficulty difficulty)
        {
            if (!CanUse(refillId, difficulty)) return false;
            if (difficulty != GameDifficulty.Hard || string.IsNullOrEmpty(refillId)) return true;

            string key = ToRegistryKey(refillId);
            _register(key);
            _pendingThisLife.Add(refillId);
            Changed?.Invoke();
            return true;
        }

        /// <summary>戰敗回到戰前時呼叫：將本命死亡前用掉的補給點還原成可用 1 次，回傳還原數量。</summary>
        public int RestorePendingOnDefeat()
        {
            if (_pendingThisLife.Count == 0) return 0;
            int restored = 0;
            foreach (string id in _pendingThisLife)
            {
                if (_unregister(ToRegistryKey(id))) restored++;
            }
            _pendingThisLife.Clear();
            if (restored > 0) Changed?.Invoke();
            return restored;
        }

        /// <summary>戰鬥勝利時呼叫：鎖定本命用過的補給點為永久耗盡（不再因後續其他戰鬥的敗北而還原）。</summary>
        public void CommitPendingOnVictory()
        {
            _pendingThisLife.Clear();
        }

        /// <summary>開新局、讀檔或強制中止時清空待定紀錄。</summary>
        public void ClearPending()
        {
            if (_pendingThisLife.Count == 0) return;
            _pendingThisLife.Clear();
            Changed?.Invoke();
        }
    }
}
