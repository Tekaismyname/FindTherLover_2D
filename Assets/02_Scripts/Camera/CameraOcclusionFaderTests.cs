#if UNITY_EDITOR || UNITY_INCLUDE_TESTS
using NUnit.Framework;
using UnityEngine;
using FindTheLover.CameraSystem;

namespace FindTheLover.Tests.CameraSystem
{
    /// <summary>
    /// Co-located Automated Unit Test Suite validating <see cref="CameraOcclusionFader.IsPointBlockingCameraRay"/>
    /// geometric see-through ray checks for trees standing between Camera and Quene.
    /// </summary>
    [TestFixture]
    public class CameraOcclusionFaderTests
    {
        [Test]
        public void IsPointBlockingCameraRay_ReturnsTrueWhenTreeSitsBetweenCameraAndPlayer()
        {
            Vector3 cam = new Vector3(0f, 5f, -10f);
            Vector3 player = new Vector3(0f, 2f, 0f);
            Vector3 treeCenter = new Vector3(0.4f, 3.5f, -5f);

            Assert.IsTrue(CameraOcclusionFader.IsPointBlockingCameraRay(cam, player, treeCenter, 1.85f));
        }

        [Test]
        public void IsPointBlockingCameraRay_ReturnsFalseWhenTreeIsBehindPlayerOrFarOffside()
        {
            Vector3 cam = new Vector3(0f, 5f, -10f);
            Vector3 player = new Vector3(0f, 2f, 0f);

            // Tree behind Quene should NEVER fade
            Vector3 behindPlayer = new Vector3(0f, 3f, 4f);
            Assert.IsFalse(CameraOcclusionFader.IsPointBlockingCameraRay(cam, player, behindPlayer, 2.0f));

            // Tree far to the side should NEVER fade
            Vector3 farLeft = new Vector3(-8f, 3f, -5f);
            Assert.IsFalse(CameraOcclusionFader.IsPointBlockingCameraRay(cam, player, farLeft, 1.85f));
        }

        [Test]
        public void ResolveSinglePropTransform_NeverReturnsMultiTreeParentContainer()
        {
            GameObject forestContainer = new GameObject("Forest_Container");
            GameObject treeA = new GameObject("Tree_A");
            treeA.transform.SetParent(forestContainer.transform);
            treeA.AddComponent<FindTheLover.Environment.ResourceNode>();
            GameObject childMesh = new GameObject("Tree_Mesh");
            childMesh.transform.SetParent(treeA.transform);

            for (int i = 0; i < 10; i++)
            {
                GameObject other = new GameObject($"Tree_Other_{i}");
                other.transform.SetParent(forestContainer.transform);
            }

            Transform resolved = CameraOcclusionFader.ResolveSinglePropTransform(childMesh.transform);
            Assert.AreEqual(treeA.transform, resolved, "Must resolve ONLY the single hit Tree_A, never the Forest_Container root!");
            Assert.AreNotEqual(forestContainer.transform, resolved);

            Object.DestroyImmediate(forestContainer);
        }

        [Test]
        public void ResourceNode_ComputeScaledDropCount_ScalesProportionallyWithSize()
        {
            int smallDrops = FindTheLover.Environment.ResourceNode.ComputeScaledDropCount(4, 0.72f);
            int largeDrops = FindTheLover.Environment.ResourceNode.ComputeScaledDropCount(4, 1.48f);

            Assert.AreEqual(3, smallDrops);
            Assert.AreEqual(6, largeDrops);
            Assert.Greater(largeDrops, smallDrops);
        }

        [Test]
        public void IsBoundsBlockingCameraRay_CatchesWideOakCanopyQuadInFrontOfPlayer()
        {
            // HD-2D elevated camera looking North at Quene
            Vector3 cam = new Vector3(0f, 11.4f, -19.0f);
            Vector3 playerHead = new Vector3(0f, 2.15f, 0f);

            // Wide thin 2.5D Oak billboard quad sitting 4m in front of Quene (high canopy center at y=4.5m)
            Bounds oakQuadInFront = new Bounds(new Vector3(0.5f, 4.5f, -4.0f), new Vector3(7.5f, 8.5f, 0.1f));
            Assert.IsTrue(CameraOcclusionFader.IsBoundsBlockingCameraRay(cam, playerHead, oakQuadInFront),
                "Oak tree canopy directly in front of Quene MUST trigger see-through fade!");

            // Adjacent Oak tree 7m to the right must NOT fade
            Bounds oakOffToRight = new Bounds(new Vector3(7.5f, 4.5f, -4.0f), new Vector3(7.5f, 8.5f, 0.1f));
            Assert.IsFalse(CameraOcclusionFader.IsBoundsBlockingCameraRay(cam, playerHead, oakOffToRight),
                "Adjacent clear tree to the side must NOT fade!");

            // Oak tree behind Quene must NOT fade
            Bounds oakBehind = new Bounds(new Vector3(0f, 4.5f, 5.0f), new Vector3(7.5f, 8.5f, 0.1f));
            Assert.IsFalse(CameraOcclusionFader.IsBoundsBlockingCameraRay(cam, playerHead, oakBehind));
        }

        [Test]
        public void MovementKeyRebind_TogglesWasdArrowsAndPersistsSingleKeyOverride()
        {
            FindTheLover.Core.GameSettingsManager.ResetToDefaults();
            Assert.AreEqual(UnityEngine.InputSystem.Key.W, FindTheLover.Core.GameSettingsManager.MoveUpKey);

            FindTheLover.Core.GameSettingsManager.ToggleMovementPreset();
            Assert.AreEqual(UnityEngine.InputSystem.Key.UpArrow, FindTheLover.Core.GameSettingsManager.MoveUpKey);
            Assert.AreEqual(UnityEngine.InputSystem.Key.LeftArrow, FindTheLover.Core.GameSettingsManager.MoveLeftKey);

            FindTheLover.Core.GameSettingsManager.SetSingleMovementKey(0, UnityEngine.InputSystem.Key.I);
            Assert.AreEqual(UnityEngine.InputSystem.Key.I, FindTheLover.Core.GameSettingsManager.MoveUpKey);

            // Restore clean WASD defaults after test
            FindTheLover.Core.GameSettingsManager.ResetToDefaults();
            Assert.AreEqual(UnityEngine.InputSystem.Key.W, FindTheLover.Core.GameSettingsManager.MoveUpKey);
        }
    }
}
#endif
