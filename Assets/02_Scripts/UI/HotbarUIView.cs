using TMPro;
using UnityEngine;
using UnityEngine.UI;
using FindTheLover.Core;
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
        private TextMeshProUGUI _controlsHintText;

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
            GameSettingsManager.OnSettingsChanged += RefreshControlsHint;

            BuildControlsHintStrip();
            ApplyRusticHotbarTheme();
            RefreshControlsHint();
            RefreshAllSlots();
        }

        private void ApplyRusticHotbarTheme()
        {
            Image panelBg = GetComponent<Image>();
            if (panelBg != null)
            {
                IndieHUDTheme.ApplyWoodPanel(panelBg);
            }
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
            GameSettingsManager.OnSettingsChanged -= RefreshControlsHint;
        }

        private void BuildControlsHintStrip()
        {
            if (_controlsHintText != null) return;

            // Hide any legacy static hint text inside or beside Hotbar_Panel so there is never duplicate text
            Transform parentCanvas = transform.parent;
            if (parentCanvas != null)
            {
                for (int i = 0; i < parentCanvas.childCount; i++)
                {
                    Transform sibling = parentCanvas.GetChild(i);
                    if (sibling == transform) continue;
                    string sn = sibling.name.ToLowerInvariant();
                    if (sn.Contains("hotbar") && sn.Contains("hint"))
                    {
                        sibling.gameObject.SetActive(false);
                    }
                }
            }
            foreach (var tmp in GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (tmp == null) continue;
                string txt = (tmp.text ?? string.Empty).ToUpperInvariant();
                if (txt.Contains("CRAFTING FORGE") && txt.Contains("WEAPONS"))
                {
                    tmp.gameObject.SetActive(false);
                }
            }

            GameObject go = new GameObject("Hotbar_ControlsHint", typeof(RectTransform));
            go.transform.SetParent(transform, false);

            // CRITICAL FIX: Exclude this floating hint from Hotbar_Panel's HorizontalLayoutGroup
            // so the 5 equipment slots stay crisp, square, and never squash into vertical text!
            LayoutElement le = go.AddComponent<LayoutElement>();
            le.ignoreLayout = true;

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 10f);
            rt.sizeDelta = new Vector2(640f, 24f);

            _controlsHintText = go.AddComponent<TextMeshProUGUI>();
            _controlsHintText.fontSize = 13f;
            _controlsHintText.fontStyle = FontStyles.Bold;
            _controlsHintText.alignment = TextAlignmentOptions.Center;
            _controlsHintText.textWrappingMode = TextWrappingModes.NoWrap;
            _controlsHintText.color = new Color(0.92f, 0.96f, 1.0f, 0.92f);
        }

        private void RefreshControlsHint()
        {
            if (_controlsHintText == null) return;
            string iKey = GameSettingsManager.GetInteractKeyLabel();
            string cKey = GameSettingsManager.GetCraftKeyLabel();
            _controlsHintText.text = $"[LMB] Attack / Harvest  •  [{iKey}] Pick Up / Interact  •  [{cKey}] Inventory & Craft  •  [5] Eat  •  [ESC] Pause";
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
                    IndieHUDTheme.ApplySlotStyle(_slotBorderImages[i], isSelected);
                }

                if (_slotIconImages != null && i < _slotIconImages.Length && _slotIconImages[i] != null)
                {
                    if (eq != null && eq.weaponSprite != null)
                    {
                        _slotIconImages[i].enabled = true;
                        _slotIconImages[i].sprite = eq.weaponSprite;
                        _slotIconImages[i].color = eq.tierTintColor;
                        _slotIconImages[i].preserveAspect = true;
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
                    else if (eq != null)
                    {
                        _slotLabelTexts[i].text = $"{i + 1} • {eq.materialTier}";
                        _slotLabelTexts[i].color = EquipmentItemDataSO.GetCanonicalTierColor(eq.materialTier);
                    }
                    else
                    {
                        _slotLabelTexts[i].text = $"{i + 1}";
                        _slotLabelTexts[i].color = new Color(0.76f, 0.68f, 0.54f, 0.55f);
                    }
                }
            }

            RefreshTorchSlotVisual();

            // Slot 5 (index 4): Best Available Healing Food (Hearty Stew > Apple > Berries > Mushroom)
            bool hasFood = _hotbar.TryGetBestHealFood(out ItemDataSO bestFood, out _, out int foodCount);
            if (_slotBorderImages != null && _slotBorderImages.Length > 4 && _slotBorderImages[4] != null)
            {
                IndieHUDTheme.ApplySlotStyle(_slotBorderImages[4], isSelected: false,
                    customTint: hasFood ? new Color(1.0f, 0.88f, 0.88f, 1f) : new Color(0.78f, 0.72f, 0.68f, 0.85f));
            }
            if (_slotIconImages != null && _slotIconImages.Length > 4 && _slotIconImages[4] != null)
            {
                ItemDataSO displayFood = bestFood != null ? bestFood : _hotbar.ConsumableHealItem;
                _slotIconImages[4].enabled = displayFood != null && displayFood.icon != null;
                if (displayFood != null) _slotIconImages[4].sprite = displayFood.icon;
                _slotIconImages[4].color = hasFood ? Color.white : new Color(0.55f, 0.50f, 0.45f, 0.40f);
                _slotIconImages[4].preserveAspect = true;
            }
            if (_slotLabelTexts != null && _slotLabelTexts.Length > 4 && _slotLabelTexts[4] != null)
            {
                _slotLabelTexts[4].text = hasFood ? $"5 • x{foodCount}" : "5";
                _slotLabelTexts[4].color = hasFood ? new Color(1.0f, 0.92f, 0.74f, 1f) : new Color(0.76f, 0.68f, 0.54f, 0.55f);
            }
        }

        private void RefreshTorchSlotVisual()
        {
            if (_torchController == null || _hotbar == null) return;
            const int torchIdx = 3;
            EquipmentItemDataSO torchEq = _hotbar.GetEquipmentInSlot(torchIdx);
            if (torchEq == null) return;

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
                IndieHUDTheme.ApplySlotStyle(_slotBorderImages[torchIdx], isSelected || flame == TorchFlameType.SoulFlame,
                    flame == TorchFlameType.SoulFlame ? _torchSoulColor : (Color?)null);
            }
        }
    }
}
