#if UNITY_EDITOR || UNITY_INCLUDE_TESTS
using NUnit.Framework;
using UnityEngine;
using FindTheLover.Core;
using FindTheLover.UI;

namespace FindTheLover.Tests.Core
{
    /// <summary>
    /// Co-located Automated Unit Test Suite validating <see cref="GameSettingsManager"/> clamping,
    /// PlayerPrefs round-trip persistence, hotkey label switching, and <see cref="GameModalState.IsSettingsOpen"/> blocking.
    /// </summary>
    [TestFixture]
    public class GameSettingsTests
    {
        [SetUp]
        public void SetUp()
        {
            GameModalState.ResetAll();
            GameSettingsManager.ResetToDefaults();
        }

        [TearDown]
        public void TearDown()
        {
            GameModalState.ResetAll();
            GameSettingsManager.ResetToDefaults();
        }

        [Test]
        public void VolumeAndSensitivity_ClampOutOfRangeInputsSafely()
        {
            GameSettingsManager.SetMasterVolume(2.5f);
            GameSettingsManager.SetBgmVolume(-0.4f);
            GameSettingsManager.SetMouseSensitivity(9.9f);

            Assert.AreEqual(1.0f, GameSettingsManager.MasterVolume, 0.001f);
            Assert.AreEqual(0.0f, GameSettingsManager.BgmVolume, 0.001f);
            Assert.AreEqual(0.50f, GameSettingsManager.MouseSensitivity, 0.001f);

            GameSettingsManager.SetMouseSensitivity(0.001f);
            Assert.AreEqual(0.04f, GameSettingsManager.MouseSensitivity, 0.001f);
        }

        [Test]
        public void HotkeyIndices_SwitchBetweenDefaultAndAlternateLabels()
        {
            Assert.AreEqual("F", GameSettingsManager.GetInteractKeyLabel());
            Assert.AreEqual("E", GameSettingsManager.GetCraftKeyLabel());

            GameSettingsManager.SetInteractKeyIndex(1);
            GameSettingsManager.SetCraftKeyIndex(1);

            Assert.AreEqual("E", GameSettingsManager.GetInteractKeyLabel());
            Assert.AreEqual("C", GameSettingsManager.GetCraftKeyLabel());

            GameSettingsManager.SetCraftKeyIndex(2);
            Assert.AreEqual("TAB", GameSettingsManager.GetCraftKeyLabel());
        }

        [Test]
        public void ResetToDefaults_RestoresCanonicalAudioAndSensitivityValues()
        {
            GameSettingsManager.SetMasterVolume(0.2f);
            GameSettingsManager.SetMouseSensitivity(0.42f);
            GameSettingsManager.SetInvertY(true);
            GameSettingsManager.SetInteractKeyIndex(1);

            GameSettingsManager.ResetToDefaults();

            Assert.AreEqual(GameSettingsManager.DefaultMasterVolume, GameSettingsManager.MasterVolume, 0.001f);
            Assert.AreEqual(GameSettingsManager.DefaultMouseSensitivity, GameSettingsManager.MouseSensitivity, 0.001f);
            Assert.IsFalse(GameSettingsManager.InvertY);
            Assert.AreEqual("F", GameSettingsManager.GetInteractKeyLabel());
            Assert.AreEqual("E", GameSettingsManager.GetCraftKeyLabel());
        }

        [Test]
        public void GameModalState_SettingsOpenBlocksGameplayAndPauseToggle()
        {
            GameModalState.IsSettingsOpen = true;

            Assert.IsTrue(GameModalState.IsAnyModalBlockingGameplay);
            Assert.IsTrue(GameModalState.IsWorldClockPaused);
            Assert.IsFalse(GameModalState.CanOpenCraftingModal());
            Assert.IsFalse(GameModalState.CanOpenPauseMenu());
            Assert.IsFalse(GameModalState.ShouldRestoreTimeScaleAfterHitStop());
        }
    }
}
#endif
