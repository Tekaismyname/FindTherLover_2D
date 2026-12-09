using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using FindTheLover.Augments.Data;

namespace FindTheLover.UI
{
    /// <summary>
    /// Presentation Layer: Individual TFT-style Augment Card widget inside the 3-card selection modal.
    /// Renders tier-colored glowing border (Bronze / Silver / Gold), ribbon label, title, icon, and description.
    /// </summary>
    public class AugmentCardUI : MonoBehaviour
    {
        [Header("Card Visual References")]
        [SerializeField] private Image _borderGlowImage;
        [SerializeField] private Image _tierRibbonImage;
        [SerializeField] private Image _iconImage;
        [SerializeField] private TextMeshProUGUI _tierLabelText;
        [SerializeField] private TextMeshProUGUI _titleText;
        [SerializeField] private TextMeshProUGUI _descriptionText;
        [SerializeField] private TextMeshProUGUI _hotkeyHintText;
        [SerializeField] private Button _selectButton;

        private AugmentDataSO _boundAugment;
        private Action<AugmentDataSO> _onSelectedCallback;
        private bool _canAfford = true;

        private void Awake()
        {
            if (_selectButton != null)
            {
                _selectButton.onClick.AddListener(HandleCardClicked);
            }
        }

        private void OnDestroy()
        {
            if (_selectButton != null)
            {
                _selectButton.onClick.RemoveListener(HandleCardClicked);
            }
        }

        /// <summary>
        /// Binds an AugmentDataSO blueprint to this card and updates tier visual accents, Lv.1->Lv.3 upgrade badge,
        /// Gold purchase cost, and locked/affordable interactive state.
        /// </summary>
        public void Bind(
            AugmentDataSO augment,
            int slotIndex,
            Action<AugmentDataSO> onSelected,
            int currentOwnedLevel = 0,
            int goldCost = 0,
            bool canAfford = true)
        {
            _boundAugment = augment;
            _onSelectedCallback = onSelected;
            _canAfford = canAfford;

            if (augment == null)
            {
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);

            // Apply subtle handcrafted wood panel texture on card body while keeping tier border vivid
            Image bodyImg = GetComponent<Image>();
            if (bodyImg != null && bodyImg != _borderGlowImage)
            {
                IndieHUDTheme.ApplyWoodPanel(bodyImg, canAfford
                    ? Color.white
                    : new Color(0.58f, 0.52f, 0.50f, 0.94f));
            }

            Color tierColor = augment.GetTierAccentColor();
            Color displayTierColor = canAfford ? tierColor : Color.Lerp(tierColor, new Color(0.45f, 0.42f, 0.40f, 1f), 0.55f);
            string upgradeBadge = AugmentDataSO.FormatUpgradeBadge(currentOwnedLevel, augment.MaxLevel);
            bool isUpgrade = currentOwnedLevel > 0;

            if (_borderGlowImage != null)
            {
                _borderGlowImage.color = canAfford
                    ? (isUpgrade ? Color.Lerp(tierColor, Color.white, 0.28f) : tierColor)
                    : new Color(0.42f, 0.34f, 0.32f, 0.85f);
            }

            if (_tierRibbonImage != null)
            {
                _tierRibbonImage.color = new Color(
                    displayTierColor.r * 0.7f,
                    displayTierColor.g * 0.7f,
                    displayTierColor.b * 0.7f,
                    0.95f);
            }

            if (_tierLabelText != null)
            {
                string badgeHex = isUpgrade ? "#FFE066" : "#A8F0FF";
                string priceHex = canAfford ? "#FFE066" : "#FF7B6B";
                string priceTag = goldCost > 0 ? $"  |  <color={priceHex}>{goldCost}G</color>" : "";
                _tierLabelText.text = $"{augment.GetTierLabel()}  |  <color={badgeHex}>{upgradeBadge}</color>{priceTag}";
                _tierLabelText.color = Color.white;
            }

            if (_titleText != null)
            {
                _titleText.text = augment.displayName;
                _titleText.color = displayTierColor;
            }

            if (_descriptionText != null)
            {
                _descriptionText.text = augment.GetLevelAwareDescription(currentOwnedLevel);
                _descriptionText.color = canAfford ? new Color(0.95f, 0.92f, 0.86f, 1f) : new Color(0.72f, 0.68f, 0.65f, 0.92f);
            }

            if (_iconImage != null)
            {
                if (augment.icon != null)
                {
                    _iconImage.sprite = augment.icon;
                    _iconImage.color = canAfford ? Color.white : new Color(0.52f, 0.50f, 0.50f, 0.9f);
                }
                else
                {
                    _iconImage.sprite = null;
                    _iconImage.color = displayTierColor;
                }
            }

            if (_selectButton != null)
            {
                _selectButton.interactable = canAfford;
            }

            if (_hotkeyHintText != null)
            {
                if (goldCost <= 0)
                {
                    _hotkeyHintText.text = $"[{slotIndex + 1}] CLICK OR PRESS {slotIndex + 1}";
                }
                else if (canAfford)
                {
                    _hotkeyHintText.text = $"<color=#FFE066>BUY {goldCost}G</color>  •  [{slotIndex + 1}] CLAIM";
                }
                else
                {
                    _hotkeyHintText.text = $"<color=#FF7766>NEED {goldCost}G  (LOCKED)</color>";
                }
            }
        }

        private void HandleCardClicked()
        {
            if (_boundAugment != null && _canAfford)
            {
                _onSelectedCallback?.Invoke(_boundAugment);
            }
        }
    }
}
