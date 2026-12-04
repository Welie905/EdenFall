using System.Collections.Generic;
using EdenFall.Core;
using NUnit.Framework;

namespace EdenFall.Tests.EditMode
{
    /// <summary>
    /// 驗證 docs/00_ARCHITECTURE.md §5.1 合法狀態轉換表與各狀態的輸入／暫停／存檔規則。
    /// </summary>
    public class GameStateRulesTests
    {
        private static readonly GameState[] AllStates =
        {
            GameState.Title, GameState.Exploration, GameState.Dialogue, GameState.Transitioning,
            GameState.Combat, GameState.Paused, GameState.Ending,
        };

        // 文件中的合法轉換（Paused 的恢復另外測）。
        private static readonly Dictionary<GameState, GameState[]> Allowed = new Dictionary<GameState, GameState[]>
        {
            { GameState.Title, new[] { GameState.Transitioning } },
            { GameState.Exploration, new[] { GameState.Dialogue, GameState.Transitioning, GameState.Paused } },
            { GameState.Dialogue, new[] { GameState.Exploration, GameState.Transitioning } },
            { GameState.Transitioning, new[] { GameState.Exploration, GameState.Combat, GameState.Title, GameState.Ending } },
            { GameState.Combat, new[] { GameState.Paused, GameState.Transitioning } },
            { GameState.Ending, new[] { GameState.Transitioning } },
        };

        /// <summary>非 Paused 狀態：只有表列轉換合法，其餘全部拒絕。</summary>
        [Test]
        public void NonPausedStates_FollowTransitionTable()
        {
            foreach (KeyValuePair<GameState, GameState[]> pair in Allowed)
            {
                var allowedTargets = new HashSet<GameState>(pair.Value);
                foreach (GameState to in AllStates)
                {
                    bool expected = allowedTargets.Contains(to);
                    bool actual = GameStateRules.IsTransitionAllowed(pair.Key, to, GameState.Exploration);
                    Assert.AreEqual(expected, actual, $"{pair.Key} → {to}");
                }
            }
        }

        /// <summary>Paused 只能恢復到暫停前狀態或進入 Transitioning。</summary>
        [TestCase(GameState.Exploration)]
        [TestCase(GameState.Combat)]
        public void Paused_CanOnlyResumeToPreviousOrTransition(GameState pausedFrom)
        {
            foreach (GameState to in AllStates)
            {
                bool expected = to == pausedFrom || to == GameState.Transitioning;
                Assert.AreEqual(expected, GameStateRules.IsTransitionAllowed(GameState.Paused, to, pausedFrom), $"Paused({pausedFrom}) → {to}");
            }
        }

        /// <summary>同狀態轉換一律拒絕。</summary>
        [Test]
        public void SelfTransition_IsRejected()
        {
            foreach (GameState state in AllStates)
            {
                Assert.IsFalse(GameStateRules.IsTransitionAllowed(state, state, GameState.Exploration), state.ToString());
            }
        }

        /// <summary>只有 Exploration 與 Combat 可按 ESC 暫停。</summary>
        [Test]
        public void OnlyExplorationAndCombat_ArePausable()
        {
            foreach (GameState state in AllStates)
            {
                bool expected = state == GameState.Exploration || state == GameState.Combat;
                Assert.AreEqual(expected, GameStateRules.IsPausable(state), state.ToString());
            }
        }

        /// <summary>只有探索暫停可以手動存檔，戰鬥暫停不行。</summary>
        [Test]
        public void ManualSave_OnlyWhenPausedFromExploration()
        {
            Assert.IsTrue(GameStateRules.CanManualSave(GameState.Paused, GameState.Exploration));
            Assert.IsFalse(GameStateRules.CanManualSave(GameState.Paused, GameState.Combat));
            Assert.IsFalse(GameStateRules.CanManualSave(GameState.Exploration, GameState.Exploration));
        }

        /// <summary>各狀態對應的輸入模式（docs/00 §5 表格）。</summary>
        [TestCase(GameState.Title, InputMode.UI)]
        [TestCase(GameState.Exploration, InputMode.Exploration)]
        [TestCase(GameState.Dialogue, InputMode.UI)]
        [TestCase(GameState.Transitioning, InputMode.Disabled)]
        [TestCase(GameState.Combat, InputMode.Combat)]
        [TestCase(GameState.Paused, InputMode.UI)]
        [TestCase(GameState.Ending, InputMode.UI)]
        public void InputMode_MatchesStateTable(GameState state, InputMode expected)
        {
            Assert.AreEqual(expected, GameStateRules.InputModeFor(state));
        }

        /// <summary>狀態機：暫停後恢復會回到暫停前狀態並觸發事件。</summary>
        [Test]
        public void StateMachine_PauseAndResume_RestoresPreviousState()
        {
            var machine = new GameStateMachine(GameState.Transitioning);
            var changes = new List<(GameState, GameState)>();
            machine.StateChanged += (from, to) => changes.Add((from, to));

            Assert.IsTrue(machine.TryChange(GameState.Combat));
            Assert.IsTrue(machine.TryChange(GameState.Paused));
            Assert.AreEqual(GameState.Combat, machine.PausedFrom);
            Assert.IsTrue(machine.TryResume());

            Assert.AreEqual(GameState.Combat, machine.Current);
            CollectionAssert.AreEqual(new[]
            {
                (GameState.Transitioning, GameState.Combat),
                (GameState.Combat, GameState.Paused),
                (GameState.Paused, GameState.Combat),
            }, changes);
        }

        /// <summary>狀態機：非法轉換不改變狀態也不觸發事件。</summary>
        [Test]
        public void StateMachine_IllegalTransition_IsIgnored()
        {
            var machine = new GameStateMachine(GameState.Transitioning);
            Assert.IsTrue(machine.TryChange(GameState.Title));
            int eventCount = 0;
            machine.StateChanged += (_, __) => eventCount++;

            Assert.IsFalse(machine.TryChange(GameState.Exploration));
            Assert.IsFalse(machine.TryChange(GameState.Paused));
            Assert.IsFalse(machine.TryResume());

            Assert.AreEqual(GameState.Title, machine.Current);
            Assert.AreEqual(0, eventCount);
        }
    }
}
