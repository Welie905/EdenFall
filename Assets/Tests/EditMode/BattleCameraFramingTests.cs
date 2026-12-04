using EdenFall.Combat;
using NUnit.Framework;

namespace EdenFall.Tests.EditMode
{
    /// <summary>
    /// BattleCameraFraming：整場入鏡所需正交尺寸與跟隨夾值（戰場邊界即鏡頭邊界，角色不出畫面）。
    /// </summary>
    public class BattleCameraFramingTests
    {
        private const float MinX = 990f;
        private const float MaxX = 1010f;
        private const float Padding = 0.5f;
        private const float BaseSize = 4.5f;

        [TestCase(16f / 9f, TestName = "16比9")]
        [TestCase(16f / 10f, TestName = "16比10")]
        [TestCase(4f / 3f, TestName = "4比3")]
        [TestCase(21f / 9f, TestName = "21比9")]
        public void RequiredSize_ShowsWholeArenaPlusPadding(float aspect)
        {
            float size = BattleCameraFraming.RequiredOrthoSize(MinX, MaxX, Padding, aspect, BaseSize);
            float halfView = size * aspect;
            Assert.GreaterOrEqual(halfView + 1e-4f, (MaxX - MinX) * 0.5f + Padding, "左右邊界（含邊距）必須完整入鏡");
            Assert.GreaterOrEqual(size, BaseSize, "不得小於場景設定的基準尺寸");
        }

        [Test]
        public void RequiredSize_169_Is10Point5OverAspect()
        {
            float size = BattleCameraFraming.RequiredOrthoSize(MinX, MaxX, Padding, 16f / 9f, BaseSize);
            Assert.AreEqual(10.5f / (16f / 9f), size, 1e-4f);
        }

        [Test]
        public void RequiredSize_InvalidAspect_FallsBackToBase()
        {
            Assert.AreEqual(BaseSize, BattleCameraFraming.RequiredOrthoSize(MinX, MaxX, Padding, 0f, BaseSize));
        }

        [Test]
        public void ClampCenter_ViewWiderThanArena_Centers()
        {
            Assert.AreEqual(1000f, BattleCameraFraming.ClampCenterX(990.4f, MinX, MaxX, 10.5f), 1e-4f);
        }

        [TestCase(990.4f, 998f, TestName = "貼左牆_相機停在左限")]
        [TestCase(1009.6f, 1002f, TestName = "貼右牆_相機停在右限")]
        [TestCase(1001f, 1001f, TestName = "中段_相機跟隨")]
        public void ClampCenter_FollowMode_StaysInsideArena(float targetX, float expected)
        {
            Assert.AreEqual(expected, BattleCameraFraming.ClampCenterX(targetX, MinX, MaxX, 8f), 1e-4f);
        }
    }
}
