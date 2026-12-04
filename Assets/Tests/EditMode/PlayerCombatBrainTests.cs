using System.Collections.Generic;
using EdenFall.Combat;
using NUnit.Framework;

namespace EdenFall.Tests.EditMode
{
    /// <summary>
    /// PlayerCombatBrain：零延遲輕擊轉蓄力、禁空中蓄力與落地取消、0.15s 輸入緩衝、閃避取消、格擋與 §2.4 受擊總則。
    /// </summary>
    public class PlayerCombatBrainTests
    {
        private const float Step = 0.01f;

        private PlayerCombatTuning _t;
        private PlayerCombatBrain _brain;
        private bool _canDrink;
        private int _healCompleted;
        private int _jumps;
        private int _dodges;
        private readonly List<PlayerAttackKind> _activeStarts = new List<PlayerAttackKind>();

        [SetUp]
        public void SetUp()
        {
            _t = new PlayerCombatTuning();
            _canDrink = true;
            _healCompleted = 0;
            _jumps = 0;
            _dodges = 0;
            _activeStarts.Clear();
            _brain = new PlayerCombatBrain(_t, () => _canDrink);
            _brain.HealCompleted += () => _healCompleted++;
            _brain.JumpStarted += () => _jumps++;
            _brain.DodgeStarted += () => _dodges++;
            _brain.AttackActiveStarted += (kind, combo) => _activeStarts.Add(kind);
            _brain.Begin(false);
        }

        private void Run(float seconds, bool grounded = true)
        {
            int steps = UnityEngine.Mathf.RoundToInt(seconds / Step);
            for (int i = 0; i < steps; i++) _brain.Tick(Step, grounded);
        }

        // ---- LMB 零延遲與蓄力 ----

        [Test]
        public void Attack_Press_EntersStartupImmediately()
        {
            _brain.PressAttack();
            Assert.AreEqual(PlayerCombatState.AttackStartup, _brain.State);
            Assert.AreEqual(PlayerAttackKind.Light, _brain.AttackKind);
            Assert.AreEqual(1, _brain.ComboIndex);
        }

        [Test]
        public void Attack_HoldPastThreshold_LightHitsThenCharges()
        {
            _brain.PressAttack();
            Run(0.30f);
            Assert.AreEqual(PlayerCombatState.Charging, _brain.State);
            CollectionAssert.AreEqual(new[] { PlayerAttackKind.Light }, _activeStarts, "按住也必須先打出第一段輕擊");
        }

        [Test]
        public void Attack_TapRelease_NoCharge()
        {
            _brain.PressAttack();
            Run(0.05f);
            _brain.ReleaseAttack();
            Run(0.6f);
            Assert.AreEqual(PlayerCombatState.IdleMove, _brain.State);
            CollectionAssert.AreEqual(new[] { PlayerAttackKind.Light }, _activeStarts);
        }

        [Test]
        public void Charge_ReleaseBeforeFull_CancelsWithoutHeavy()
        {
            _brain.PressAttack();
            Run(0.30f);
            Assume.That(_brain.State, Is.EqualTo(PlayerCombatState.Charging));
            Run(0.20f);
            _brain.ReleaseAttack();
            Assert.AreEqual(PlayerCombatState.AttackRecovery, _brain.State);
            Run(1f);
            CollectionAssert.DoesNotContain(_activeStarts, PlayerAttackKind.Heavy);
        }

        [Test]
        public void Charge_ReleaseWhenFull_ReleasesHeavy()
        {
            _brain.PressAttack();
            Run(0.30f);
            Run(_t.chargeFullTime + 0.02f);
            Assert.IsTrue(_brain.IsChargeFull);
            _brain.ReleaseAttack();
            Assert.AreEqual(PlayerAttackKind.Heavy, _brain.AttackKind);
            Run(0.15f);
            CollectionAssert.Contains(_activeStarts, PlayerAttackKind.Heavy);
        }

        [Test]
        public void AirAttack_HoldNeverCharges_LandingCancels()
        {
            _brain.PressJump();
            Assume.That(_jumps, Is.EqualTo(1));
            Run(0.15f, grounded: false);
            _brain.PressAttack();
            Assert.AreEqual(PlayerAttackKind.Air, _brain.AttackKind);
            Run(0.12f, grounded: false);
            Assert.AreNotEqual(PlayerCombatState.Charging, _brain.State);
            _brain.Tick(Step, true);
            Assert.AreEqual(PlayerCombatState.IdleMove, _brain.State, "空中普攻觸地應立即落地取消");
        }

        [Test]
        public void LightCombo_BufferedPresses_ChainToThree()
        {
            _brain.PressAttack();
            _brain.ReleaseAttack();
            Run(0.30f);
            _brain.PressAttack();
            _brain.ReleaseAttack();
            Run(0.10f);
            Assert.AreEqual(2, _brain.ComboIndex);
            Run(0.30f);
            _brain.PressAttack();
            _brain.ReleaseAttack();
            Run(0.10f);
            Assert.AreEqual(3, _brain.ComboIndex);
        }

        // ---- 0.15s 緩衝 ----

        [Test]
        public void Buffer_JumpDuringRecovery_FiresOnRecoveryEnd()
        {
            _brain.PressAttack();
            _brain.ReleaseAttack();
            // 推進到後搖只剩約 0.1s（小於 0.15s 緩衝窗口）。
            for (int i = 0; i < 100 && !(_brain.State == PlayerCombatState.AttackRecovery && _brain.StateTime >= _t.lightRecovery - 0.1f); i++)
            {
                _brain.Tick(Step, true);
            }
            Assume.That(_brain.State, Is.EqualTo(PlayerCombatState.AttackRecovery));
            _brain.PressJump();
            Assert.AreEqual(0, _jumps);
            Run(0.13f);
            Assert.AreEqual(1, _jumps, "緩衝的跳躍應在恢復可控第一幀觸發");
        }

        [Test]
        public void Buffer_Expires_After015s()
        {
            _brain.PressAttack();
            _brain.ReleaseAttack();
            Run(0.10f); // 判定中；後搖還有 0.26s
            _brain.PressJump();
            Run(0.40f);
            Assert.AreEqual(0, _jumps, "超過 0.15s 的緩衝應失效");
        }

        [Test]
        public void Buffer_KeepsHigherPriority()
        {
            _brain.PressAttack();
            _brain.ReleaseAttack();
            Run(0.24f);
            _brain.PressJump();
            _brain.PressPotion();
            Assert.AreEqual(CombatCommand.Jump, _brain.BufferedCommand);
        }

        [Test]
        public void Buffer_Airborne_DoesNotBufferBlockOrPotion()
        {
            _brain.PressJump();
            Run(0.15f, grounded: false);
            _brain.PressBlock();
            _brain.PressPotion();
            Assert.AreEqual(CombatCommand.None, _brain.BufferedCommand);
        }

        // ---- 閃避 ----

        [Test]
        public void Dodge_CancelsAttackAndCharge()
        {
            _brain.PressAttack();
            _brain.PressDodge();
            Assert.AreEqual(PlayerCombatState.Dodging, _brain.State);
            Assert.IsTrue(_brain.IsInvincible);
        }

        [Test]
        public void Dodge_CancelsHeal_WithoutConsuming()
        {
            _brain.PressPotion();
            Assume.That(_brain.State, Is.EqualTo(PlayerCombatState.Healing));
            Run(0.5f);
            _brain.PressDodge();
            Run(1.5f);
            Assert.AreEqual(0, _healCompleted, "被閃避取消的飲用不可扣道具");
        }

        [Test]
        public void Heal_Completes_AfterHealDuration()
        {
            _brain.PressPotion();
            Run(_t.healDuration + 0.02f);
            Assert.AreEqual(1, _healCompleted);
        }

        [Test]
        public void Heal_NotAllowed_WhenCannotDrink()
        {
            _canDrink = false;
            _brain.PressPotion();
            Assert.AreEqual(PlayerCombatState.IdleMove, _brain.State);
        }

        [Test]
        public void Dodge_Cooldown_BlocksSecondDodge()
        {
            _brain.PressDodge();
            Run(_t.dodgeInvincibleDuration + 0.02f);
            _brain.PressDodge();
            Run(0.2f);
            Assert.AreEqual(1, _dodges);
            Run(1.0f);
            _brain.PressDodge();
            Assert.AreEqual(2, _dodges);
        }

        // ---- 格擋與受擊總則 ----

        [Test]
        public void Block_WithinPerfectWindow_Parries()
        {
            _brain.PressBlock();
            Run(0.1f);
            Assert.AreEqual(HitOutcome.Parried, _brain.ReceiveHit(false));
            Assert.AreEqual(PlayerCombatState.ParryCounter, _brain.State);
            _brain.PressAttack();
            Assert.AreEqual(PlayerCombatState.AttackStartup, _brain.State, "彈反後 LMB 立即反擊");
        }

        [Test]
        public void Block_AfterWindow_NormalBlock_StaysBlocking()
        {
            _brain.PressBlock();
            Run(0.3f);
            Assert.AreEqual(HitOutcome.Blocked, _brain.ReceiveHit(false));
            Assert.AreEqual(PlayerCombatState.Blocking, _brain.State);
            Assert.IsTrue(_brain.IsBlockStunned);
            Assert.IsFalse(_brain.CanMoveHorizontally);
        }

        [Test]
        public void Block_Unblockable_TakesHit()
        {
            _brain.PressBlock();
            Run(0.05f);
            Assert.AreEqual(HitOutcome.Hit, _brain.ReceiveHit(true));
            Assert.AreEqual(PlayerCombatState.Hitstun, _brain.State);
        }

        [Test]
        public void Dodging_IgnoresHits()
        {
            _brain.PressDodge();
            Assert.AreEqual(HitOutcome.Ignored, _brain.ReceiveHit(false));
            Assert.AreEqual(HitOutcome.Ignored, _brain.ReceiveHit(true));
        }

        [Test]
        public void Healing_HitInterrupts_WithoutConsuming()
        {
            _brain.PressPotion();
            Run(0.5f);
            Assert.AreEqual(HitOutcome.Hit, _brain.ReceiveHit(false));
            Run(1.5f);
            Assert.AreEqual(0, _healCompleted);
        }

        [Test]
        public void OpeningStagger_BuffersThenRecovers()
        {
            _brain.Begin(true);
            Assert.AreEqual(PlayerCombatState.OpeningStagger, _brain.State);
            Run(_t.openingStaggerDuration - 0.05f);
            _brain.PressAttack();
            Assert.AreEqual(PlayerCombatState.OpeningStagger, _brain.State);
            Run(0.1f);
            Assert.AreEqual(PlayerCombatState.AttackStartup, _brain.State);
        }

        [Test]
        public void Kill_FromAnyState_IsDead_AndIgnoresInput()
        {
            _brain.PressAttack();
            _brain.Kill();
            Assert.IsTrue(_brain.IsDead);
            _brain.PressDodge();
            Assert.AreEqual(PlayerCombatState.Dead, _brain.State);
        }
    }
}
