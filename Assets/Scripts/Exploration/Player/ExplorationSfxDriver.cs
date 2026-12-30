using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Exploration
{
    /// <summary>
    /// 3D 探索音效驅動（掛在 Player3DRoot）：只監聽探索模組內既有的事件與玩家移動狀態，決定播哪個 <see cref="SoundCue"/>；
    /// 不改變任何探索邏輯。腳步依移動距離累計（不用 Animation Event），模型與動畫替換後不必改。欄位留空則不出聲。
    /// 投擲物命中音不在這裡，設定在 ThrowableProjectile Prefab 上。
    /// </summary>
    [RequireComponent(typeof(ExplorationController))]
    [DisallowMultipleComponent]
    public sealed class ExplorationSfxDriver : MonoBehaviour
    {
        [Header("移動")]
        [SerializeField, Tooltip("腳步（在地面移動時，每走一個步距播一次）。")]
        private SoundCue footstepCue;

        [SerializeField, Min(0.1f), Tooltip("步距（公尺）：水平移動累計到這個距離播一次腳步。")]
        private float strideLength = 1.6f;

        [SerializeField, Range(0f, 1f), Tooltip("落地後預先累計的步距比例：越大，落地後第一步越快出現（不設 1，避免與落地音同時響）。")]
        private float firstStepFraction = 0.5f;

        [SerializeField, Range(0f, 1f), Tooltip("從靜止起步時預先累計的步距比例：1 = 一動就播第一步（快速點按移動鍵「蹭著走」時每一小段都有腳步聲）。")]
        private float standstillStartFraction = 1f;

        [SerializeField, Min(0f), Tooltip("水平速度低於此值（公尺／秒）視為停下，不播腳步並重置步距。")]
        private float minFootstepSpeed = 0.5f;

        [SerializeField, Tooltip("起跳時。")]
        private SoundCue jumpCue;

        [SerializeField, Tooltip("落地時（下落速度達門檻才播）。")]
        private SoundCue landCue;

        [SerializeField, Min(0f), Tooltip("播落地音的最低下落速度（公尺／秒）；避免走下小台階也出聲。")]
        private float landingMinFallSpeed = 3f;

        [Header("互動")]
        [SerializeField, Tooltip("成功拾取道具時（補品已滿而未拾取時不播）。")]
        private SoundCue pickupCue;

        [SerializeField, Tooltip("使用補充點（廢品堆、補給點）時。")]
        private SoundCue refillCue;

        [SerializeField, Tooltip("困難模式嘗試使用已耗盡補給點時（留空則靜音）。")]
        private SoundCue refillDepletedCue;

        [SerializeField, Tooltip("投擲物擲出時。")]
        private SoundCue throwCue;

        [SerializeField, Tooltip("進入傳送門、傳送開始時。")]
        private SoundCue portalCue;

        private ExplorationController _player;
        private PlayerThrower _thrower;
        private Rigidbody _rb;
        private float _strideAccumulated;
        private float _peakFallSpeed;
        private bool _wasGrounded = true;

        private void Awake()
        {
            _player = GetComponent<ExplorationController>();
            _thrower = GetComponent<PlayerThrower>();
            _rb = GetComponent<Rigidbody>();
            _player.Jumped += HandleJumped;
            _player.ActiveInWorldChanged += HandleActiveInWorldChanged;
            if (_thrower != null) _thrower.Thrown += HandleThrown;
            ResetMovementTracking();
        }

        private void OnDestroy()
        {
            if (_player != null)
            {
                _player.Jumped -= HandleJumped;
                _player.ActiveInWorldChanged -= HandleActiveInWorldChanged;
            }
            if (_thrower != null) _thrower.Thrown -= HandleThrown;
        }

        private void OnEnable()
        {
            PickupItem.PickedUp += HandlePickedUp;
            RefillPoint.Refilled += HandleRefilled;
            RefillPoint.RefillDepleted += HandleRefillDepleted;
            Portal.TransitionStarted += HandlePortalTransitionStarted;
        }

        private void OnDisable()
        {
            PickupItem.PickedUp -= HandlePickedUp;
            RefillPoint.Refilled -= HandleRefilled;
            RefillPoint.RefillDepleted -= HandleRefillDepleted;
            Portal.TransitionStarted -= HandlePortalTransitionStarted;
        }

        private void Update()
        {
            if (!_player.IsActiveInWorld || _rb == null) return;

            Vector3 velocity = _rb.linearVelocity;
            if (!_player.IsGrounded)
            {
                // 空中：記錄最大下落速度，腳步步距重置。
                if (-velocity.y > _peakFallSpeed) _peakFallSpeed = -velocity.y;
                _wasGrounded = false;
                _strideAccumulated = FootstepRules.StartValue(strideLength, firstStepFraction);
                return;
            }

            if (!_wasGrounded)
            {
                if (FootstepRules.ShouldPlayLanding(_peakFallSpeed, landingMinFallSpeed)) Play(landCue, transform.position);
                _wasGrounded = true;
                _peakFallSpeed = 0f;
            }

            float horizontalSpeed = new Vector2(velocity.x, velocity.z).magnitude;
            if (horizontalSpeed < minFootstepSpeed)
            {
                _strideAccumulated = FootstepRules.StartValue(strideLength, standstillStartFraction);
                return;
            }

            _strideAccumulated = FootstepRules.Advance(_strideAccumulated, horizontalSpeed * Time.deltaTime, strideLength, out bool step);
            if (step) Play(footstepCue, transform.position);
        }

        private void ResetMovementTracking()
        {
            _strideAccumulated = FootstepRules.StartValue(strideLength, standstillStartFraction);
            _peakFallSpeed = 0f;
            _wasGrounded = true;
        }

        private void HandleActiveInWorldChanged(bool active)
        {
            // 停放、凍結、傳送瞬移前後都重置，避免恢復時誤播落地或腳步。
            ResetMovementTracking();
        }

        private void HandleJumped() => Play(jumpCue, transform.position);

        private void HandleThrown() => Play(throwCue, transform.position);

        private void HandlePickedUp(Vector3 position) => Play(pickupCue, position);

        private void HandleRefilled(Vector3 position) => Play(refillCue, position);

        private void HandleRefillDepleted(Vector3 position) => Play(refillDepletedCue, position);

        private void HandlePortalTransitionStarted(Vector3 position) => Play(portalCue, position);

        private static void Play(SoundCue cue, Vector3 position)
        {
            if (cue != null) cue.Play(position);
        }
    }
}
