using System;
using System.Collections;
using System.Collections.Generic;
using EdenFall.Core;
using NUnit.Framework;

namespace EdenFall.Tests.EditMode
{
    /// <summary>GuardedRoutine：巢狀協程攤平與例外攔截。</summary>
    public class GuardedRoutineTests
    {
        private static List<object> Drain(GuardedRoutine routine)
        {
            var yielded = new List<object>();
            while (routine.MoveNext()) yielded.Add(routine.Current);
            return yielded;
        }

        private static IEnumerator Inner(List<string> log)
        {
            log.Add("inner-start");
            yield return "a";
            log.Add("inner-end");
        }

        private static IEnumerator Outer(List<string> log)
        {
            log.Add("outer-start");
            yield return Inner(log);
            yield return "b";
            log.Add("outer-end");
        }

        private static IEnumerator ThrowsInNested()
        {
            yield return "before";
            yield return ThrowingInner();
            yield return "never";
        }

        private static IEnumerator ThrowingInner()
        {
            yield return "inner";
            throw new InvalidOperationException("boom");
        }

        [Test]
        public void NestedRoutines_AreFlattenedInOrder()
        {
            var log = new List<string>();
            var routine = new GuardedRoutine(Outer(log));

            List<object> yielded = Drain(routine);

            CollectionAssert.AreEqual(new object[] { "a", "b" }, yielded);
            CollectionAssert.AreEqual(new[] { "outer-start", "inner-start", "inner-end", "outer-end" }, log);
            Assert.IsFalse(routine.Failed);
        }

        [Test]
        public void ExceptionInNestedRoutine_IsCapturedAndStops()
        {
            var routine = new GuardedRoutine(ThrowsInNested());

            List<object> yielded = Drain(routine);

            CollectionAssert.AreEqual(new object[] { "before", "inner" }, yielded);
            Assert.IsTrue(routine.Failed);
            Assert.IsInstanceOf<InvalidOperationException>(routine.Error);
            Assert.IsFalse(routine.MoveNext());
        }

        [Test]
        public void NullYield_PassesThrough()
        {
            var routine = new GuardedRoutine(YieldNull());

            List<object> yielded = Drain(routine);

            Assert.AreEqual(1, yielded.Count);
            Assert.IsNull(yielded[0]);
            Assert.IsFalse(routine.Failed);
        }

        private static IEnumerator YieldNull()
        {
            yield return null;
        }
    }
}
