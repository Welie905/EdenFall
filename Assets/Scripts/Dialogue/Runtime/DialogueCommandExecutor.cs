using System;
using System.Collections.Generic;
using EdenFall.Core;

namespace EdenFall.Dialogue
{
    /// <summary>
    /// 對話資料指令執行器：以「指令類型 → 處理函式」註冊表執行 <see cref="DialogueCommand"/>。
    /// 新增指令類型時只需在 Core 的列舉尾端加值，並在此註冊處理函式，不必改動 <see cref="DialogueRunner"/> 或呼叫端。
    /// </summary>
    public sealed class DialogueCommandExecutor
    {
        private readonly Dictionary<DialogueCommandType, Action<string>> _handlers = new Dictionary<DialogueCommandType, Action<string>>();

        /// <summary>註冊或覆寫某指令類型的處理函式。</summary>
        public void Register(DialogueCommandType type, Action<string> handler)
        {
            if (handler == null) _handlers.Remove(type);
            else _handlers[type] = handler;
        }

        /// <summary>是否已註冊某指令類型。</summary>
        public bool IsRegistered(DialogueCommandType type) => _handlers.ContainsKey(type);

        /// <summary>依序執行指令；未註冊的類型透過 <paramref name="warn"/> 回報並略過。</summary>
        public void Execute(IEnumerable<DialogueCommand> commands, Action<string> warn = null)
        {
            if (commands == null) return;
            foreach (DialogueCommand command in commands)
            {
                if (command == null) continue;
                if (_handlers.TryGetValue(command.type, out Action<string> handler)) handler(command.argument);
                else warn?.Invoke($"沒有註冊對話指令 {command.type} 的處理函式，已略過（參數：{command.argument}）。");
            }
        }

        /// <summary>建立預設執行器：給／收關鍵道具（InventoryManager）、設定旗標（StoryFlags）。單例於執行當下才查詢。</summary>
        public static DialogueCommandExecutor CreateDefault()
        {
            var executor = new DialogueCommandExecutor();
            executor.Register(DialogueCommandType.GiveKeyItem, id =>
            {
                if (CoreServices.TryGet(out InventoryManager inventory)) inventory.AddKeyItem(id);
            });
            executor.Register(DialogueCommandType.TakeKeyItem, id =>
            {
                if (CoreServices.TryGet(out InventoryManager inventory)) inventory.RemoveKeyItem(id);
            });
            executor.Register(DialogueCommandType.SetStoryFlag, key =>
            {
                if (CoreServices.TryGet(out StoryFlags flags)) flags.Set(key);
            });
            return executor;
        }
    }
}
