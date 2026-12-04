using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Exploration
{
    /// <summary>
    /// 掛在 Player3DRoot：每幀在半徑內找最近的 <see cref="Interactable"/>，經 <see cref="ExplorationEvents"/> 發布 F 提示；
    /// 按 F 時互動。只在 Exploration 狀態且玩家在世界中活動時生效。
    /// </summary>
    [RequireComponent(typeof(ExplorationController))]
    [DisallowMultipleComponent]
    public sealed class PlayerInteractor : MonoBehaviour
    {
        [SerializeField, Tooltip("互動偵測半徑（公尺）。")]
        private float radius = 1.6f;

        [SerializeField, Tooltip("可互動物件所在的 Layer。")]
        private LayerMask interactableLayers;

        private static readonly Collider[] s_hits = new Collider[16];
        private ExplorationController _player;
        private InputReader _input;
        private GameStateManager _state;
        private Interactable _current;
        private string _shownPrompt;

        /// <summary>目前提示中的互動對象。</summary>
        public Interactable Current => _current;

        private void Reset()
        {
            interactableLayers = LayerMask.GetMask("Interactable");
        }

        private void Awake()
        {
            _player = GetComponent<ExplorationController>();
        }

        private void Start()
        {
            CoreServices.WhenReady(Bind);
        }

        private void OnDestroy()
        {
            if (_input != null) _input.InteractPressed -= HandleInteract;
        }

        private void Bind()
        {
            if (this == null) return;
            CoreServices.TryGet(out _state);
            if (CoreServices.TryGet(out _input)) _input.InteractPressed += HandleInteract;
        }

        private void Update()
        {
            bool active = _state != null && _state.CurrentState == GameState.Exploration && _player.IsActiveInWorld;
            SetCurrent(active ? FindNearest() : null);
        }

        private Interactable FindNearest()
        {
            int count = Physics.OverlapSphereNonAlloc(transform.position, radius, s_hits, interactableLayers, QueryTriggerInteraction.Collide);
            Interactable best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                Interactable candidate = s_hits[i] != null ? s_hits[i].GetComponentInParent<Interactable>() : null;
                s_hits[i] = null;
                if (candidate == null || !candidate.CanInteract) continue;
                float distance = (candidate.transform.position - transform.position).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = candidate;
                }
            }
            return best;
        }

        private void SetCurrent(Interactable next)
        {
            _current = next;
            string prompt = next != null ? next.Prompt : null;
            if (prompt == _shownPrompt) return;
            _shownPrompt = prompt;
            ExplorationEvents.RaiseInteractPromptChanged(prompt);
        }

        private void HandleInteract()
        {
            if (_state == null || _state.CurrentState != GameState.Exploration || !_player.IsActiveInWorld) return;
            Interactable target = FindNearest();
            if (target != null) target.Interact(_player);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.9f, 0.2f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}
