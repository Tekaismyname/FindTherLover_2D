#if UNITY_EDITOR || UNITY_INCLUDE_TESTS
using NUnit.Framework;
using FindTheLover.UI;

namespace FindTheLover.Tests.UI
{
    /// <summary>
    /// Co-located Automated Unit Test Suite validating Main Menu Seed parsing,
    /// Storyboard Typewriter reveal progression, and Ken Burns smooth zoom interpolation.
    /// </summary>
    [TestFixture]
    public class MenuAndCutsceneTests
    {
        [Test]
        public void TC_MENU_01_ParseOrGenerateSeed_ParsesNumericAndWordSeedsDeterministically()
        {
            Assert.AreEqual(777777, MainMenuModalUI.ParseOrGenerateSeed("777777", 20261119));
            Assert.AreEqual(20261119, MainMenuModalUI.ParseOrGenerateSeed("", 20261119));

            int wordSeed1 = MainMenuModalUI.ParseOrGenerateSeed("QUENE", 20261119);
            int wordSeed2 = MainMenuModalUI.ParseOrGenerateSeed("QUENE", 20261119);
            Assert.Greater(wordSeed1, 0);
            Assert.AreEqual(wordSeed1, wordSeed2, "Identical text seeds must hash deterministically.");
        }

        [Test]
        public void TC_CUTSCENE_02_EvaluateTypewriterVisibleChars_RevealsProgressivelyAndClamps()
        {
            Assert.AreEqual(0, IntroCutsceneController.EvaluateTypewriterVisibleChars(40, 0f, 40f));
            Assert.AreEqual(20, IntroCutsceneController.EvaluateTypewriterVisibleChars(40, 0.5f, 40f));
            Assert.AreEqual(40, IntroCutsceneController.EvaluateTypewriterVisibleChars(40, 5.0f, 40f));
        }

        [Test]
        public void TC_CUTSCENE_03_EvaluateKenBurnsScale_InterpolatesSmoothlyWithinBounds()
        {
            Assert.AreEqual(1.00f, IntroCutsceneController.EvaluateKenBurnsScale(0f, 1.10f), 0.001f);
            Assert.AreEqual(1.05f, IntroCutsceneController.EvaluateKenBurnsScale(0.5f, 1.10f), 0.001f);
            Assert.AreEqual(1.10f, IntroCutsceneController.EvaluateKenBurnsScale(1f, 1.10f), 0.001f);
        }
    }
}
#endif
