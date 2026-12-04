using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>
    /// 一場戰鬥期間持有 <see cref="BattleContext"/>（Phase 2 加入 PreBattleSnapshot）；結算後清空。
    /// 只存在記憶體，不落盤。
    /// </summary>
    public sealed class BattleSession : MonoBehaviour, IResettableSystem
    {
        /// <summary>目前戰鬥的載體；沒有戰鬥時為 null。</summary>
        public BattleContext Current { get; private set; }

        /// <summary>是否有進行中的戰鬥。</summary>
        public bool IsActive => Current != null;

        private void Awake()
        {
            CoreServices.Register(this);
        }

        private void OnDestroy()
        {
            CoreServices.Unregister(this);
        }

        /// <summary>開始一場戰鬥；已有戰鬥時回傳 false。</summary>
        public bool Begin(BattleContext context)
        {
            if (context == null || IsActive) return false;
            Current = context;
            return true;
        }

        /// <summary>結束目前戰鬥並清空。</summary>
        public void End()
        {
            Current = null;
        }

        /// <inheritdoc />
        public void ResetSession() => End();

        /// <inheritdoc />
        public void ApplySaveData(SaveData data) => End();

        /// <inheritdoc />
        public void CaptureSaveData(SaveData data)
        {
            // 戰鬥中禁止存檔，沒有欄位需寫入。
        }
    }
}
