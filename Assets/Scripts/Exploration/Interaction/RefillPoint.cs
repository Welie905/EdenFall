using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Exploration
{
    /// <summary>
    /// 補充點：一般模式可重複使用；困難模式下若啟用 <see cref="singleUseInHardMode"/>，
    /// 每個補給點僅限使用一次，耗盡後會提示並鎖定；若玩家在該次生命中戰敗回到戰前，次數會自動還原為 1 次。
    /// 補滿的上限讀自 PlayerStats／InventoryManager，不在這裡寫死。
    /// </summary>
    public sealed class RefillPoint : Interactable
    {
        [SerializeField, Tooltip("回滿 HP。")]
        private bool restoreHp;

        [SerializeField, Tooltip("補品補滿至上限。")]
        private bool refillPotions;

        [SerializeField, Tooltip("投擲物補滿至上限。")]
        private bool refillThrowables = true;

        [SerializeField, Tooltip("補充後的提示文字。")]
        private string message = "投擲物已補滿";

        [Header("困難模式單次限制")]
        [SerializeField, Tooltip("困難模式下是否僅限使用一次（戰敗重生會還原本命用掉的次數）。")]
        private bool singleUseInHardMode = true;

        [SerializeField, Tooltip("自訂補給點 ID；留空則優先用同物件 PersistentId，否則以「場景名:物件名」自動識別。")]
        private string refillIdOverride = string.Empty;

        [SerializeField, Tooltip("困難模式耗盡後靠近顯示的互動提示。")]
        private string depletedPrompt = "補給點已耗盡（困難模式僅限一次）";

        [SerializeField, Tooltip("困難模式耗盡後互動顯示的訊息。")]
        private string depletedMessage = "此補給點已耗盡（困難模式僅限使用一次）";

        [SerializeField, Tooltip("困難模式全滿時互動顯示的訊息（不消耗次數）。")]
        private string alreadyFullMessage = "目前全滿，不需要補給";

        [SerializeField, Tooltip("耗盡時改為變暗的視覺物件（可留空：自動取自身第一個 Renderer 調整顏色）。")]
        private GameObject activeVisual;

        [SerializeField, Tooltip("耗盡後顯示的替代視覺（可留空）。")]
        private GameObject depletedVisual;

        private string _resolvedId;
        private DifficultyManager _difficulty;
        private WorldStateRegistry _worldState;
        private Renderer _fallbackRenderer;
        private Color _originalColor = Color.white;
        private bool _hasOriginalColor;
        private bool _bound;

        /// <summary>任一補充點成功補充時觸發（世界座標），供音效使用。</summary>
        public static event System.Action<Vector3> Refilled;

        /// <summary>困難模式互動已耗盡的補充點時觸發（世界座標），供音效使用。</summary>
        public static event System.Action<Vector3> RefillDepleted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Refilled = null;
            RefillDepleted = null;
        }

        /// <summary>本補給點在困難模式中使用的識別碼。</summary>
        public string RefillId
        {
            get
            {
                if (!string.IsNullOrEmpty(_resolvedId)) return _resolvedId;
                if (!string.IsNullOrEmpty(refillIdOverride))
                {
                    _resolvedId = refillIdOverride;
                }
                else if (TryGetComponent(out PersistentId persistent) && !string.IsNullOrEmpty(persistent.Id))
                {
                    _resolvedId = persistent.Id;
                }
                else
                {
                    _resolvedId = $"{gameObject.scene.name}:{name}";
                }
                return _resolvedId;
            }
        }

        /// <summary>目前在困難模式下是否已耗盡。</summary>
        public bool IsDepleted
        {
            get
            {
                if (!singleUseInHardMode) return false;
                if (!CoreServices.TryGet(out DifficultyManager difficulty) || !difficulty.IsHard) return false;
                return difficulty.RefillLimits.IsDepleted(RefillId, difficulty.Current);
            }
        }

        /// <inheritdoc />
        public override string Prompt => IsDepleted ? depletedPrompt : base.Prompt;

        private void Awake()
        {
            if (activeVisual == null && depletedVisual == null)
            {
                _fallbackRenderer = GetComponentInChildren<Renderer>();
                if (_fallbackRenderer != null && _fallbackRenderer.sharedMaterial != null && _fallbackRenderer.sharedMaterial.HasProperty("_BaseColor"))
                {
                    _originalColor = _fallbackRenderer.sharedMaterial.GetColor("_BaseColor");
                    _hasOriginalColor = true;
                }
                else if (_fallbackRenderer != null && _fallbackRenderer.sharedMaterial != null && _fallbackRenderer.sharedMaterial.HasProperty("_Color"))
                {
                    _originalColor = _fallbackRenderer.sharedMaterial.GetColor("_Color");
                    _hasOriginalColor = true;
                }
            }
        }

        private void Start()
        {
            CoreServices.WhenReady(Bind);
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void Bind()
        {
            if (this == null || _bound) return;
            if (CoreServices.TryGet(out _difficulty))
            {
                _difficulty.DifficultyChanged += HandleDifficultyChanged;
                _difficulty.RefillLimits.Changed += RefreshVisuals;
            }
            if (CoreServices.TryGet(out _worldState))
            {
                _worldState.Changed += RefreshVisuals;
            }
            _bound = true;
            RefreshVisuals();
        }

        private void Unbind()
        {
            if (!_bound) return;
            if (_difficulty != null)
            {
                _difficulty.DifficultyChanged -= HandleDifficultyChanged;
                _difficulty.RefillLimits.Changed -= RefreshVisuals;
            }
            if (_worldState != null)
            {
                _worldState.Changed -= RefreshVisuals;
            }
            _bound = false;
        }

        private void HandleDifficultyChanged(GameDifficulty _)
        {
            RefreshVisuals();
        }

        /// <inheritdoc />
        public override void Interact(ExplorationController player)
        {
            if (singleUseInHardMode && CoreServices.TryGet(out DifficultyManager difficulty) && difficulty.IsHard)
            {
                if (!IsDepleted && !HasSomethingToRefill())
                {
                    Notify(alreadyFullMessage);
                    return;
                }
                if (!difficulty.RefillLimits.TryConsume(RefillId, difficulty.Current))
                {
                    Notify(depletedMessage);
                    RefillDepleted?.Invoke(transform.position);
                    RefreshVisuals();
                    return;
                }
            }

            if (restoreHp && CoreServices.TryGet(out PlayerStats stats)) stats.RestoreFull();
            if (CoreServices.TryGet(out InventoryManager inventory))
            {
                if (refillPotions) inventory.RefillPotions();
                if (refillThrowables) inventory.RefillThrowables();
            }
            Notify(message);
            Refilled?.Invoke(transform.position);
            RefreshVisuals();
        }

        private bool HasSomethingToRefill()
        {
            bool hpFull = !CoreServices.TryGet(out PlayerStats stats) || stats.IsFullHp;
            bool hasInventory = CoreServices.TryGet(out InventoryManager inventory);
            return RefillLimitTracker.WouldRefill(
                restoreHp, hpFull,
                refillPotions, !hasInventory || inventory.Potions >= inventory.MaxPotions,
                refillThrowables, !hasInventory || inventory.Throwables >= inventory.MaxThrowables);
        }

        private void RefreshVisuals()
        {
            bool depleted = IsDepleted;
            if (activeVisual != null) activeVisual.SetActive(!depleted);
            if (depletedVisual != null) depletedVisual.SetActive(depleted);
            if (activeVisual == null && depletedVisual == null && _fallbackRenderer != null && _hasOriginalColor)
            {
                Color target = depleted
                    ? new Color(_originalColor.r * 0.35f, _originalColor.g * 0.35f, _originalColor.b * 0.35f, _originalColor.a)
                    : _originalColor;
                Material mat = _fallbackRenderer.material;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", target);
                else if (mat.HasProperty("_Color")) mat.SetColor("_Color", target);
            }
        }
    }
}
