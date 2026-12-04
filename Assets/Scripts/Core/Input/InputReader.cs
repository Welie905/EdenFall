using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EdenFall.Core
{
    /// <summary>
    /// Input System 封裝（Bootstrap 常駐）：依 GameStateManager 狀態切換 Exploration／Combat／UI／Disabled，
    /// 對外只公開語意化事件與數值。從遊玩 Map 切到 UI／Disabled 時執行 <see cref="ResetHeldStates"/> 防卡鍵。
    /// </summary>
    public sealed class InputReader : MonoBehaviour
    {
        [SerializeField, Tooltip("輸入動作資產；留空則使用專案層級 InputSystem.actions。")]
        private InputActionAsset actionsAsset;

        [SerializeField, Tooltip("探索 Action Map 名稱。")]
        private string explorationMapName = "Exploration";

        [SerializeField, Tooltip("戰鬥 Action Map 名稱。")]
        private string combatMapName = "Combat";

        [SerializeField, Tooltip("UI Action Map 名稱。")]
        private string uiMapName = "UI";

        private InputActionMap _explorationMap;
        private InputActionMap _combatMap;
        private InputActionMap _uiMap;

        private InputAction _exploreMove;
        private InputAction _explorePoint;
        private InputAction _combatMove;

        private GameStateManager _stateManager;
        private bool _isSwitching;
        private bool _subscribed;

        // ---- 共用 ----
        /// <summary>Exploration 或 Combat Map 按下暫停（ESC）。</summary>
        public event Action PausePressed;
        /// <summary>切到 UI／Disabled 時清空所有持續按住的狀態；長按計時類邏輯應訂閱並自行歸零。</summary>
        public event Action HeldStatesReset;

        // ---- Exploration ----
        /// <summary>探索跳躍。</summary>
        public event Action ExplorationJumpPressed;
        /// <summary>探索互動（F）。</summary>
        public event Action InteractPressed;
        /// <summary>按下投擲（LMB）進入瞄準。</summary>
        public event Action ThrowPressed;
        /// <summary>放開投擲（LMB）擲出。</summary>
        public event Action ThrowReleased;
        /// <summary>取消投擲瞄準（RMB）。</summary>
        public event Action CancelThrowPressed;
        /// <summary>探索飲用補品（Q）。</summary>
        public event Action ExplorationPotionPressed;

        // ---- Combat ----
        /// <summary>戰鬥跳躍。</summary>
        public event Action CombatJumpPressed;
        /// <summary>閃避（Shift）。</summary>
        public event Action DodgePressed;
        /// <summary>戰鬥飲用補品（Q）。</summary>
        public event Action CombatPotionPressed;
        /// <summary>攻擊按下（LMB）。</summary>
        public event Action AttackPressed;
        /// <summary>攻擊放開（LMB）。</summary>
        public event Action AttackReleased;
        /// <summary>格擋按下（RMB）。</summary>
        public event Action BlockPressed;
        /// <summary>格擋放開（RMB）。</summary>
        public event Action BlockReleased;

        // ---- UI ----
        /// <summary>UI 取消（ESC）：關閉子面板／從暫停恢復。</summary>
        public event Action UICancelPressed;
        /// <summary>對話推進（Space／Enter／LMB）。</summary>
        public event Action DialogueAdvancePressed;

        /// <summary>目前輸入模式。</summary>
        public InputMode Mode { get; private set; } = InputMode.Disabled;

        /// <summary>投擲鍵是否按住中。</summary>
        public bool IsThrowHeld { get; private set; }
        /// <summary>攻擊鍵是否按住中。</summary>
        public bool IsAttackHeld { get; private set; }
        /// <summary>格擋鍵是否按住中。</summary>
        public bool IsBlockHeld { get; private set; }

        /// <summary>探索移動輸入（WASD）；非探索模式為零。</summary>
        public Vector2 ExplorationMove => Mode == InputMode.Exploration && _exploreMove != null ? _exploreMove.ReadValue<Vector2>() : Vector2.zero;

        /// <summary>戰鬥水平移動輸入（A／D，1D Axis：-1～1）；非戰鬥模式為零。</summary>
        public float CombatMove => Mode == InputMode.Combat && _combatMove != null ? _combatMove.ReadValue<float>() : 0f;

        /// <summary>滑鼠螢幕座標（投擲瞄準用）。</summary>
        public Vector2 PointerPosition => _explorePoint != null && _explorePoint.enabled
            ? _explorePoint.ReadValue<Vector2>()
            : (Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero);

        private void Awake()
        {
            InputActionAsset asset = actionsAsset != null ? actionsAsset : InputSystem.actions;
            if (asset == null)
            {
                Debug.LogError("[InputReader] 找不到 InputActionAsset（未指定且專案層級 actions 為空）。", this);
                return;
            }

            _explorationMap = asset.FindActionMap(explorationMapName, true);
            _combatMap = asset.FindActionMap(combatMapName, true);
            _uiMap = asset.FindActionMap(uiMapName, true);
            _exploreMove = _explorationMap.FindAction("Move", true);
            _explorePoint = _explorationMap.FindAction("Point", true);
            _combatMove = _combatMap.FindAction("Move", true);

            // 專案層級 actions 啟動時會全開，先全部關閉，等狀態機決定。
            asset.Disable();
            CoreServices.Register(this);
        }

        private void OnEnable()
        {
            Subscribe(true);
        }

        private void OnDisable()
        {
            Subscribe(false);
        }

        private void Start()
        {
            if (CoreServices.TryGet(out _stateManager))
            {
                _stateManager.StateChanged += HandleStateChanged;
                SetMode(GameStateRules.InputModeFor(_stateManager.CurrentState));
            }
        }

        private void OnDestroy()
        {
            if (_stateManager != null) _stateManager.StateChanged -= HandleStateChanged;
            _explorationMap?.Disable();
            _combatMap?.Disable();
            _uiMap?.Disable();
            CoreServices.Unregister(this);
        }

        /// <summary>切換輸入模式；從遊玩模式離開時清空按住狀態。</summary>
        public void SetMode(InputMode mode)
        {
            if (_explorationMap == null) return;

            InputMode previous = Mode;
            // 停用 Map 會對按住中的動作送出 canceled，切換期間忽略，避免暫停瞬間誤觸「放開投擲」等。
            _isSwitching = true;
            SetMapEnabled(_explorationMap, mode == InputMode.Exploration);
            SetMapEnabled(_combatMap, mode == InputMode.Combat);
            SetMapEnabled(_uiMap, mode == InputMode.UI);
            _isSwitching = false;
            Mode = mode;

            bool leftGameplay = (previous == InputMode.Exploration || previous == InputMode.Combat) && previous != mode;
            if (leftGameplay) ResetHeldStates();
        }

        /// <summary>強制清除所有持續按住的旗標（移動軸由停用 Map 歸零）並通知訂閱者。</summary>
        public void ResetHeldStates()
        {
            IsThrowHeld = false;
            IsAttackHeld = false;
            IsBlockHeld = false;
            HeldStatesReset?.Invoke();
        }

        private void HandleStateChanged(GameState from, GameState to)
        {
            SetMode(GameStateRules.InputModeFor(to));
        }

        private static void SetMapEnabled(InputActionMap map, bool enabled)
        {
            if (enabled) map.Enable();
            else map.Disable();
        }

        private void Subscribe(bool subscribe)
        {
            if (_explorationMap == null || subscribe == _subscribed) return;
            _subscribed = subscribe;

            Bind(_explorationMap, "Jump", OnExploreJump, null, subscribe);
            Bind(_explorationMap, "Interact", OnInteract, null, subscribe);
            Bind(_explorationMap, "Throw", OnThrowPressed, OnThrowReleased, subscribe);
            Bind(_explorationMap, "CancelThrow", OnCancelThrow, null, subscribe);
            Bind(_explorationMap, "UsePotion", OnExplorePotion, null, subscribe);
            Bind(_explorationMap, "Pause", OnPause, null, subscribe);

            Bind(_combatMap, "Jump", OnCombatJump, null, subscribe);
            Bind(_combatMap, "Dodge", OnDodge, null, subscribe);
            Bind(_combatMap, "UsePotion", OnCombatPotion, null, subscribe);
            Bind(_combatMap, "Attack", OnAttackPressed, OnAttackReleased, subscribe);
            Bind(_combatMap, "Block", OnBlockPressed, OnBlockReleased, subscribe);
            Bind(_combatMap, "Pause", OnPause, null, subscribe);

            Bind(_uiMap, "Cancel", OnUICancel, null, subscribe);
            Bind(_uiMap, "DialogueAdvance", OnDialogueAdvance, null, subscribe);
        }

        private static void Bind(InputActionMap map, string actionName, Action<InputAction.CallbackContext> onPerformed,
            Action<InputAction.CallbackContext> onCanceled, bool subscribe)
        {
            InputAction action = map.FindAction(actionName, true);
            if (subscribe)
            {
                if (onPerformed != null) action.performed += onPerformed;
                if (onCanceled != null) action.canceled += onCanceled;
            }
            else
            {
                if (onPerformed != null) action.performed -= onPerformed;
                if (onCanceled != null) action.canceled -= onCanceled;
            }
        }

        private void OnPause(InputAction.CallbackContext _) { if (!_isSwitching) PausePressed?.Invoke(); }
        private void OnExploreJump(InputAction.CallbackContext _) { if (!_isSwitching) ExplorationJumpPressed?.Invoke(); }
        private void OnInteract(InputAction.CallbackContext _) { if (!_isSwitching) InteractPressed?.Invoke(); }
        private void OnCancelThrow(InputAction.CallbackContext _) { if (!_isSwitching) CancelThrowPressed?.Invoke(); }
        private void OnExplorePotion(InputAction.CallbackContext _) { if (!_isSwitching) ExplorationPotionPressed?.Invoke(); }
        private void OnCombatJump(InputAction.CallbackContext _) { if (!_isSwitching) CombatJumpPressed?.Invoke(); }
        private void OnDodge(InputAction.CallbackContext _) { if (!_isSwitching) DodgePressed?.Invoke(); }
        private void OnCombatPotion(InputAction.CallbackContext _) { if (!_isSwitching) CombatPotionPressed?.Invoke(); }
        private void OnUICancel(InputAction.CallbackContext _) { if (!_isSwitching) UICancelPressed?.Invoke(); }
        private void OnDialogueAdvance(InputAction.CallbackContext _) { if (!_isSwitching) DialogueAdvancePressed?.Invoke(); }

        private void OnThrowPressed(InputAction.CallbackContext _)
        {
            if (_isSwitching) return;
            IsThrowHeld = true;
            ThrowPressed?.Invoke();
        }

        private void OnThrowReleased(InputAction.CallbackContext _)
        {
            if (_isSwitching || !IsThrowHeld) return;
            IsThrowHeld = false;
            ThrowReleased?.Invoke();
        }

        private void OnAttackPressed(InputAction.CallbackContext _)
        {
            if (_isSwitching) return;
            IsAttackHeld = true;
            AttackPressed?.Invoke();
        }

        private void OnAttackReleased(InputAction.CallbackContext _)
        {
            if (_isSwitching || !IsAttackHeld) return;
            IsAttackHeld = false;
            AttackReleased?.Invoke();
        }

        private void OnBlockPressed(InputAction.CallbackContext _)
        {
            if (_isSwitching) return;
            IsBlockHeld = true;
            BlockPressed?.Invoke();
        }

        private void OnBlockReleased(InputAction.CallbackContext _)
        {
            if (_isSwitching || !IsBlockHeld) return;
            IsBlockHeld = false;
            BlockReleased?.Invoke();
        }
    }
}
