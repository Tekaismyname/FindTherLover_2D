#if UNITY_EDITOR || UNITY_INCLUDE_TESTS
using NUnit.Framework;
using UnityEngine;
using FindTheLover.Player;
using FindTheLover.UI;

namespace FindTheLover.Environment.Puzzles
{
    /// <summary>
    /// Co-located Unit Tests for Torch duration balance, Soul Flame preservation,
    /// and Hotbar Slot 4 live flame formatting.
    /// </summary>
    public class TorchAndPuzzleTests
    {
        [Test]
        public void FormatTorchSlotLabel_FormatsNormalSoulAndUnlitStatesCleanly()
        {
            Assert.AreEqual("[4] 55s", HotbarUIView.FormatTorchSlotLabel(TorchFlameType.NormalFlame, 54.2f));
            Assert.AreEqual("[4] SOUL 38s", HotbarUIView.FormatTorchSlotLabel(TorchFlameType.SoulFlame, 37.6f));
            Assert.AreEqual("[4] UNLIT", HotbarUIView.FormatTorchSlotLabel(TorchFlameType.Unlit, 20f));
            Assert.AreEqual("[4] UNLIT", HotbarUIView.FormatTorchSlotLabel(TorchFlameType.NormalFlame, 0f));
            Assert.AreEqual("[4] UNLIT", HotbarUIView.FormatTorchSlotLabel(TorchFlameType.SoulFlame, -2f));
        }

        [Test]
        public void PlayerTorchController_PreservesSoulFlameWhenRefilledAtNormalBrazier()
        {
            GameObject go = new GameObject("TestTorchPlayer");
            try
            {
                var torch = go.AddComponent<PlayerTorchController>();
                torch.IgniteSoulFlame();
                Assert.IsTrue(torch.HasSoulFlame);
                Assert.GreaterOrEqual(torch.MaxBurnDuration, 55f);

                // Refilling at a Normal Checkpoint Brazier must top up duration without downgrading SoulFlame!
                torch.IgniteNormalFlame();
                Assert.AreEqual(TorchFlameType.SoulFlame, torch.CurrentFlameType);
                Assert.IsTrue(torch.HasSoulFlame);
                Assert.AreEqual(torch.MaxBurnDuration, torch.RemainingBurnTime, 0.01f);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
#endif
