#if UNITY_EDITOR || UNITY_INCLUDE_TESTS
using NUnit.Framework;

namespace FindTheLover.UI
{
    /// <summary>
    /// Co-located Unit Tests verifying zero modal stacking, world clock pause,
    /// hotkey suppression, and HitStop TimeScale safety across all UI states.
    /// </summary>
    public class GameModalStateTests
    {
        [SetUp]
        public void SetUp()
        {
            GameModalState.ResetAll();
        }

        [TearDown]
        public void TearDown()
        {
            GameModalState.ResetAll();
        }

        [Test]
        public void MainMenuAndCutscene_PauseWorldClockAndBlockAllGameplayModals()
        {
            GameModalState.IsMainMenuOpen = true;
            Assert.IsTrue(GameModalState.IsWorldClockPaused);
            Assert.IsTrue(GameModalState.IsAnyModalBlockingGameplay);
            Assert.IsFalse(GameModalState.CanOpenCraftingModal());
            Assert.IsFalse(GameModalState.CanOpenPauseMenu());

            GameModalState.IsMainMenuOpen = false;
            GameModalState.IsCutscenePlaying = true;
            Assert.IsTrue(GameModalState.IsWorldClockPaused);
            Assert.IsFalse(GameModalState.CanOpenCraftingModal());
            Assert.IsFalse(GameModalState.CanOpenPauseMenu());
        }

        [Test]
        public void CraftingAndAugmentModals_PreventPauseStackingAndProtectHitStopTimeScale()
        {
            GameModalState.IsCraftingOpen = true;
            Assert.IsFalse(GameModalState.CanOpenPauseMenu());
            Assert.IsFalse(GameModalState.ShouldRestoreTimeScaleAfterHitStop());

            GameModalState.IsCraftingOpen = false;
            GameModalState.IsAugmentModalOpen = true;
            Assert.IsFalse(GameModalState.CanOpenCraftingModal());
            Assert.IsFalse(GameModalState.CanOpenPauseMenu());
            Assert.IsFalse(GameModalState.ShouldRestoreTimeScaleAfterHitStop());
        }

        [Test]
        public void ActiveGameplay_AllowsCraftingPauseAndHitStopTimeScaleRestore()
        {
            Assert.IsFalse(GameModalState.IsAnyModalBlockingGameplay);
            Assert.IsFalse(GameModalState.IsWorldClockPaused);
            Assert.IsTrue(GameModalState.CanOpenCraftingModal());
            Assert.IsTrue(GameModalState.CanOpenPauseMenu());
            Assert.IsTrue(GameModalState.ShouldRestoreTimeScaleAfterHitStop());
        }

        [Test]
        public void PauseAndGameOver_BlockHitStopFromUnpausingGame()
        {
            GameModalState.IsPauseMenuOpen = true;
            Assert.IsFalse(GameModalState.ShouldRestoreTimeScaleAfterHitStop());
            Assert.IsFalse(GameModalState.CanOpenCraftingModal());

            GameModalState.IsPauseMenuOpen = false;
            GameModalState.IsGameOverOpen = true;
            Assert.IsFalse(GameModalState.ShouldRestoreTimeScaleAfterHitStop());
            Assert.IsFalse(GameModalState.CanOpenPauseMenu());
        }
    }
}
#endif
