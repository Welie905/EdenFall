using System.Collections.Generic;
using EdenFall.Core;
using UnityEngine;

namespace EdenFall.Combat
{
    /// <summary>
    /// 汽水工廠的可擊破水管閥門（docs/02 §5.1）：玩家攻擊（或反彈的投射物）命中且不在冷卻中時潑水，
    /// 對潑水範圍內的汽水系敵人與 Boss 施加【淋濕】（<see cref="EnemyCombatant.ApplyWet"/>，非汽水系不受影響），
    /// 之後進入冷卻。冷卻與淋濕秒數為 SerializeField；計時邏輯在 <see cref="ValveCooldown"/>／<see cref="WetStatus"/>。
    /// 閥門是戰場場景物件，戰場卸載即重置，戰後不殘留。
    /// 需要一個 Trigger Collider2D ＋ <see cref="Hurtbox2D"/> 放在 Enemy2D Layer，玩家的 Hitbox 才打得到。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WaterValveMechanism : MonoBehaviour, ICombatant
    {
        [Header("數值（docs/02 §5.1、§6）")]
        [SerializeField, Tooltip("潑水後的冷卻秒數（2026-12-05 定案 20.0：2 個閥門 × 淋濕 8s 小於冷卻，完美輪流仍有乾燥窗口）。")]
        private float valveCooldown = 20f;

        [SerializeField, Tooltip("潑水造成的淋濕秒數（重觸發重置、不疊加）。")]
        private float wetDuration = 8f;

        [Header("潑水範圍")]
        [SerializeField, Tooltip("潑水範圍中心相對閥門的偏移（公尺）。")]
        private Vector2 splashOffset = new Vector2(0f, -1.5f);

        [SerializeField, Tooltip("潑水範圍大小（公尺）。")]
        private Vector2 splashSize = new Vector2(7f, 4f);

        [SerializeField, Tooltip("要查詢的敵人受擊 Layer（Enemy2D）。")]
        private LayerMask enemyLayers;

        [Header("提示（可留空）")]
        [SerializeField, Tooltip("可潑水時持續顯示的提示（例如閥門亮藍色）。")]
        private CombatCue readyCue;

        [SerializeField, Tooltip("冷卻中顯示的提示；進度 = 冷卻完成比例（0～1）。")]
        private CombatCue cooldownCue;

        [SerializeField, Tooltip("潑水瞬間播放一次的提示（Trigger）。")]
        private CombatCue splashCue;

        private static readonly Collider2D[] s_results = new Collider2D[16];
        private readonly HashSet<EnemyCombatant> _splashed = new HashSet<EnemyCombatant>();
        private ValveCooldown _cooldown;

        /// <summary>是否可潑水。</summary>
        public bool IsReady => Cooldown.IsReady;
        /// <summary>剩餘冷卻秒數。</summary>
        public float CooldownRemaining => Cooldown.Remaining;
        /// <summary>冷卻秒數設定值。</summary>
        public float CooldownDuration => valveCooldown;
        /// <summary>淋濕秒數設定值。</summary>
        public float WetDuration => wetDuration;

        /// <summary>目前難度下的有效淋濕秒數（一般 8.0s；困難 7.0s）。</summary>
        public float EffectiveWetDuration => DifficultyManager.IsHardActive
            ? Mathf.Min(wetDuration, HardBossRules.HardWetDurationSeconds)
            : wetDuration;

        /// <summary>判斷指定世界座標是否落在本閥門的潑水範圍內（供困難模式 Boss 水閥門博弈感測）。</summary>
        public bool ContainsSplashPoint(Vector2 worldPoint)
        {
            Vector2 center = SplashCenter;
            Vector2 half = splashSize * 0.5f;
            return Mathf.Abs(worldPoint.x - center.x) <= half.x && Mathf.Abs(worldPoint.y - center.y) <= half.y;
        }

        /// <inheritdoc />
        public CombatTeam Team => CombatTeam.Enemy; // 讓玩家的 Hitbox 打得到
        /// <inheritdoc />
        public bool IsAlive => true;               // 閥門不會被打壞，冷卻後可再用
        /// <inheritdoc />
        public int Facing => 1;
        /// <inheritdoc />
        public Transform Root => transform;

        private ValveCooldown Cooldown => _cooldown ??= new ValveCooldown(valveCooldown);

        private void Reset()
        {
            enemyLayers = LayerMask.GetMask("Enemy2D");
        }

        private void Start()
        {
            RefreshCues();
        }

        private void Update()
        {
            if (Cooldown.IsReady) return;
            if (Cooldown.Tick(Time.deltaTime))
            {
#if UNITY_EDITOR || DEBUG
                Debug.Log($"[WaterValve] {name} 冷卻完畢，可再次潑水（t={Time.time:F2}）");
#endif
                RefreshCues();
                return;
            }
            if (cooldownCue != null) cooldownCue.SetProgress(CooldownProgress01);
        }

        private float CooldownProgress01 => valveCooldown <= 0f ? 1f : 1f - Mathf.Clamp(Cooldown.Remaining / valveCooldown, 0f, 1f);

        /// <inheritdoc />
        public bool ReceiveAttack(in AttackInfo info)
        {
            // 冷卻中回傳 false：反彈的投射物會穿過繼續飛。
            if (!Cooldown.TryTrigger())
            {
#if UNITY_EDITOR || DEBUG
                Debug.Log($"[WaterValve] {name} 冷卻中（剩 {Cooldown.Remaining:F1}s），這次攻擊無效");
#endif
                return false;
            }
            Splash();
            return true;
        }

        /// <inheritdoc />
        public void OnParried(ICombatant parrier) { }

        private void Splash()
        {
            _splashed.Clear();
            var filter = new ContactFilter2D { useTriggers = true, useLayerMask = true, layerMask = enemyLayers };
            int count = Physics2D.OverlapBox(SplashCenter, splashSize, 0f, filter, s_results);
            int wetCount = 0;
            float appliedWet = EffectiveWetDuration;
            for (int i = 0; i < count; i++)
            {
                Collider2D hit = s_results[i];
                s_results[i] = null;
                if (hit == null) continue;
                Hurtbox2D hurtbox = hit.GetComponent<Hurtbox2D>();
                if (hurtbox == null || !(hurtbox.Owner is EnemyCombatant enemy) || !_splashed.Add(enemy)) continue;
                if (enemy.ApplyWet(appliedWet)) wetCount++;
            }
#if UNITY_EDITOR || DEBUG
            Debug.Log($"[WaterValve] {name} 潑水！淋濕 {wetCount} 隻（範圍內敵人 {_splashed.Count}），冷卻 {valveCooldown:F1}s（t={Time.time:F2}）");
#endif
            if (splashCue != null) splashCue.Trigger();
            RefreshCues();
        }

        private void RefreshCues()
        {
            bool ready = Cooldown.IsReady;
            if (readyCue != null)
            {
                if (ready) readyCue.Play();
                else readyCue.Stop();
            }
            if (cooldownCue != null)
            {
                if (ready)
                {
                    cooldownCue.Stop();
                }
                else
                {
                    cooldownCue.Play();
                    cooldownCue.SetProgress(CooldownProgress01);
                }
            }
        }

        private Vector2 SplashCenter => (Vector2)transform.position + splashOffset;

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.15f);
            Vector3 center = transform.position + (Vector3)splashOffset;
            Gizmos.DrawCube(center, new Vector3(splashSize.x, splashSize.y, 0.05f));
        }
    }
}
