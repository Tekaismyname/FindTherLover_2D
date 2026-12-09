using UnityEngine;
using UnityEngine.SceneManagement;
using FindTheLover.Audio;
using FindTheLover.CameraSystem;
using FindTheLover.Crafting;
using FindTheLover.Enemies;
using FindTheLover.Items;
using FindTheLover.UI;

namespace FindTheLover.Core
{
    /// <summary>
    /// Logic Layer: Centralized Multi-Scene System Bootstrapper subscribing to SceneManager.sceneLoaded.
    /// Guarantees all runtime gameplay systems (GroundForageSpawner, CameraOcclusionFader, PlayerVitalHUDView,
    /// ObjectiveTrackerUI, MonsterGoldDropController, GameplayAudioBridge, PlayerGoldWallet, AudioManager)
    /// initialize cleanly EVERY time SampleScene loads — whether launched directly or transitioned from MenuGame.unity!
    /// </summary>
    public static class SceneSystemsBootstrapper
    {
        private static bool _registered;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            if (_registered)
            {
                SceneManager.sceneLoaded -= HandleSceneLoaded;
                _registered = false;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterSceneHook()
        {
            if (_registered) return;
            _registered = true;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            AudioManager.EnsureBootstrapped();
            PlayerGoldWallet.EnsureInstance();

            bool isGameplayScene = GameObject.Find("HUD_Canvas") != null || GameObject.Find("Quene_Player") != null;
            if (!isGameplayScene) return;

            GameplayAudioBridge.EnsureBootstrapped();
            MonsterGoldDropController.EnsureBootstrapped();
            ZonePatrolEnemySpawner.EnsureBootstrapped();
            BuildPlacementController.EnsureBootstrapped();
            GroundForageSpawner.EnsureBootstrapped();
            CameraOcclusionFader.EnsureBootstrapped();
            PlayerVitalHUDView.EnsureBootstrapped();
            ObjectiveTrackerUI.EnsureBootstrapped();
            IslandMapUI.EnsureBootstrapped();
        }
    }
}
