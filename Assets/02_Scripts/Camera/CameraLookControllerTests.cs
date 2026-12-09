#if UNITY_EDITOR || UNITY_INCLUDE_TESTS
using NUnit.Framework;
using UnityEngine;

namespace FindTheLover.CameraSystem
{
    /// <summary>
    /// Co-Located QA Unit Tests verifying Fixed HD-2D Diorama camera framing math
    /// and horizontal/vertical lock invariants.
    /// </summary>
    public class CameraLookControllerTests
    {
        [Test]
        public void TC_CAM_01_DioramaPosition_ElevatedNorthFacingOffsetMatchesDistance()
        {
            Vector3 target = new Vector3(10f, 6f, -20f);
            Vector3 offset = new Vector3(0f, 1.35f, 0f);
            Vector3 camPos = CameraLookController.ComputeDioramaCameraPosition(
                target, offset, pitchDeg: 28f, yawDeg: 0f, camDistance: 21.5f);

            Vector3 pivot = target + offset;
            // Must sit south (-Z) and elevated (+Y) behind target at exact 21.5m distance
            Assert.AreEqual(21.5f, Vector3.Distance(camPos, pivot), 0.01f);
            Assert.Greater(camPos.y, pivot.y + 9.5f);
            Assert.Less(camPos.z, pivot.z - 18.0f);
            Assert.AreEqual(pivot.x, camPos.x, 0.01f);
        }

        [Test]
        public void TC_CAM_02_DioramaPosition_ClampsUnsafeNearZeroDistance()
        {
            Vector3 target = Vector3.zero;
            Vector3 camPos = CameraLookController.ComputeDioramaCameraPosition(
                target, Vector3.zero, pitchDeg: 28f, yawDeg: 0f, camDistance: -5f);

            Assert.AreEqual(2f, Vector3.Distance(camPos, target), 0.01f);
        }

        [Test]
        public void TC_CAM_03_LegacyComputeTargetAngles_LocksVerticalPitchWhenEnabled()
        {
            Vector2 angles = CameraLookController.ComputeTargetAngles(
                currentTargetYaw: 0f,
                currentTargetPitch: 15f,
                lookDelta: new Vector2(10f, 99f),
                sensitivityX: 0.2f,
                sensitivityY: 0.2f,
                invertY: false,
                minPitch: -20f,
                maxPitch: 60f,
                lockVertical: true,
                lockedPitch: 28f);

            Assert.AreEqual(2f, angles.x, 0.001f);
            Assert.AreEqual(28f, angles.y, 0.001f);
        }

        [Test]
        public void TC_CAM_04_ScrollZoom_ZoomsInAndOutWithinClampedBounds()
        {
            // Scroll up (+120) zooms IN (decreases distance)
            float zoomedIn = CameraLookController.ComputeNextZoomDistance(21.5f, 120f, 2.2f, 13.5f, 30f);
            Assert.AreEqual(19.3f, zoomedIn, 0.001f);

            // Scroll down (-120) zooms OUT (increases distance)
            float zoomedOut = CameraLookController.ComputeNextZoomDistance(21.5f, -120f, 2.2f, 13.5f, 30f);
            Assert.AreEqual(23.7f, zoomedOut, 0.001f);

            // Clamp boundaries
            Assert.AreEqual(13.5f, CameraLookController.ComputeNextZoomDistance(14.0f, 120f, 2.2f, 13.5f, 30f), 0.001f);
            Assert.AreEqual(30.0f, CameraLookController.ComputeNextZoomDistance(29.5f, -120f, 2.2f, 13.5f, 30f), 0.001f);
        }

        [Test]
        public void TC_WATER_01_WaterBoundary_BlocksSubmergedTerrainButAllowsBridgeCrossing()
        {
            // Submerged ocean floor without bridge -> BLOCKED
            Assert.IsTrue(FindTheLover.PlayerLocomotion.PlayerLocomotion.IsPointBlockedByWater(
                terrainHeight: 4.8f, waterLevel: 5.2f, shoreMargin: 0.34f, hasBridgeFloorAboveWater: false));

            // Dry beach above water + shoreMargin -> ALLOWED
            Assert.IsFalse(FindTheLover.PlayerLocomotion.PlayerLocomotion.IsPointBlockedByWater(
                terrainHeight: 6.1f, waterLevel: 5.2f, shoreMargin: 0.34f, hasBridgeFloorAboveWater: false));

            // Deep ocean floor WITH bridge deck overhead -> ALLOWED
            Assert.IsFalse(FindTheLover.PlayerLocomotion.PlayerLocomotion.IsPointBlockedByWater(
                terrainHeight: 2.0f, waterLevel: 5.2f, shoreMargin: 0.34f, hasBridgeFloorAboveWater: true));
        }
    }
}
#endif
