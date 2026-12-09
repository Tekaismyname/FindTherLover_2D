using UnityEngine;
using FindTheLover.CameraSystem;
using FindTheLover.Core;
using FindTheLover.Environment;

namespace FindTheLover.UI
{
    /// <summary>
    /// Logic & Flow Layer: Lightweight Game.unity startup coordinator replacing the old redundant in-scene MainMenu_Root.
    /// Consumes GameLaunchBridge intent from MenuGame.unity (NewSurvival -> Intro Cutscene, ContinueSave -> Load JSON),
    /// or enters live gameplay immediately when pressing Play directly inside Game.unity during development.
    /// </summary>
    public class GameSceneEntryController : MonoBehaviour
    {
        private void Start()
        {
            if (GameLaunchBridge.TryConsumeIntent(out MenuLaunchMode mode, out int worldSeed))
            {
                if (mode == MenuLaunchMode.NewSurvival)
                {
                    StartNewSurvivalJourney(worldSeed);
                    return;
                }

                if (mode == MenuLaunchMode.ContinueSave)
                {
                    ContinueSavedJourney();
                    return;
                }
            }

            // Direct Play in Game.unity (Editor dev workflow): enter gameplay immediately with no blocking menu!
            GameModalState.IsMainMenuOpen = false;
            MainMenuModalUI.SetGameplayHudVisible(true);
            MainMenuModalUI.SetGameplayControlsEnabled(true);
            bool freeCursor = CameraLookController.IsFixedDioramaActive;
            Cursor.lockState = freeCursor ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = freeCursor;
        }

        private static void StartNewSurvivalJourney(int chosenSeed)
        {
            if (SeededWorldTerrainManager.Instance != null && SeededWorldTerrainManager.Instance.WorldSeed != chosenSeed)
            {
                SeededWorldTerrainManager.Instance.GenerateWorldWithSeed(chosenSeed);
            }

            if (GameDataManager.Instance != null && GameDataManager.Instance.CurrentData != null)
            {
                GameDataManager.Instance.CurrentData.world.hasCompletedIntroCutscene = false;
            }

            MainMenuModalUI.PrepareBareHandedNewSurvival(chosenSeed);

            var cutscene = IntroCutsceneController.Instance ?? FindAnyObjectByType<IntroCutsceneController>(FindObjectsInactive.Include);
            if (cutscene != null)
            {
                MainMenuModalUI.SetGameplayControlsEnabled(false);
                MainMenuModalUI.SetGameplayHudVisible(false);
                cutscene.PlayIntroCutscene();
            }
            else
            {
                MainMenuModalUI.SetGameplayHudVisible(true);
                MainMenuModalUI.SetGameplayControlsEnabled(true);
                bool freeCursor = CameraLookController.IsFixedDioramaActive;
                Cursor.lockState = freeCursor ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = freeCursor;
            }
        }

        private static void ContinueSavedJourney()
        {
            if (GameDataManager.Instance != null && GameDataManager.Instance.HasSave())
            {
                GameDataManager.Instance.LoadFromDisk();
                if (GameDataManager.Instance.CurrentData != null)
                {
                    GameDataManager.Instance.CurrentData.world.hasCompletedIntroCutscene = true;
                }
            }

            MainMenuModalUI.SetGameplayHudVisible(true);
            MainMenuModalUI.SetGameplayControlsEnabled(true);
            bool freeCursor = CameraLookController.IsFixedDioramaActive;
            Cursor.lockState = freeCursor ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = freeCursor;
        }
    }
}
