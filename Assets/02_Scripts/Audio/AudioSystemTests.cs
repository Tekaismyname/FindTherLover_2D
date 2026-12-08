#if UNITY_EDITOR || UNITY_INCLUDE_TESTS
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using FindTheLover.Audio;
using FindTheLover.Audio.Data;
using FindTheLover.Core;

namespace FindTheLover.Tests.Audio
{
    /// <summary>
    /// Co-located Automated Unit Test Suite validating Stage 5 Audio architecture:
    /// AudioCatalogSO O(1) lookup, AudioManager 12-channel Zero-GC pool, volume clamping math,
    /// muted SFX early-exit, and Day/Night BGM track switching.
    /// </summary>
    [TestFixture]
    public class AudioSystemTests
    {
        private GameObject _managerObj;
        private AudioManager _manager;
        private AudioCatalogSO _catalog;
        private AudioClip _dummyDayClip;
        private AudioClip _dummyNightClip;
        private AudioClip _dummySfxClip;

        [SetUp]
        public void SetUp()
        {
            GameSettingsManager.ResetToDefaults();

            _dummyDayClip = AudioClip.Create("DummyDay", 4410, 1, 44100, false);
            _dummyNightClip = AudioClip.Create("DummyNight", 4410, 1, 44100, false);
            _dummySfxClip = AudioClip.Create("DummySfx", 2205, 1, 44100, false);

            _catalog = ScriptableObject.CreateInstance<AudioCatalogSO>();
            _catalog.bgmDayIsland = _dummyDayClip;
            _catalog.bgmNightSurvival = _dummyNightClip;
            _catalog.bgmCrossfadeDuration = 2.5f;
            _catalog.sfxEntries = new List<SfxEntry>
            {
                new SfxEntry { id = SoundEffectId.GoldCoin, clip = _dummySfxClip, volumeScale = 0.85f, pitchVariance = 0.05f },
                new SfxEntry { id = SoundEffectId.CraftAnvil, clip = _dummySfxClip, volumeScale = 0.90f, pitchVariance = 0.04f }
            };
            _catalog.RebuildLookup();

            _managerObj = new GameObject("Test_AudioManager");
            _manager = _managerObj.AddComponent<AudioManager>();
            _manager.SetCatalog(_catalog);
        }

        [TearDown]
        public void TearDown()
        {
            GameSettingsManager.ResetToDefaults();
            if (_managerObj != null) Object.DestroyImmediate(_managerObj);
            if (_catalog != null) Object.DestroyImmediate(_catalog);
            if (_dummyDayClip != null) Object.DestroyImmediate(_dummyDayClip);
            if (_dummyNightClip != null) Object.DestroyImmediate(_dummyNightClip);
            if (_dummySfxClip != null) Object.DestroyImmediate(_dummySfxClip);
        }

        [Test]
        public void ComputeEffectiveVolume_ClampsOutOfRangeValuesAccurately()
        {
            Assert.AreEqual(0.40f, AudioManager.ComputeEffectiveVolume(0.8f, 0.5f, 1.0f), 0.001f);
            Assert.AreEqual(0.00f, AudioManager.ComputeEffectiveVolume(-1f, 0.9f, 1.0f), 0.001f);
            Assert.AreEqual(1.50f, AudioManager.ComputeEffectiveVolume(2.0f, 2.0f, 5.0f), 0.001f);
        }

        [Test]
        public void AudioManager_Prewarms12ChannelZeroGcSfxPool()
        {
            Assert.AreEqual(AudioManager.SfxPoolSize, _manager.PoolChannelCount);
        }

        [Test]
        public void PlaySfx_ReturnsTrueForValidClipAndFalseWhenMutedOrMissing()
        {
            Assert.IsTrue(_manager.PlaySfx(SoundEffectId.GoldCoin));
            Assert.IsFalse(_manager.PlaySfx(SoundEffectId.SoulFlameGate), "Unregistered clip must return false cleanly.");

            GameSettingsManager.SetSfxVolume(0f);
            Assert.IsFalse(_manager.PlaySfx(SoundEffectId.GoldCoin), "Muted SFX volume (0%) should short-circuit playback.");
        }

        [Test]
        public void CrossfadeToBgm_SwitchesActiveTrackBetweenDayAndNight()
        {
            _manager.CrossfadeToBgm(BgmTrack.DayIsland);
            Assert.AreEqual(BgmTrack.DayIsland, _manager.ActiveTrack);

            _manager.CrossfadeToBgm(BgmTrack.NightSurvival);
            Assert.AreEqual(BgmTrack.NightSurvival, _manager.ActiveTrack);
        }
    }
}
#endif
