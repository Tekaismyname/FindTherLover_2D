using UnityEngine;
using UnityEngine.UI;
using FindTheLover.UI.Data;

namespace FindTheLover.UI
{
    /// <summary>
    /// Presentation Layer Utility: Loads HUD_Theme_Catalog once from Resources and applies crisp
    /// 9-sliced rustic Wood, Parchment, Carved Slot, Gold Active Frame, and Beveled Button styling
    /// uniformly across every HUD panel and Modal in Editor and Standalone (.exe) builds.
    /// </summary>
    public static class IndieHUDTheme
    {
        private static HUDThemeCatalogSO _cached;

        public static HUDThemeCatalogSO Catalog
        {
            get
            {
                if (_cached == null)
                {
                    _cached = Resources.Load<HUDThemeCatalogSO>("HUD_Theme_Catalog");
                }
                return _cached;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _cached = null;
        }

        public static void ApplyWoodPanel(Image img, Color? tint = null)
        {
            if (img == null) return;
            var cat = Catalog;
            if (cat != null && cat.panelWoodFrame != null)
            {
                img.sprite = cat.panelWoodFrame;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1f;
                img.color = tint ?? Color.white;
            }
            else
            {
                img.color = tint ?? new Color(0.18f, 0.12f, 0.09f, 0.95f);
            }
        }

        public static void ApplyParchmentPanel(Image img, Color? tint = null)
        {
            if (img == null) return;
            var cat = Catalog;
            if (cat != null && cat.panelParchmentScroll != null)
            {
                img.sprite = cat.panelParchmentScroll;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1f;
                img.color = tint ?? Color.white;
            }
            else
            {
                img.color = tint ?? new Color(0.22f, 0.16f, 0.12f, 0.90f);
            }
        }

        public static void ApplySlotStyle(Image img, bool isSelected, Color? customTint = null)
        {
            if (img == null) return;
            var cat = Catalog;
            Sprite target = isSelected ? cat?.slotSelectedGold : cat?.slotCarvedWood;
            if (target != null)
            {
                img.sprite = target;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1f;
                img.color = customTint ?? Color.white;
            }
            else
            {
                img.color = customTint ?? (isSelected
                    ? new Color(0.92f, 0.74f, 0.24f, 1f)
                    : new Color(0.20f, 0.14f, 0.10f, 0.92f));
            }
        }

        public static void ApplyOakButton(Image img, Color? tint = null)
        {
            if (img == null) return;
            var cat = Catalog;
            if (cat != null && cat.buttonOakBrass != null)
            {
                img.sprite = cat.buttonOakBrass;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1f;
                img.color = tint ?? Color.white;
            }
            else
            {
                img.color = tint ?? new Color(0.36f, 0.24f, 0.14f, 1f);
            }
        }

        public static void ApplyBarFrame(Image img)
        {
            if (img == null) return;
            var cat = Catalog;
            if (cat != null && cat.barFrame != null)
            {
                img.sprite = cat.barFrame;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1f;
                img.color = Color.white;
            }
            else
            {
                img.color = new Color(0.10f, 0.08f, 0.06f, 0.96f);
            }
        }

        public static void ApplyBarFill(Image img, Color fillColor)
        {
            if (img == null) return;
            var cat = Catalog;
            if (cat != null && cat.barFill != null)
            {
                img.sprite = cat.barFill;
                img.type = Image.Type.Filled;
                img.fillMethod = Image.FillMethod.Horizontal;
                img.fillOrigin = (int)Image.OriginHorizontal.Left;
            }
            img.color = fillColor;
        }
    }
}
