using UnityEngine;

namespace FindTheLover.UI
{
    /// <summary>
    /// Logic & Coordination Layer: Lightweight zero-allocation modal state registry (Single Source of Truth).
    /// Prevents overlapping modal stacking, suppresses gameplay/hotbar/dev hotkeys during UI interactions,
    /// freezes the Day/Night clock during menus/cutscenes, and protects Pause TimeScale from HitStop overrides.
    /// </summary>
    public static class GameModalState
    {
        public static bool IsMainMenuOpen { get; set; }
        public static bool IsCutscenePlaying { get; set; }
        public static bool IsPauseMenuOpen { get; set; }
        public static bool IsGameOverOpen { get; set; }
        public static bool IsCraftingOpen { get; set; }
        public static bool IsAugmentModalOpen { get; set; }
        public static bool IsSettingsOpen { get; set; }
        public static int LastEscapeConsumedFrame { get; set; } = -1;

        /// <summary>True whenever any full-screen or interactive modal should block gameplay inputs & hotkeys.</summary>
        public static bool IsAnyModalBlockingGameplay =>
            IsMainMenuOpen || IsCutscenePlaying || IsPauseMenuOpen || IsGameOverOpen || IsCraftingOpen || IsAugmentModalOpen || IsSettingsOpen;

        /// <summary>True whenever world simulation clocks (Day/Night cycle & EnemyAI) should hold time.</summary>
        public static bool IsWorldClockPaused =>
            IsMainMenuOpen || IsCutscenePlaying || IsPauseMenuOpen || IsGameOverOpen || IsSettingsOpen;

        /// <summary>Returns true only when opening the Crafting Forge [C] will not stack over another modal.</summary>
        public static bool CanOpenCraftingModal()
        {
            return !IsMainMenuOpen && !IsCutscenePlaying && !IsPauseMenuOpen && !IsGameOverOpen && !IsAugmentModalOpen && !IsSettingsOpen;
        }

        /// <summary>Returns true only when pressing [ESC] should toggle the Pause Menu.</summary>
        public static bool CanOpenPauseMenu()
        {
            return !IsMainMenuOpen && !IsCutscenePlaying && !IsGameOverOpen && !IsCraftingOpen && !IsAugmentModalOpen && !IsSettingsOpen;
        }

        /// <summary>Returns true when HitStop is safe to restore Time.timeScale back to 1.0f without breaking a modal.</summary>
        public static bool ShouldRestoreTimeScaleAfterHitStop()
        {
            return !IsPauseMenuOpen && !IsGameOverOpen && !IsAugmentModalOpen && !IsCraftingOpen && !IsSettingsOpen;
        }

        /// <summary>Resets all static flags cleanly on domain reload / Play Mode entry / Unit Test teardown.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetAll()
        {
            IsMainMenuOpen = false;
            IsCutscenePlaying = false;
            IsPauseMenuOpen = false;
            IsGameOverOpen = false;
            IsCraftingOpen = false;
            IsAugmentModalOpen = false;
            IsSettingsOpen = false;
            LastEscapeConsumedFrame = -1;
        }
    }
}
