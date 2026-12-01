#if UNITY_EDITOR || UNITY_INCLUDE_TESTS
using NUnit.Framework;
using UnityEngine;

namespace FindTherLover.Player
{
    /// <summary>
    /// Co-located Unit Tests for frame-by-frame Modular Hand Socket pose evaluation & left-side mirroring.
    /// </summary>
    public class HandSocketFrameTests
    {
        [Test]
        public void ResolveFrameIndex_ClampsBoundariesAcross6Frames()
        {
            Assert.AreEqual(0, PlayerEquipment.ResolveFrameIndex(-0.5f, 6));
            Assert.AreEqual(0, PlayerEquipment.ResolveFrameIndex(0.00f, 6));
            Assert.AreEqual(2, PlayerEquipment.ResolveFrameIndex(0.40f, 6));
            Assert.AreEqual(3, PlayerEquipment.ResolveFrameIndex(0.55f, 6));
            Assert.AreEqual(5, PlayerEquipment.ResolveFrameIndex(0.99f, 6));
            Assert.AreEqual(5, PlayerEquipment.ResolveFrameIndex(1.50f, 6));
        }

        [Test]
        public void EvaluateFramePose_MirrorsXAndZAngleWhenFacingLeft()
        {
            var table = new PlayerEquipment.HandFramePose[]
            {
                new PlayerEquipment.HandFramePose(0.50f, -0.40f, -20f, 2),
                new PlayerEquipment.HandFramePose(0.98f,  0.20f, -42f, 2),
                new PlayerEquipment.HandFramePose(0.20f,  2.05f,  75f, 2)
            };

            var rightPose = PlayerEquipment.EvaluateFramePose(table, 0.50f, mirrorHorizontal: false);
            var leftPose = PlayerEquipment.EvaluateFramePose(table, 0.50f, mirrorHorizontal: true);

            Assert.AreEqual(0.98f, rightPose.localPosition.x, 0.001f);
            Assert.AreEqual(-0.98f, leftPose.localPosition.x, 0.001f);
            Assert.AreEqual(rightPose.localPosition.y, leftPose.localPosition.y, 0.001f);
            Assert.AreEqual(42f, leftPose.localZAngle, 0.001f);
            Assert.AreEqual(2, leftPose.sortingOffset);
        }

        [Test]
        public void EvaluateFramePose_NullOrEmptyTableReturnsSafeDefault()
        {
            var safePose = PlayerEquipment.EvaluateFramePose(null, 0.5f, mirrorHorizontal: true);
            Assert.AreEqual(Vector2.zero, safePose.localPosition);
            Assert.AreEqual(0f, safePose.localZAngle, 0.001f);
        }
    }
}
#endif
