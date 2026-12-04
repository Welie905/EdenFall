using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Exploration
{
    /// <summary>
    /// 掛在 Player3DRoot：3D 敵人碰到玩家時判定開戰型態並發出開戰請求（docs/01 §5.1）。
    /// 玩家背對敵人（<c>Dot(playerForward, toPlayerFromEnemy) &gt; 0</c>）或敵人衝刺中 → 敵先碰到（玩家開場硬直）；
    /// 否則正面接觸。只在 Exploration 狀態生效；也持有玩家的 3 秒無敵（敗北還原後）。
    /// </summary>
    [RequireComponent(typeof(ExplorationController))]
    [DisallowMultipleComponent]
    public sealed class EncounterTrigger : MonoBehaviour
    {
        [SerializeField, Tooltip("無敵閃爍的視覺根物件（通常是 Visuals）。")]
        private GameObject visuals;

        private readonly InvincibilityBlink _blink = new InvincibilityBlink();
        private ExplorationController _player;

        /// <summary>玩家是否處於遇敵無敵。</summary>
        public bool IsInvincible => _blink.IsActive;

        private void Awake()
        {
            _player = GetComponent<ExplorationController>();
        }

        private void Update()
        {
            if (_player.IsActiveInWorld) _blink.Tick(Time.deltaTime);
        }

        /// <summary>給予玩家遇敵無敵（敗北還原後）。</summary>
        public void GrantInvincibility(float duration)
        {
            _blink.Start(duration, visuals);
        }

        /// <summary>由 ExplorationEnemy 在接觸時呼叫。</summary>
        public void HandleEnemyContact(ExplorationEnemy enemy)
        {
            if (enemy == null || IsInvincible || !_player.IsActiveInWorld) return;
            EncounterRequests.RequestEnemyEncounter(enemy, Classify(enemy));
        }

        /// <summary>判定開戰型態（正面接觸或敵先碰到）。</summary>
        public EncounterType Classify(ExplorationEnemy enemy)
        {
            Vector3 toPlayerFromEnemy = transform.position - enemy.transform.position;
            toPlayerFromEnemy.y = 0f;
            Vector3 forward = transform.forward;
            forward.y = 0f;
            bool playerFacingAway = Vector3.Dot(forward.normalized, toPlayerFromEnemy.normalized) > 0f;
            return playerFacingAway || enemy.IsDashing ? EncounterType.EnemyAmbush : EncounterType.Normal;
        }
    }
}
