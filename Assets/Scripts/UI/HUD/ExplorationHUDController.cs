using EdenFall.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EdenFall.UI
{
    /// <summary>
    /// 3D 探索 HUD（常駐 Canvas）：HP 條、補品數（Q 提示）、投擲物 0～3、F 互動提示。
    /// 數值來自 Core 單例事件（PlayerStats、InventoryManager），提示來自 <see cref="ExplorationEvents"/>；不讀 Exploration 腳本。
    /// 在 Phase 3 的 BattleHUD 完成前，可選擇在戰鬥中也顯示（只顯示 HP／補品）。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class ExplorationHUDController : MonoBehaviour
    {
        [SerializeField, Tooltip("HP 條（Image Type = Filled）。")]
        private Image hpFill;

        [SerializeField, Tooltip("HP 數值文字。")]
        private TMP_Text hpText;

        [SerializeField, Tooltip("補品數文字。")]
        private TMP_Text potionText;

        [SerializeField, Tooltip("投擲物數文字。")]
        private TMP_Text throwableText;

        [SerializeField, Tooltip("F 互動提示根物件。")]
        private GameObject interactPromptRoot;

        [SerializeField, Tooltip("F 互動提示文字。")]
        private TMP_Text interactPromptText;

        [SerializeField, Tooltip("補品文字格式（{0} = 目前數, {1} = 上限）。")]
        private string potionFormat = "補品 {0}/{1}  [Q]";

        [SerializeField, Tooltip("投擲物文字格式（{0} = 目前數, {1} = 上限）。")]
        private string throwableFormat = "投擲物 {0}/{1}";

        [SerializeField, Tooltip("Phase 3 BattleHUD 完成前，戰鬥中也顯示 HP 與補品（投擲物與 F 提示隱藏）。")]
        private bool showDuringCombat = true;

        private CanvasGroup _group;
        private GameStateManager _state;
        private PlayerStats _stats;
        private InventoryManager _inventory;

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            UIVisibility.SetVisible(_group, false);
            SetPrompt(null);
            ExplorationEvents.InteractPromptChanged += SetPrompt;
        }

        private void Start()
        {
            CoreServices.WhenReady(Bind);
        }

        private void OnDestroy()
        {
            ExplorationEvents.InteractPromptChanged -= SetPrompt;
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
            if (_state != null) ApplyVisibility(_state.CurrentState);
        }

        private void HandleStateChanged(GameState from, GameState to) => ApplyVisibility(to);

        private void ApplyVisibility(GameState state)
        {
            bool exploring = state == GameState.Exploration;
            bool dialogue = state == GameState.Dialogue;
            bool combat = state == GameState.Combat && showDuringCombat;
            // 只控制顯示，不吃滑鼠事件。
            _group.alpha = exploring || dialogue || combat ? 1f : 0f;
            _group.interactable = false;
            _group.blocksRaycasts = false;
            if (throwableText != null) throwableText.gameObject.SetActive(!combat);
            if (!exploring) SetPrompt(null);
        }

        private void HandleHpChanged(int hp, int maxHp)
        {
            if (hpFill != null) hpFill.fillAmount = maxHp > 0 ? Mathf.Clamp01((float)hp / maxHp) : 0f;
            if (hpText != null) hpText.text = $"HP {hp}/{maxHp}";
        }

        private void RefreshInventory()
        {
            if (_inventory == null) return;
            if (potionText != null) potionText.text = string.Format(potionFormat, _inventory.Potions, _inventory.MaxPotions);
            if (throwableText != null) throwableText.text = string.Format(throwableFormat, _inventory.Throwables, _inventory.MaxThrowables);
        }

        private void SetPrompt(string prompt)
        {
            bool visible = !string.IsNullOrEmpty(prompt);
            if (interactPromptRoot != null) interactPromptRoot.SetActive(visible);
            if (interactPromptText != null) interactPromptText.text = visible ? prompt : string.Empty;
        }
    }
}
