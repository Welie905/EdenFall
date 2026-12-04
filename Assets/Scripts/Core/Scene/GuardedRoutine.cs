using System;
using System.Collections;
using System.Collections.Generic;

namespace EdenFall.Core
{
    /// <summary>
    /// 把巢狀協程攤平執行的包裝器：被 yield 的 <see cref="IEnumerator"/> 由本類別逐步推進，
    /// 因此任一層拋出的例外都會被攔下（Unity 原生巢狀協程拋例外時，外層協程會永遠停住）。
    /// 其他 yield 指令（null、AsyncOperation、WaitForSeconds 等）原樣交給 Unity 處理。
    /// 純 C#、不依賴 Unity 物件，可直接 EditMode 測試。
    /// </summary>
    public sealed class GuardedRoutine : IEnumerator
    {
        private readonly Stack<IEnumerator> _stack = new Stack<IEnumerator>();
        private object _current;

        /// <summary>以根協程建立。</summary>
        public GuardedRoutine(IEnumerator root)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            _stack.Push(root);
        }

        /// <summary>執行途中拋出的例外；正常結束時為 null。</summary>
        public Exception Error { get; private set; }

        /// <summary>是否因例外而中止。</summary>
        public bool Failed => Error != null;

        /// <inheritdoc/>
        public object Current => _current;

        /// <summary>推進一步；遇到例外時記錄於 <see cref="Error"/> 並結束（不再往外拋）。</summary>
        public bool MoveNext()
        {
            while (_stack.Count > 0)
            {
                IEnumerator top = _stack.Peek();
                bool hasNext;
                try
                {
                    hasNext = top.MoveNext();
                }
                catch (Exception e)
                {
                    Error = e;
                    _stack.Clear();
                    _current = null;
                    return false;
                }

                if (!hasNext)
                {
                    _stack.Pop();
                    continue;
                }

                object yielded = top.Current;
                if (yielded is IEnumerator nested)
                {
                    _stack.Push(nested);
                    continue;
                }

                _current = yielded;
                return true;
            }

            _current = null;
            return false;
        }

        /// <summary>不支援重設。</summary>
        public void Reset() => throw new NotSupportedException();
    }
}
