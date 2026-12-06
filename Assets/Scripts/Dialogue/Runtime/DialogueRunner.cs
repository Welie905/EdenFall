using System;
using System.Collections.Generic;
using EdenFall.Core;

namespace EdenFall.Dialogue
{
    /// <summary>畫面上的一個選項（已依條件判定過）。</summary>
    public readonly struct DialogueChoiceOption
    {
        /// <summary>原始選項資料。</summary>
        public DialogueChoice Choice { get; }

        /// <summary>是否可選（反灰選項為 false）。</summary>
        public bool Available { get; }

        /// <summary>選項文字。</summary>
        public string Text => Choice != null ? Choice.text : string.Empty;

        /// <summary>建立選項。</summary>
        public DialogueChoiceOption(DialogueChoice choice, bool available)
        {
            Choice = choice;
            Available = available;
        }
    }

    /// <summary>
    /// 分支對話播放器（純邏輯，不依賴 MonoBehaviour，可 EditMode 測試）。
    /// 規則：
    /// 1. 依序播放台詞；條件不成立的句子跳過。
    /// 2. 句子有可選選項時停下等玩家選擇；選項全部隱藏或全部不可選時視為沒有選項（防軟鎖）。
    /// 3. 播到的句子與選到的選項，其資料指令依發生順序排入；對話正常結束時再接上途經每份對話資料的
    ///    <see cref="DialogueData.CommandsOnComplete"/>（依途經順序，同一份只排一次）。
    /// 4. 結果代碼：最後一個有填結果代碼的選項優先，否則取結束時所在那份對話資料的結果代碼。
    /// 只填台詞的舊資產在此規則下與 Phase 2 暫代服務的行為完全相同。
    /// </summary>
    public sealed class DialogueRunner
    {
        /// <summary>不經玩家操作連續自動前進（跳過／跳轉）的上限，超過視為資料形成無限迴圈而結束對話。</summary>
        public const int MaxAutoSteps = 512;

        private readonly IDialogueConditionEvaluator _conditions;
        private readonly List<DialogueCommand> _pathCommands = new List<DialogueCommand>();
        private readonly List<DialogueData> _visited = new List<DialogueData>();
        private readonly List<DialogueChoiceOption> _choices = new List<DialogueChoiceOption>();
        private readonly List<string> _choiceTrail = new List<string>();

        private DialogueData _current;
        private int _index;
        private string _resultOverride;
        private bool _finished = true;

        /// <summary>資料有問題時回報（例：找不到跳轉標籤）；由宿主決定如何記錄。</summary>
        public event Action<string> Warning;

        /// <summary>建立播放器。</summary>
        public DialogueRunner(IDialogueConditionEvaluator conditions)
        {
            _conditions = conditions ?? new DelegateConditionEvaluator(null);
        }

        /// <summary>起始的對話資料。</summary>
        public DialogueData Root { get; private set; }

        /// <summary>目前所在的對話資料（跨資產跳轉後會改變）。</summary>
        public DialogueData CurrentData => _current;

        /// <summary>目前的台詞；結束後為 null。</summary>
        public DialogueLine CurrentLine => !_finished && _current != null ? _current.Lines[_index] : null;

        /// <summary>目前句子的選項（已排除隱藏選項）。</summary>
        public IReadOnlyList<DialogueChoiceOption> Choices => _choices;

        /// <summary>目前句子是否等待玩家選擇。</summary>
        public bool HasChoices => !_finished && _choices.Count > 0;

        /// <summary>是否已結束（或尚未開始）。</summary>
        public bool IsFinished => _finished;

        /// <summary>本次對話選過的選項識別碼（依序）。</summary>
        public IReadOnlyList<string> ChoiceTrail => _choiceTrail;

        /// <summary>結果代碼（見類別說明第 4 點）。</summary>
        public string ResultCode
        {
            get
            {
                if (!string.IsNullOrEmpty(_resultOverride)) return _resultOverride;
                DialogueData last = _current != null ? _current : Root;
                return last != null ? last.ResultCode ?? string.Empty : string.Empty;
            }
        }

        /// <summary>開始播放；沒有任何可播句子時回傳 false 並維持結束狀態。</summary>
        public bool Start(DialogueData data)
        {
            Reset();
            if (data == null) return false;
            Root = data;
            _finished = false;
            EnterAt(data, 0);
            return !_finished;
        }

        /// <summary>前進到下一句；目前句子在等待選擇或已結束時回傳 false。</summary>
        public bool Advance()
        {
            if (_finished || HasChoices) return false;
            Follow(CurrentLine.next);
            return true;
        }

        /// <summary>選擇第 <paramref name="optionIndex"/> 個選項（索引對應 <see cref="Choices"/>）；不可選時回傳 false。</summary>
        public bool Choose(int optionIndex)
        {
            if (!HasChoices || optionIndex < 0 || optionIndex >= _choices.Count) return false;
            DialogueChoiceOption option = _choices[optionIndex];
            if (!option.Available) return false;

            DialogueChoice choice = option.Choice;
            _choiceTrail.Add(string.IsNullOrEmpty(choice.id) ? choice.text : choice.id);
            AppendCommands(choice.commands);
            if (!string.IsNullOrEmpty(choice.resultCode)) _resultOverride = choice.resultCode;
            Follow(choice.next);
            return true;
        }

        /// <summary>
        /// 對話正常結束時要執行的全部資料指令：途經句子與選項的指令，接著是途經每份對話資料的 CommandsOnComplete。
        /// 尚未結束時回傳空清單。
        /// </summary>
        public List<DialogueCommand> CollectCommandsOnComplete()
        {
            var result = new List<DialogueCommand>();
            if (!_finished || Root == null) return result;
            result.AddRange(_pathCommands);
            foreach (DialogueData data in _visited)
            {
                foreach (DialogueCommand command in data.CommandsOnComplete)
                {
                    if (command != null) result.Add(command);
                }
            }
            return result;
        }

        private void Reset()
        {
            Root = null;
            _current = null;
            _index = 0;
            _resultOverride = null;
            _finished = true;
            _pathCommands.Clear();
            _visited.Clear();
            _choices.Clear();
            _choiceTrail.Clear();
        }

        // 依跳轉設定前往下一句；未設定時照順序播下一句。
        private void Follow(DialogueJump jump)
        {
            if (jump == null || !jump.IsSet)
            {
                EnterAt(_current, _index + 1);
                return;
            }
            if (jump.targetLabel == DialogueData.EndLabel)
            {
                Finish();
                return;
            }

            DialogueData target = jump.targetDialogue != null ? jump.targetDialogue : _current;
            int index = 0;
            if (!string.IsNullOrEmpty(jump.targetLabel))
            {
                index = target.IndexOfLabel(jump.targetLabel);
                if (index < 0)
                {
                    Warn($"對話 {target.name} 找不到標籤「{jump.targetLabel}」，提前結束對話。");
                    Finish();
                    return;
                }
            }
            EnterAt(target, index);
        }

        // 從 (data, index) 起找第一個可播的句子；過程中跳過條件不成立的句子。
        private void EnterAt(DialogueData data, int index)
        {
            int steps = 0;
            while (true)
            {
                if (++steps > MaxAutoSteps)
                {
                    Warn($"對話 {Root.name} 連續自動前進超過 {MaxAutoSteps} 次，疑似跳轉形成迴圈，提前結束對話。");
                    Finish();
                    return;
                }
                if (data == null || index < 0 || index >= data.Lines.Count)
                {
                    if (data != null)
                    {
                        MarkVisited(data);
                        _current = data;
                    }
                    Finish();
                    return;
                }

                MarkVisited(data);
                _current = data;
                _index = index;
                DialogueLine line = data.Lines[index];
                if (line == null || !_conditions.AllMet(line.conditions))
                {
                    index++;
                    continue;
                }

                AppendCommands(line.commands);
                BuildChoices(line);
                return;
            }
        }

        private void BuildChoices(DialogueLine line)
        {
            _choices.Clear();
            if (line.choices == null || line.choices.Count == 0) return;

            bool anyAvailable = false;
            foreach (DialogueChoice choice in line.choices)
            {
                if (choice == null) continue;
                bool available = _conditions.AllMet(choice.conditions);
                if (!available && choice.whenUnavailable == DialogueChoiceUnavailableMode.Hide) continue;
                _choices.Add(new DialogueChoiceOption(choice, available));
                anyAvailable |= available;
            }

            if (!anyAvailable && _choices.Count > 0)
            {
                Warn($"對話 {_current.name} 第 {_index} 句的選項全部不可選，改為直接往下播，避免卡住。");
                _choices.Clear();
            }
        }

        private void AppendCommands(List<DialogueCommand> commands)
        {
            if (commands == null) return;
            foreach (DialogueCommand command in commands)
            {
                if (command != null) _pathCommands.Add(command);
            }
        }

        private void MarkVisited(DialogueData data)
        {
            if (!_visited.Contains(data)) _visited.Add(data);
        }

        private void Finish()
        {
            _finished = true;
            _choices.Clear();
        }

        private void Warn(string message)
        {
            Warning?.Invoke(message);
        }
    }
}
