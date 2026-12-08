using UnityEngine;

namespace FindTheLover.UI.Data
{
    /// <summary>
    /// Data Layer (ScriptableObject): Centralized handcrafted rustic pixel-art HUD theme catalog.
    /// Holds 9-slice wood/parchment/slot/button/bar sprites and warm indie-survival color tokens,
    /// eliminating flat programmer/AI blue-box UI across the entire game.
    /// </summary>
    [CreateAssetMenu(fileName = "HUD_Theme_Catalog", menuName = "Find The Lover/UI/HUD Theme Catalog")]
    public class HUDThemeCatalogSO : ScriptableObject
    {
        [Header("9-Slice Structural Panels & Slots")]
        public Sprite panelWoodFrame;
        public Sprite panelParchmentScroll;
        public Sprite slotCarvedWood;
        public Sprite slotSelectedGold;
        public Sprite buttonOakBrass;
        public Sprite barFrame;
        public Sprite barFill;

        [Header("Pixel-Art HUD Emblems & Character Portrait")]
        public Sprite badgeHeart;
        public Sprite badgeSun;
        public Sprite badgeMoon;
        public Sprite badgeBag;
        public Sprite portraitQuene;

        [Header("Warm Rustic Color Palette")]
        public Color warmGoldText = new Color(1.00f, 0.88f, 0.48f, 1f);
        public Color parchmentText = new Color(0.95f, 0.90f, 0.80f, 1f);
        public Color mutedSepiaText = new Color(0.76f, 0.68f, 0.56f, 0.90f);
        public Color crimsonHpFill = new Color(0.84f, 0.18f, 0.24f, 1f);
        public Color cyanShieldFill = new Color(0.24f, 0.84f, 0.96f, 1f);
        public Color amberDayFill = new Color(0.96f, 0.72f, 0.22f, 1f);
        public Color amethystNightFill = new Color(0.62f, 0.32f, 0.92f, 1f);
        public Color craftGreenTint = new Color(0.42f, 0.86f, 0.52f, 1f);
        public Color dangerRustTint = new Color(0.86f, 0.44f, 0.36f, 1f);
    }
}
