using System;
using EdenFall.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EdenFall.UI
{
    /// <summary>
    /// 2D 戰鬥 HUD（常駐 Canvas，只在 Combat 狀態顯示）：玩家 HP 條與補品數、敵人 HP 條與破甲／淋濕倒數／Boss 階段、操作提示。
    /// 玩家數值來自 Core 單例事件（PlayerStats、InventoryManager）；敵人狀態只來自 <see cref="BattleEvents.EnemyStatusChanged"/>
    /// 與 <see cref="BattleEvents.BossPhaseChanged"/> 的純資料，不讀 Combat 腳本（docs/00 §2.1 第 2 點）。
    /// 欄位分配與文字組合在 <see cref="EnemyHudRoster"/>、<see cref="EnemyHudLabels"/>（純 C#，有 EditMode 測試）。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class BattleHUDController : MonoBehaviour
    {
        /// <summary>一個敵人欄位的 UI 參照。</summary>
        [Serializable]
        private sealed class EnemySlotView
        {
            [Tooltip("欄位根物件（無敵人時隱藏）。")]
            public GameObject root;

            [Tooltip("敵人名稱文字。")]
            public TMP_Text nameText;

            [Tooltip("敵人 HP 條（Image Type = Filled）。")]
            public Image hpFill;

            [Tooltip("敵人 HP 數值文字（可留空）。")]
            public TMP_Text hpText;

            [Tooltip("狀態列文字：Boss 階段、破甲、淋濕倒數。")]
            public TMP_Text statusText;

            public bool IsAssigned => root != null;
        }

        [Header("玩家")]
        [SerializeField, Tooltip("玩家 HP 條（Image Type = Filled）。")]
        private Image playerHpFill;

        [SerializeField, Tooltip("玩家 HP 數值文字。")]
        private TMP_Text playerHpText;

        [SerializeField, Tooltip("補品數文字。")]
        private TMP_Text potionText;

        [SerializeField, Tooltip("補品文字格式（{0} = 目前數, {1} = 上限）。")]
        private string potionFormat = "補品 {0}/{1}  [Q]";

        [Header("敵人")]
        [SerializeField, Tooltip("一般敵人欄位（docs/02 §5.2：同場最多 3 隻）。")]
        private EnemySlotView[] enemySlots = new EnemySlotView[3];

        [SerializeField, Tooltip("Boss 專用欄位（例如畫面上方的大血條）；root 留空時 Boss 改放一般欄位。")]
        private EnemySlotView bossSlot = new EnemySlotView();

        [SerializeField, Tooltip("狀態列文字標籤。")]
        private EnemyHudLabels labels = new EnemyHudLabels();

        [Header("操作提示")]
        [SerializeField, Tooltip("操作提示文字。")]
        private TMP_Text controlsHintText;

        [SerializeField, TextArea, Tooltip("操作提示內容（docs/02 §1 Combat Action Map）。")]
        private string controlsHint = "A/D 移動　Space 跳躍　Shift 閃避　LMB 攻擊（長按蓄力）　RMB 格擋　Q 補品　ESC 暫停";

        private CanvasGroup _group;
        private EnemyHudRoster _roster;
        private GameStateManager _state;
        private PlayerStats _stats;
        private InventoryManager _inventory;

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            SetShown(false);
            _roster = new EnemyHudRoster(enemySlots != null ? enemySlots.Length : 0, bossSlot != null && bossSlot.IsAssigned);
            if (controlsHintText != null) controlsHintText.text = controlsHint;
            RefreshAllSlots();

            BattleEvents.EnemyStatusChanged += HandleEnemyStatus;
            BattleEvents.BossPhaseChanged += HandleBossPhase;
            BattleEvents.BattleEnded += HandleBattleEnded;
            BattleEvents.BattleAborted += HandleBattleAborted;
        }

        private void Start()
        {
            CoreServices.WhenReady(Bind);
        }

        private void OnDestroy()
        {
            BattleEvents.EnemyStatusChanged -= HandleEnemyStatus;
            BattleEvents.BossPhaseChanged -= HandleBossPhase;
            BattleEvents.BattleEnded -= HandleBattleEnded;
            BattleEvents.BattleAborted -= HandleBattleAborted;
            if (_state != null) _state.StateChanged -= HandleStateChanged;
            if (_stats != null) _stats.HpChanged -= HandleHpChanged;
            if (_inventory != null) _inventory.Changed -= RefreshInventory;
        }

        private void Bind()
        {
            if (this == null) return;
            if (CoreServices.TryGet(out _state)) _state.StateChanged += HandleStateChanged;
            if (CoreServices.TryGet(out _stats)) _stats.HpChanged += HandleHpChanged;
            if (CoreServices.TryGet(out _inventory)) _inventory.Changed += RefreshInventory;
            if (_stats != null) HandleHpChanged(_stats.Hp, _stats.MaxHp);
            RefreshInventory();
            if (_state != null) SetShown(_state.CurrentState == GameState.Combat);
        }

        private void Update()
        {
            // 淋濕倒數用遊戲時間（暫停時停住），與 EnemyCombatant 的計時一致；變乾時以事件校正。
            if (_roster.Tick(Time.deltaTime)) RefreshAllSlots();
        }

        // ------------------------------------------------------------------ 事件

        private void HandleStateChanged(GameState from, GameState to) => SetShown(to == GameState.Combat);

        // 不在 BattleStarted 清空：BattleTransitionManager 在同一事件內生成敵人，訂閱順序不保證。敵人編號全域唯一，只需在結束時清空。
        private void HandleBattleEnded(BattleOutcome outcome, BattleContext context) => ClearEnemies();

        private void HandleBattleAborted(BattleContext context) => ClearEnemies();

        private void HandleEnemyStatus(EnemyHudStatus status)
        {
            int slot = _roster.Apply(status);
            if (slot != EnemyHudRoster.NoSlot) RefreshSlot(slot);
        }

        private void HandleBossPhase(int enemyId, BossHudPhase phase)
        {
            int slot = _roster.SetBossPhase(enemyId, phase);
            if (slot != EnemyHudRoster.NoSlot) RefreshSlot(slot);
        }

        private void HandleHpChanged(int hp, int maxHp)
        {
            if (playerHpFill != null) playerHpFill.fillAmount = maxHp > 0 ? Mathf.Clamp01((float)hp / maxHp) : 0f;
            if (playerHpText != null) playerHpText.text = $"HP {hp}/{maxHp}";
        }

        private void RefreshInventory()
        {
            if (_inventory == null || potionText == null) return;
            potionText.text = string.Format(potionFormat, _inventory.Potions, _inventory.MaxPotions);
        }

        // ------------------------------------------------------------------ 顯示

        private void SetShown(bool shown)
        {
            // 只控制顯示，不吃滑鼠事件。
            _group.alpha = shown ? 1f : 0f;
            _group.interactable = false;
            _group.blocksRaycasts = false;
        }

        private void ClearEnemies()
        {
            _roster.Clear();
            RefreshAllSlots();
        }

        private void RefreshAllSlots()
        {
            for (int i = 0; i < _roster.SlotCount; i++) RefreshSlot(i);
        }

        private void RefreshSlot(int slot)
        {
            EnemySlotView view = ViewAt(slot);
            if (view == null || !view.IsAssigned) return;

            if (!_roster.TryGetEntry(slot, out EnemyHudEntry entry))
            {
                view.root.SetActive(false);
                return;
            }

            view.root.SetActive(true);
            EnemyHudStatus status = entry.Status;
            if (view.nameText != null) view.nameText.text = status.DisplayName;
            if (view.hpFill != null) view.hpFill.fillAmount = status.MaxHp > 0 ? Mathf.Clamp01((float)status.Hp / status.MaxHp) : 0f;
            if (view.hpText != null) view.hpText.text = $"{status.Hp}/{status.MaxHp}";
            if (view.statusText != null) view.statusText.text = labels.Compose(entry);
        }

        private EnemySlotView ViewAt(int slot)
        {
            if (slot == _roster.BossSlotIndex) return bossSlot;
            return enemySlots != null && slot >= 0 && slot < enemySlots.Length ? enemySlots[slot] : null;
        }
    }
}
