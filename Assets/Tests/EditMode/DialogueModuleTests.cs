using System;
using System.Collections.Generic;
using System.Linq;
using EdenFall.Core;
using EdenFall.Dialogue;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace EdenFall.Tests.EditMode
{
    /// <summary>
    /// Phase 4 分支對話：DialogueRunner 播放規則、指令執行器，以及 Phase 2 既有對話資產的相容性。
    /// </summary>
    public class DialogueModuleTests
    {
        [Serializable]
        private class DataDto
        {
            public List<DialogueLine> lines = new List<DialogueLine>();
            public List<DialogueCommand> commandsOnComplete = new List<DialogueCommand>();
            public string resultCode = string.Empty;
        }

        private readonly List<Object> _created = new List<Object>();
        private readonly List<string> _warnings = new List<string>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object obj in _created)
            {
                if (obj != null) Object.DestroyImmediate(obj);
            }
            _created.Clear();
            _warnings.Clear();
        }

        // ---- 建構輔助 ----

        private DialogueData Data(string name, string resultCode, params DialogueLine[] lines)
        {
            return Data(name, resultCode, new List<DialogueCommand>(), lines);
        }

        private DialogueData Data(string name, string resultCode, List<DialogueCommand> onComplete, params DialogueLine[] lines)
        {
            var data = ScriptableObject.CreateInstance<DialogueData>();
            data.name = name;
            var dto = new DataDto { lines = lines.ToList(), commandsOnComplete = onComplete, resultCode = resultCode };
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(dto), data);
            _created.Add(data);
            return data;
        }

        private static DialogueLine Line(string text, string id = "")
        {
            return new DialogueLine { text = text, id = id };
        }

        private static DialogueChoice Choice(string text, string jumpLabel = "", string resultCode = "")
        {
            return new DialogueChoice { id = text, text = text, resultCode = resultCode, next = new DialogueJump { targetLabel = jumpLabel } };
        }

        private static DialogueCommand Cmd(DialogueCommandType type, string argument)
        {
            return new DialogueCommand { type = type, argument = argument };
        }

        private static StateCondition Flag(string key)
        {
            return new StateCondition { type = StateConditionType.FlagSet, key = key };
        }

        private DialogueRunner Runner(params string[] setFlags)
        {
            var flags = new HashSet<string>(setFlags);
            var runner = new DialogueRunner(new DelegateConditionEvaluator(c =>
                c.type == StateConditionType.FlagSet ? flags.Contains(c.key) :
                c.type == StateConditionType.FlagNotSet ? !flags.Contains(c.key) : true));
            runner.Warning += _warnings.Add;
            return runner;
        }

        private static List<string> PlayLinear(DialogueRunner runner)
        {
            var texts = new List<string>();
            int guard = 0;
            while (!runner.IsFinished && guard++ < 100)
            {
                texts.Add(runner.CurrentLine.text);
                runner.Advance();
            }
            return texts;
        }

        // ---- 線性（Phase 2 格式）----

        [Test]
        public void Linear_PlaysAllLinesInOrder_AndKeepsDataResultAndCommands()
        {
            DialogueData data = Data("Linear", "StartLeaderBattle",
                new List<DialogueCommand> { Cmd(DialogueCommandType.TakeKeyItem, "ExitVisa") },
                Line("a"), Line("b"), Line("c"));
            DialogueRunner runner = Runner();

            Assert.IsTrue(runner.Start(data));
            CollectionAssert.AreEqual(new[] { "a", "b", "c" }, PlayLinear(runner));
            Assert.IsTrue(runner.IsFinished);
            Assert.AreEqual("StartLeaderBattle", runner.ResultCode);
            List<DialogueCommand> commands = runner.CollectCommandsOnComplete();
            Assert.AreEqual(1, commands.Count);
            Assert.AreEqual("ExitVisa", commands[0].argument);
        }

        [Test]
        public void Start_ReturnsFalse_WhenNoPlayableLine()
        {
            DialogueLine gated = Line("hidden");
            gated.conditions.Add(Flag("Never"));
            DialogueRunner runner = Runner();

            Assert.IsFalse(runner.Start(Data("Empty", "")));
            Assert.IsFalse(runner.Start(Data("AllSkipped", "", gated)));
            Assert.IsTrue(runner.IsFinished);
        }

        [Test]
        public void ConditionalLine_SkippedWhenUnmet_PlayedWhenMet()
        {
            DialogueLine gated = Line("only-after-flag");
            gated.conditions.Add(Flag("RebelLeaderDefeated"));
            gated.commands.Add(Cmd(DialogueCommandType.SetStoryFlag, "GatedCommand"));
            DialogueData data = Data("Cond", "", Line("a"), gated, Line("c"));

            DialogueRunner without = Runner();
            without.Start(data);
            CollectionAssert.AreEqual(new[] { "a", "c" }, PlayLinear(without));
            Assert.IsEmpty(without.CollectCommandsOnComplete(), "被跳過的句子不可排入指令");

            DialogueRunner with = Runner("RebelLeaderDefeated");
            with.Start(data);
            CollectionAssert.AreEqual(new[] { "a", "only-after-flag", "c" }, PlayLinear(with));
            Assert.AreEqual("GatedCommand", with.CollectCommandsOnComplete().Single().argument);
        }

        // ---- 選項 ----

        [Test]
        public void Choice_JumpsToLabel_OverridesResult_AndQueuesOnlyChosenBranch()
        {
            DialogueLine question = Line("q");
            DialogueChoice fight = Choice("fight", "FightBranch", "StartLeaderBattle");
            fight.commands.Add(Cmd(DialogueCommandType.SetStoryFlag, "ChoseFight"));
            DialogueChoice leave = Choice("leave", "LeaveBranch");
            leave.commands.Add(Cmd(DialogueCommandType.SetStoryFlag, "ChoseLeave"));
            question.choices.Add(fight);
            question.choices.Add(leave);

            DialogueLine fightLine = Line("fight-line", "FightBranch");
            fightLine.next.targetLabel = DialogueData.EndLabel;
            DialogueData data = Data("Branch", "Default", question, fightLine, Line("leave-line", "LeaveBranch"));

            DialogueRunner runner = Runner();
            runner.Start(data);
            Assert.IsTrue(runner.HasChoices);
            Assert.AreEqual(2, runner.Choices.Count);
            Assert.IsFalse(runner.Advance(), "等待選擇時不可推進");

            Assert.IsTrue(runner.Choose(0));
            Assert.AreEqual("fight-line", runner.CurrentLine.text);
            runner.Advance();
            Assert.IsTrue(runner.IsFinished, "跳到 END 應直接結束，不播 leave-line");
            Assert.AreEqual("StartLeaderBattle", runner.ResultCode);
            Assert.AreEqual("ChoseFight", runner.CollectCommandsOnComplete().Single().argument);
            CollectionAssert.AreEqual(new[] { "fight" }, runner.ChoiceTrail);

            DialogueRunner other = Runner();
            other.Start(data);
            other.Choose(1);
            CollectionAssert.AreEqual(new[] { "leave-line" }, PlayLinear(other));
            Assert.AreEqual("Default", other.ResultCode, "沒有覆寫時沿用資料的結果代碼");
            Assert.AreEqual("ChoseLeave", other.CollectCommandsOnComplete().Single().argument);
        }

        [Test]
        public void Choice_WithoutJump_ContinuesWithNextLine()
        {
            DialogueLine question = Line("q");
            question.choices.Add(Choice("ok"));
            DialogueData data = Data("NoJump", "", question, Line("after"));

            DialogueRunner runner = Runner();
            runner.Start(data);
            runner.Choose(0);
            Assert.AreEqual("after", runner.CurrentLine.text);
        }

        [Test]
        public void Choice_UnavailableHiddenOrDisabled_PerSetting()
        {
            DialogueLine question = Line("q");
            DialogueChoice hidden = Choice("hidden");
            hidden.conditions.Add(Flag("Never"));
            DialogueChoice disabled = Choice("disabled");
            disabled.conditions.Add(Flag("Never"));
            disabled.whenUnavailable = DialogueChoiceUnavailableMode.ShowDisabled;
            question.choices.Add(hidden);
            question.choices.Add(disabled);
            question.choices.Add(Choice("open"));

            DialogueRunner runner = Runner();
            runner.Start(Data("Avail", "", question, Line("after")));
            Assert.AreEqual(2, runner.Choices.Count);
            Assert.AreEqual("disabled", runner.Choices[0].Text);
            Assert.IsFalse(runner.Choices[0].Available);
            Assert.IsFalse(runner.Choose(0), "反灰選項不可選");
            Assert.IsTrue(runner.Choose(1));
        }

        [Test]
        public void Choice_AllUnavailable_FallsThroughInsteadOfSoftLock()
        {
            DialogueLine question = Line("q");
            DialogueChoice disabled = Choice("disabled");
            disabled.conditions.Add(Flag("Never"));
            disabled.whenUnavailable = DialogueChoiceUnavailableMode.ShowDisabled;
            question.choices.Add(disabled);

            DialogueRunner runner = Runner();
            runner.Start(Data("SoftLock", "", question, Line("after")));
            Assert.IsFalse(runner.HasChoices);
            Assert.AreEqual(1, _warnings.Count);
            Assert.IsTrue(runner.Advance());
            Assert.AreEqual("after", runner.CurrentLine.text);
        }

        // ---- 跳轉 ----

        [Test]
        public void Jump_UnknownLabel_WarnsAndEnds()
        {
            DialogueLine first = Line("a");
            first.next.targetLabel = "Missing";
            DialogueRunner runner = Runner();
            runner.Start(Data("BadJump", "", first, Line("b")));
            runner.Advance();
            Assert.IsTrue(runner.IsFinished);
            Assert.AreEqual(1, _warnings.Count);
        }

        [Test]
        public void Jump_ToOtherDialogue_RunsBothCompleteCommands_AndUsesFinalResult()
        {
            DialogueData second = Data("Second", "FromSecond",
                new List<DialogueCommand> { Cmd(DialogueCommandType.SetStoryFlag, "SecondDone") },
                Line("s1"), Line("s2", "Mid"));
            DialogueLine first = Line("f1");
            first.next.targetDialogue = second;
            first.next.targetLabel = "Mid";
            DialogueData data = Data("First", "FromFirst",
                new List<DialogueCommand> { Cmd(DialogueCommandType.SetStoryFlag, "FirstDone") },
                first, Line("never"));

            DialogueRunner runner = Runner();
            runner.Start(data);
            CollectionAssert.AreEqual(new[] { "f1", "s2" }, PlayLinear(runner));
            Assert.AreSame(data, runner.Root);
            Assert.AreEqual("FromSecond", runner.ResultCode);
            CollectionAssert.AreEqual(new[] { "FirstDone", "SecondDone" },
                runner.CollectCommandsOnComplete().Select(c => c.argument).ToArray());
        }

        [Test]
        public void Jump_BackToEarlierLabel_AllowsRepeatingQuestion()
        {
            DialogueLine question = Line("q", "Ask");
            question.choices.Add(Choice("again", "Ask"));
            question.choices.Add(Choice("bye", DialogueData.EndLabel));
            DialogueRunner runner = Runner();
            runner.Start(Data("Loop", "", question));

            runner.Choose(0);
            Assert.AreEqual("q", runner.CurrentLine.text);
            runner.Choose(0);
            runner.Choose(1);
            Assert.IsTrue(runner.IsFinished);
            CollectionAssert.AreEqual(new[] { "again", "again", "bye" }, runner.ChoiceTrail);
        }

        // ---- 結果與指令 ----

        [Test]
        public void DialogueResult_NotCompleted_HasEmptyResultCode()
        {
            DialogueData data = Data("R", "Code");
            Assert.AreEqual(string.Empty, new DialogueResult(data, null, false, "Override").ResultCode);
            Assert.AreEqual("Override", new DialogueResult(data, null, true, "Override").ResultCode);
            Assert.AreEqual("Code", new DialogueResult(data, null, true).ResultCode);
        }

        [Test]
        public void CommandExecutor_RunsRegisteredInOrder_WarnsOnUnregistered()
        {
            var executor = new DialogueCommandExecutor();
            var log = new List<string>();
            executor.Register(DialogueCommandType.SetStoryFlag, arg => log.Add("flag:" + arg));
            executor.Register(DialogueCommandType.GiveKeyItem, arg => log.Add("give:" + arg));

            executor.Execute(new[]
            {
                Cmd(DialogueCommandType.GiveKeyItem, "A"),
                Cmd(DialogueCommandType.TakeKeyItem, "B"),
                Cmd(DialogueCommandType.SetStoryFlag, "C"),
            }, _warnings.Add);

            CollectionAssert.AreEqual(new[] { "give:A", "flag:C" }, log);
            Assert.AreEqual(1, _warnings.Count);
            Assert.IsTrue(DialogueCommandExecutor.CreateDefault().IsRegistered(DialogueCommandType.TakeKeyItem));
        }

        // ---- Phase 2 既有內容資產相容性（Phase 4 驗收閘門 #1）----

        [Test]
        public void ExistingDialogueAssets_PlayUnchangedInRunner()
        {
            string[] guids = AssetDatabase.FindAssets("t:DialogueData", new[] { "Assets/Data/Dialogue" });
            Assert.IsNotEmpty(guids, "找不到既有對話資產");
            int linearCount = 0;
            foreach (string guid in guids)
            {
                var data = AssetDatabase.LoadAssetAtPath<DialogueData>(AssetDatabase.GUIDToAssetPath(guid));
                // 只驗證線性（Phase 2 格式）資產；使用分支欄位的資產（例：_Test 的選項測試）不適用逐句比對。
                if (!IsLinear(data)) continue;
                linearCount++;
                DialogueRunner runner = Runner();
                Assert.IsTrue(runner.Start(data), data.name);
                List<string> played = PlayLinear(runner);
                CollectionAssert.AreEqual(data.Lines.Select(l => l.text).ToList(), played, data.name);
                Assert.AreEqual(data.ResultCode, runner.ResultCode, data.name);
                CollectionAssert.AreEqual(data.CommandsOnComplete.ToList(), runner.CollectCommandsOnComplete(), data.name);
            }
            Assert.Greater(linearCount, 0, "找不到線性對話資產");
            Assert.IsEmpty(_warnings);
        }

        private static bool IsLinear(DialogueData data)
        {
            return data.Lines.All(l => l == null
                || ((l.choices == null || l.choices.Count == 0)
                    && (l.conditions == null || l.conditions.Count == 0)
                    && (l.next == null || !l.next.IsSet)));
        }
    }
}
