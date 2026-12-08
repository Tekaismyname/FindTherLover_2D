using TMPro;
using UnityEngine;
using UnityEngine.UI;
using FindTheLover.Items;

namespace FindTheLover.UI
{
    /// <summary>
    /// Legacy Top-Left Resource Collection HUD slot — intentionally hidden in v1.0 so the screen stays
    /// clean and uncluttered. Players inspect all resources & equipped weapons inside the Valheim/Minecraft
    /// Inventory modal opened via [E] (and via the clickable [E] BAG button on PlayerVitalHUDView).
    /// </summary>
    public class HUDInventoryView : MonoBehaviour
    {
        [Header("Legacy Scene References (Preserved for Inspector Compatibility)")]
        [SerializeField] private ItemDataSO woodItemData;
        [SerializeField] private TextMeshProUGUI woodCountText;
        [SerializeField] private Image woodiconImage;
        [SerializeField] private InventorySystem playerInventory;

        private void Awake()
        {
            HideLegacyCollectionBar();
        }

        private void OnEnable()
        {
            HideLegacyCollectionBar();
        }

        private void Start()
        {
            HideLegacyCollectionBar();
        }

        public void RefreshDisplay()
        {
            HideLegacyCollectionBar();
        }

        private void HideLegacyCollectionBar()
        {
            if (woodCountText != null) woodCountText.gameObject.SetActive(false);
            if (woodiconImage != null) woodiconImage.gameObject.SetActive(false);
            gameObject.SetActive(false);
        }
    }
}
