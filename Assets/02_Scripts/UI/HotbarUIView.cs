using TMPro;
using UnityEngine;
using UnityEngine.UI;
using FindTheLover.Equipment.Data;
using FindTheLover.Items;
using FindTheLover.Player;

namespace FindTheLover.UI
{
    /// <summary>
    /// Presentation Layer: Bottom-Center 5-Slot Survival Hotbar displaying modular weapons (1=Sword, 2=Axe,
    /// 3=Pickaxe, 4=Torch) and consumable heal food (5=Berries) with active glowing selection borders.
    /// </summary>
    public class HotbarUIView : MonoBehaviour
    {
        [Header("Slot Visual Arrays (Length = 5)")]
        [SerializeField] private Image[] _slotBorderImages;
        [SerializeField] private Image[] _slotIconImages;
        [SerializeField] private TextMeshProUGUI[] _slotLabelTexts;
        [SerializeField] private Button[] _slotButtons;

        [Header("Visual Highlight Colors")]
        [SerializeField] private Color _selectedBorderColor = new Color(1.0f, 0.85f, 0.22f, 1f);
        [SerializeField] private Color _inactiveBorderColor = new Color(0.28f, 0.34f, 0.44f, 0.9f);
        [SerializeField] private Color _torchNormalColor = new Color(1.0f, 0.65f, 0.20f, 1f);
        [SerializeField] private Color _torchSoulColor = new Color(0.15f, 0.95f, 1.0f, 1f);
        [SerializeField] private Color _torchUnlitColor = new Color(0.55f, 0.58f, 0.64f, 1f);

        private PlayerHotbarController _hotbar;
        private InventorySystem _inventory;
        private PlayerTorchController _torchController;
        private int _lastTorchWholeSecond = -1;
        private TorchFlameType _lastTorchFlameType = (TorchFlameType)(-1);

        private void Start()
        {
            _hotbar = FindAnyObjectByType<PlayerHotbarController>();
            _inventory = _hotbar != null ? _hotbar.GetComponent<InventorySystem>() : FindAnyObjectByType<InventorySystem>();
            _torchController = _hotbar != null ? _hotbar.GetComponent<PlayerTorchController>() : FindAnyObjectByType<PlayerTorchController>();

            if (_slotButtons != null)
            {
                for (int i = 0; i < _slotButtons.Length; i++)
                {
                    int capturedIndex = i;
                    if (_slotButtons[i] != null)
                    {
                        _slotButtons[i].onClick.AddListener(() => OnSlotClicked(capturedIndex));
                    }
                }
            }

            if (_hotbar != null) _hotbar.OnHotbarChanged += HandleHotbarChanged;
            if (_inventory != null) _inventory.OnInventoryChanged += RefreshAllSlots;
            if (_torchController != null)
            {
                _torchController.OnTorchFuelChanged += HandleTorchFuelChanged;
                _torchController.OnFlameTypeChanged += HandleTorchFlameTypeChanged;
            }

            RefreshAllSlots();
        }

        private void OnDestroy()
        {
            if (_hotbar != null) _hotbar.OnHotbarChanged -= HandleHotbarChanged;
            if (_inventory != null) _inventory.OnInventoryChanged -= RefreshAllSlots;
            if (_torchController != null)
            {
                _torchController.OnTorchFuelChanged -= HandleTorchFuelChanged;
                _torchController.OnFlameTypeChanged -= HandleTorchFlameTypeChanged;
            }
        }

        private void HandleTorchFuelChanged(float remaining, float max)
        {
            int wholeSec = Mathf.CeilToInt(Mathf.Max(0f, remaining));
            TorchFlameType flame = _torchController != null ? _torchController.CurrentFlameType : TorchFlameType.Unlit;
            if (wholeSec == _lastTorchWholeSecond && flame == _lastTorchFlameType) return;

            _lastTorchWholeSecond = wholeSec;
            _lastTorchFlameType = flame;
            RefreshTorchSlotVisual();
        }

        private void HandleTorchFlameTypeChanged(TorchFlameType flameType)
        {
            _lastTorchFlameType = flameType;
            _lastTorchWholeSecond = _torchController != null ? Mathf.CeilToInt(Mathf.Max(0f, _torchController.RemainingBurnTime)) : 0;
            RefreshTorchSlotVisual();
        }

        /// <summary>
        /// Pure deterministic formatter for Hotbar Slot 4 (Torch) displaying active flame type and seconds remaining.
        /// </summary>
        public static string FormatTorchSlotLabel(TorchFlameType flameType, float remainingSeconds)
        {
            int secs = Mathf.CeilToInt(Mathf.Max(0f, remainingSeconds));
            if (flameType == TorchFlameType.Unlit || secs <= 0) return "[4] UNLIT";
            if (flameType == TorchFlameType.SoulFlame) return $"[4] SOUL {secs}s";
            return $"[4] {secs}s";
        }

        private void OnSlotClicked(int slotIndex)
        {
            if (_hotbar == null) return;
            if (slotIndex < 4) _hotbar.SelectSlot(slotIndex);
            else _hotbar.UseConsumableSlot();
        }

        private void HandleHotbarChanged(int activeSlot)
        {
            RefreshAllSlots();
        }

        /// <summary>
        /// Refreshes all 5 Hotbar slot icons, material tints, active selection highlight, and food count.
        /// </summary>
        public void RefreshAllSlots()
        {
            if (_hotbar == null) _hotbar = FindAnyObjectByType<PlayerHotbarController>();
            if (_hotbar == null) return;

            for (int i = 0; i < 4; i++)
            {
                EquipmentItemDataSO eq = _hotbar.GetEquipmentInSlot(i);
                bool isSelected = (_hotbar.ActiveSlotIndex == i);

                if (_slotBorderImages != null && i < _slotBorderImages.Length && _slotBorderImages[i] != null)
                {
                    _slotBorderImages[i].color = isSelected ? _selectedBorderColor : _inactiveBorderColor;
                }

                if (_slotIconImages != null && i < _slotIconImages.Length && _slotIconImages[i] != null)
                {
                    if (eq != null && eq.weaponSprite != null)
                    {
                        _slotIconImages[i].enabled = true;
                        _slotIconImages[i].sprite = eq.weaponSprite;
                        _slotIconImages[i].color = eq.tierTintColor;
                    }
                    else
                    {
                        _slotIconImages[i].enabled = false;
                    }
                }

                if (_slotLabelTexts != null && i < _slotLabelTexts.Length && _slotLabelTexts[i] != null)
                {
                    if (eq != null && eq.equipmentType == EquipmentType.Torch && _torchController != null)
                    {
                        _slotLabelTexts[i].text = FormatTorchSlotLabel(_torchController.CurrentFlameType, _torchController.RemainingBurnTime);
                    }
                    else
                    {
                        _slotLabelTexts[i].text = eq != null ? $"[{i + 1}] {eq.materialTier}" : $"[{i + 1}]";
                    }
                }
            }

            RefreshTorchSlotVisual();

            // Slot 5 (index 4): Healing Consumable
            if (_slotBorderImages != null && _slotBorderImages.Length > 4 && _slotBorderImages[4] != null)
            {
                _slotBorderImages[4].color = new Color(0.75f, 0.28f, 0.36f, 0.92f);
            }
            if (_slotIconImages != null && _slotIconImages.Length > 4 && _slotIconImages[4] != null)
            {
                ItemDataSO food = _hotbar.ConsumableHealItem;
                _slotIconImages[4].enabled = food != null && food.icon != null;
                if (food != null) _slotIconImages[4].sprite = food.icon;
                _slotIconImages[4].color = Color.white;
            }
            if (_slotLabelTexts != null && _slotLabelTexts.Length > 4 && _slotLabelTexts[4] != null)
            {
                _slotLabelTexts[4].text = $"[5] x{_hotbar.GetConsumableCount()}";
            }
        }

        private void RefreshTorchSlotVisual()
        {
            if (_torchController == null || _hotbar == null) return;
            const int torchIdx = 3;

            TorchFlameType flame = _torchController.CurrentFlameType;
            float rem = _torchController.RemainingBurnTime;
            bool isSelected = _hotbar.ActiveSlotIndex == torchIdx;
            Color flameColor = flame == TorchFlameType.SoulFlame
                ? _torchSoulColor
                : (flame == TorchFlameType.NormalFlame ? _torchNormalColor : _torchUnlitColor);

            if (_slotLabelTexts != null && torchIdx < _slotLabelTexts.Length && _slotLabelTexts[torchIdx] != null)
            {
                _slotLabelTexts[torchIdx].text = FormatTorchSlotLabel(flame, rem);
                _slotLabelTexts[torchIdx].color = flame == TorchFlameType.SoulFlame ? _torchSoulColor : Color.white;
            }

            if (_slotIconImages != null && torchIdx < _slotIconImages.Length && _slotIconImages[torchIdx] != null && _slotIconImages[torchIdx].enabled)
            {
                _slotIconImages[torchIdx].color = flameColor;
            }

            if (_slotBorderImages != null && torchIdx < _slotBorderImages.Length && _slotBorderImages[torchIdx] != null)
            {
                _slotBorderImages[torchIdx].color = flame == TorchFlameType.SoulFlame
                    ? _torchSoulColor
                    : (isSelected ? _selectedBorderColor : _inactiveBorderColor);
            }
        }
    }
}
