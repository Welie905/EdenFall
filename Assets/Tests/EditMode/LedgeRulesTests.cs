using EdenFall.Core;
using NUnit.Framework;
using UnityEngine;

namespace EdenFall.Tests.EditMode
{
    /// <summary>
    /// 掛邊外推：方向遠離接觸點且只取水平、上升中不推、正下方與關閉時不推。
    /// </summary>
    public class LedgeRulesTests
    {
        [Test]
        public void PushVelocity_ContactOnLeft_PushesRightHorizontally()
        {
            Vector3 v = LedgeRules.PushVelocity(new Vector3(0f, 1f, 0f), new Vector3(-0.3f, 0f, 0f), 0f, 2f);
            Assert.AreEqual(2f, v.x, 1e-5f);
            Assert.AreEqual(0f, v.y, 1e-5f);
            Assert.AreEqual(0f, v.z, 1e-5f);
        }

        [Test]
        public void PushVelocity_Rising_NoPush()
        {
            Assert.AreEqual(Vector3.zero, LedgeRules.PushVelocity(Vector3.up, new Vector3(-0.3f, 0f, 0f), 3f, 2f));
        }

        [Test]
        public void PushVelocity_ContactStraightBelowOrDisabled_NoPush()
        {
            Assert.AreEqual(Vector3.zero, LedgeRules.PushVelocity(Vector3.up, Vector3.zero, 0f, 2f));
            Assert.AreEqual(Vector3.zero, LedgeRules.PushVelocity(Vector3.up, new Vector3(-0.3f, 0f, 0f), 0f, 0f));
        }
    }
}
