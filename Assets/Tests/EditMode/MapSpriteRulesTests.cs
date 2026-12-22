using EdenFall.Core;
using NUnit.Framework;
using UnityEngine;

namespace EdenFall.Tests.EditMode
{
    /// <summary>
    /// 主角探索動畫選圖：8 個朝向對應 5 組圖加翻轉、跟著鏡頭轉、連續圖取格與循環。
    /// </summary>
    public class MapSpriteRulesTests
    {
        private static readonly Vector3 TiltedCamera = new Vector3(0f, -1f, 1f);

        [TestCase(0f, MapSpriteDirection.Back, false)]
        [TestCase(45f, MapSpriteDirection.BackSide, false)]
        [TestCase(90f, MapSpriteDirection.Side, false)]
        [TestCase(135f, MapSpriteDirection.FrontSide, false)]
        [TestCase(179.9f, MapSpriteDirection.Front, false)]
        [TestCase(180.1f, MapSpriteDirection.Front, false)]
        [TestCase(225f, MapSpriteDirection.FrontSide, true)]
        [TestCase(270f, MapSpriteDirection.Side, true)]
        [TestCase(315f, MapSpriteDirection.BackSide, true)]
        [TestCase(359f, MapSpriteDirection.Back, false)]
        public void Resolve_EightDirections(float yaw, MapSpriteDirection expected, bool expectedMirror)
        {
            Vector3 facing = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Assert.AreEqual(expected, MapSpriteRules.Resolve(facing, TiltedCamera, out bool mirrored));
            Assert.AreEqual(expectedMirror, mirrored);
        }

        [Test]
        public void Resolve_IsRelativeToCamera()
        {
            Assert.AreEqual(MapSpriteDirection.Back, MapSpriteRules.Resolve(Vector3.right, new Vector3(1f, -1f, 0f), out _));
        }

        [TestCase(1f, -1f, 0.5f, 1f, 0.5f)]
        [TestCase(1f, -1f, -0.5f, -1f, 0.5f)]
        [TestCase(0f, -1f, 0f, 0f, 1f)]
        public void ShadowRotation_FacesLightButNeverFlipsAgainstCamera(float x, float y, float z, float expectedX, float expectedZ)
        {
            Vector3 forward = MapSpriteRules.ShadowRotation(new Vector3(x, y, z), TiltedCamera) * Vector3.forward;
            Assert.Less(Vector3.Distance(new Vector3(expectedX, 0f, expectedZ).normalized, forward), 1e-4f);
        }

        [Test]
        public void FrameScaleOffset_LoopsAndMirrorsWithinSameCell()
        {
            Vector4 normal = MapSpriteRules.FrameScaleOffset(11, 9, false);
            Vector4 mirrored = MapSpriteRules.FrameScaleOffset(11, 9, true);
            Assert.AreEqual(2f / 9f, normal.z, 1e-5f);
            Assert.AreEqual(normal.z + normal.x, mirrored.z, 1e-5f);
            Assert.AreEqual(normal.z, mirrored.z + mirrored.x, 1e-5f);
        }
    }
}
