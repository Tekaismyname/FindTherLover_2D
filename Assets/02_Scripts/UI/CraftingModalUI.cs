using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using FindTheLover.Augments;
using FindTheLover.Combat;
using FindTheLover.Core;
using FindTheLover.Crafting;
using FindTheLover.Crafting.Data;
using FindTheLover.Equipment.Data;
using FindTheLover.Items;
using FindTheLover.Player;

namespace FindTheLover.UI
{
    /// <summary>
    /// Presentation Layer: Handcrafted Rustic Valheim / Minecraft Inventory, Equipped Gear & Drag-and-Drop Crafting Workspace.
    /// Opened via [E] (default) or clicking the [E] BAG button on PlayerVitalHUDView.
    /// Column 1 (Left): Quene Character Showcase + Live Vitals + 4 Clickable Equipped Weapon/Tool Slots.
    /// Column 2 (Center): 20-Slot Carved Wood Survival Bag Grid with Drag Handles, Right-Click Eat & Tooltip.
    /// Column 3 (Right): 3-Slot Drag-and-Drop Crafting Bench -> Output Preview + Scrollable Recipe Book (FILL & CRAFT).
    /// </summary>
    public class CraftingModalUI : MonoBehaviour
    {
        [Header("Modal References")]
        [SerializeField] private GameObject _modalRootPanel;
        [SerializeField] private Transform _recipeListContainer;
        [SerializeField] private Button _closeButton;

        [Header("Toggle Settings")]
        [SerializeField] private bool _allowHotkeyToggle = true;

        private const int BagSlotCount = 20;
        private const int BenchSlotCount = 3;

        private InventorySystem _playerInventory;
        private PlayerHotbarController _playerHotbar;
        private HealthSystem _playerHealth;
        private bool _isOpen;
        private CursorLockMode _prevCursorLock;
        private bool _prevCursorVisible;

        private GameObject _workspaceRoot;
        private TextMeshProUGUI _stationBannerText;
        private Image _stationBannerBg;
        private TextMeshProUGUI _tooltipText;
        private TextMeshProUGUI _charStatsText;
        private Transform _bagGridRoot;
        private Transform _benchRecipeListRoot;

        // Equipped Weapon/Tool visual slots inside Character column (0=Sword, 1=Axe, 2=Pickaxe, 3=Torch)
        private readonly Image[] _gearBgImgs = new Image[4];
        private readonly Image[] _gearIconImgs = new Image[4];
        private readonly TextMeshProUGUI[] _gearNameTexts = new TextMeshProUGUI[4];

        // Drag ghost visual
        private Image _dragGhostImage;
        private ItemDataSO _draggingItem;

        // Bench state (3 drop slots)
        private readonly ItemDataSO[] _benchItems = new ItemDataSO[BenchSlotCount];
        private readonly Image[] _benchIconImgs = new Image[BenchSlotCount];
        private readonly TextMeshProUGUI[] _benchLabelTexts = new TextMeshProUGUI[BenchSlotCount];
        private readonly Image[] _benchBgImgs = new Image[BenchSlotCount];

        // Bench output preview
        private Image _outputIconImg;
        private TextMeshProUGUI _outputTitleText;
        private Button _benchCraftBtn;
        private Image _benchCraftBtnImg;
        private TextMeshProUGUI _benchCraftBtnText;
        private CraftingRecipeSO _matchedBenchRecipe;
        private bool _matchedBenchBlockedByStation;

        private readonly List<GameObject> _spawnedBagSlots = new List<GameObject>();
        private readonly List<GameObject> _spawnedRecipeRows = new List<GameObject>();

        public bool IsOpen => _isOpen;

        private void Start()
        {
            if (_modalRootPanel != null) _modalRootPanel.SetActive(false);
            if (_closeButton != null) _closeButton.onClick.AddListener(CloseModal);

            LocatePlayerComponents();
            if (_playerInventory != null) _playerInventory.OnInventoryChanged += HandleInventoryChanged;
            if (_playerHotbar != null) _playerHotbar.OnHotbarChanged += HandleHotbarChanged;
        }

        private void OnDestroy()
        {
            if (_closeButton != null) _closeButton.onClick.RemoveListener(CloseModal);
            if (_playerInventory != null) _playerInventory.OnInventoryChanged -= HandleInventoryChanged;
            if (_playerHotbar != null) _playerHotbar.OnHotbarChanged -= HandleHotbarChanged;
            if (_isOpen)
            {
                GameModalState.IsCraftingOpen = false;
                MainMenuModalUI.SetGameplayControlsEnabled(true);
            }
        }

        private void Update()
        {
            if (!_allowHotkeyToggle || Keyboard.current == null) return;

            bool togglePressed = GameSettingsManager.WasCraftPressedThisFrame() || Keyboard.current.iKey.wasPressedThisFrame;
            if (togglePressed)
            {
                if (_isOpen)
                {
                    CloseModal();
                }
                else if (GameModalState.CanOpenCraftingModal())
                {
                    OpenModal();
                }
            }
            else if (_isOpen && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                GameModalState.LastEscapeConsumedFrame = Time.frameCount;
                CloseModal();
            }
        }

        public void OpenModal()
        {
            if (_modalRootPanel == null || _isOpen || !GameModalState.CanOpenCraftingModal()) return;
            LocatePlayerComponents();
            EnsureUnifiedWorkspaceBuilt();

            _isOpen = true;
            GameModalState.IsCraftingOpen = true;
            _modalRootPanel.SetActive(true);
            _modalRootPanel.transform.SetAsLastSibling();

            ClearBenchSlots();
            RebuildAllPanels();

            MainMenuModalUI.SetGameplayControlsEnabled(false);

            _prevCursorLock = Cursor.lockState;
            _prevCursorVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void CloseModal()
        {
            if (!_isOpen) return;
            EndItemDrag();
            ClearBenchSlots();

            _isOpen = false;
            GameModalState.IsCraftingOpen = false;
            if (_modalRootPanel != null) _modalRootPanel.SetActive(false);

            if (!GameModalState.IsAnyModalBlockingGameplay)
            {
                MainMenuModalUI.SetGameplayControlsEnabled(true);
            }

            Cursor.lockState = _prevCursorLock;
            Cursor.visible = _prevCursorVisible;
        }

        public void RebuildRecipeList()
        {
            RebuildAllPanels();
        }

        private void RebuildAllPanels()
        {
            if (_workspaceRoot == null || CraftingForge.Instance == null) return;
            LocatePlayerComponents();

            bool nearWorkbench = CraftingForge.Instance.IsPlayerNearWorkbench();
            UpdateStationBanner(nearWorkbench);
            RefreshCharacterGearColumn();
            RebuildBagGrid();
            RefreshBenchVisuals(nearWorkbench);
            RebuildRecipeBook(nearWorkbench);
        }

        // =====================================================================
        // DRAG & DROP INTERACTION API
        // =====================================================================
        internal void BeginItemDrag(ItemDataSO item, Vector2 screenPos)
        {
            if (item == null || _dragGhostImage == null) return;
            _draggingItem = item;
            _dragGhostImage.sprite = item.icon;
            _dragGhostImage.color = Color.white;
            _dragGhostImage.gameObject.SetActive(true);
            _dragGhostImage.rectTransform.position = screenPos;
            SetTooltip($"Dragging <b>{item.itemName}</b> — Drop onto a Crafting Bench slot!");
        }

        internal void UpdateItemDrag(Vector2 screenPos)
        {
            if (_dragGhostImage != null && _dragGhostImage.gameObject.activeSelf)
            {
                _dragGhostImage.rectTransform.position = screenPos;
            }
        }

        internal void EndItemDrag()
        {
            _draggingItem = null;
            if (_dragGhostImage != null) _dragGhostImage.gameObject.SetActive(false);
        }

        internal void DropItemOntoBenchSlot(int benchIndex)
        {
            if (_draggingItem == null || benchIndex < 0 || benchIndex >= BenchSlotCount) return;
            for (int i = 0; i < BenchSlotCount; i++)
            {
                if (i != benchIndex && _benchItems[i] == _draggingItem) _benchItems[i] = null;
            }
            _benchItems[benchIndex] = _draggingItem;
            EndItemDrag();
            RefreshBenchVisuals(CraftingForge.Instance != null && CraftingForge.Instance.IsPlayerNearWorkbench());
        }

        internal void QuickPlaceOrUseBagItem(ItemDataSO item, bool isRightClick)
        {
            if (item == null) return;
            if (isRightClick && _playerHotbar != null && _playerHotbar.GetFoodHealValue(item) > 0f)
            {
                _playerHotbar.UseConsumableSlot();
                RebuildAllPanels();
                return;
            }

            for (int i = 0; i < BenchSlotCount; i++)
            {
                if (_benchItems[i] == item)
                {
                    _benchItems[i] = null;
                    RefreshBenchVisuals(CraftingForge.Instance != null && CraftingForge.Instance.IsPlayerNearWorkbench());
                    return;
                }
            }
            for (int i = 0; i < BenchSlotCount; i++)
            {
                if (_benchItems[i] == null)
                {
                    _benchItems[i] = item;
                    RefreshBenchVisuals(CraftingForge.Instance != null && CraftingForge.Instance.IsPlayerNearWorkbench());
                    return;
                }
            }
        }

        internal void ClearSingleBenchSlot(int benchIndex)
        {
            if (benchIndex < 0 || benchIndex >= BenchSlotCount) return;
            _benchItems[benchIndex] = null;
            RefreshBenchVisuals(CraftingForge.Instance != null && CraftingForge.Instance.IsPlayerNearWorkbench());
        }

        internal void SetTooltip(string message)
        {
            if (_tooltipText != null) _tooltipText.text = message;
        }

        private void AutoFillBenchFromRecipe(CraftingRecipeSO recipe)
        {
            if (recipe == null || recipe.ingredients == null) return;
            ClearBenchSlots();
            int count = Mathf.Min(BenchSlotCount, recipe.ingredients.Count);
            for (int i = 0; i < count; i++)
            {
                ItemDataSO reqItem = recipe.ingredients[i].item;
                if (reqItem != null && _playerInventory != null && _playerInventory.GetItemCount(reqItem) > 0)
                {
                    _benchItems[i] = reqItem;
                }
            }
            RefreshBenchVisuals(CraftingForge.Instance != null && CraftingForge.Instance.IsPlayerNearWorkbench());
            SetTooltip($"Loaded <b>{recipe.displayName}</b> materials into the Crafting Bench!");
        }

        private void ClearBenchSlots()
        {
            for (int i = 0; i < BenchSlotCount; i++) _benchItems[i] = null;
            _matchedBenchRecipe = null;
            _matchedBenchBlockedByStation = false;
        }

        private void OnBenchCraftClicked()
        {
            if (_matchedBenchRecipe == null || _matchedBenchBlockedByStation || CraftingForge.Instance == null) return;
            bool nearWb = CraftingForge.Instance.IsPlayerNearWorkbench();
            if (CraftingForge.Instance.TryCraft(_matchedBenchRecipe, _playerInventory, _playerHotbar, nearWb))
            {
                SetTooltip($"<color=#88FFAA>Crafted <b>{_matchedBenchRecipe.displayName}</b>!</color>");
                for (int i = 0; i < BenchSlotCount; i++)
                {
                    if (_benchItems[i] != null && (_playerInventory == null || _playerInventory.GetItemCount(_benchItems[i]) <= 0))
                    {
                        _benchItems[i] = null;
                    }
                }
                RebuildAllPanels();
            }
        }

        // =====================================================================
        // PANEL REFRESHERS
        // =====================================================================
        private void UpdateStationBanner(bool nearWorkbench)
        {
            if (_stationBannerBg != null)
            {
                _stationBannerBg.color = nearWorkbench
                    ? new Color(0.16f, 0.34f, 0.20f, 0.92f)
                    : new Color(0.28f, 0.19f, 0.11f, 0.92f);
            }
            if (_stationBannerText != null)
            {
                _stationBannerText.text = nearWorkbench
                    ? "<color=#88FFAA>WORKBENCH ACTIVE</color>  •  All Hand-Craft & Tiered Recipes (Stone -> Adamantite & Stew) Unlocked!"
                    : "<color=#FFE088>HAND CRAFTING</color>  •  Drag materials to the Bench or click FILL. Build a <b>Workbench</b> (4 Wood + 3 Stone + 2 Rope) to unlock higher tiers!";
            }
        }

        private void RefreshCharacterGearColumn()
        {
            if (_charStatsText != null)
            {
                int hp = _playerHealth != null ? Mathf.CeilToInt(_playerHealth.CurrentHealth) : 100;
                int maxHp = _playerHealth != null ? Mathf.CeilToInt(_playerHealth.MaxHealth) : 100;
                int augs = AugmentManager.Instance != null ? AugmentManager.Instance.TotalActiveAugmentCount : 0;
                _charStatsText.text = $"<b><color=#FFE078>QUENE</color></b>\n<size=11.5><color=#FF9999>HP: {hp}/{maxHp}</color>\n<color=#E6D5B8>Augments: {augs}</color></size>";
            }

            string[] defaultSlotNames = { "[1] Sword", "[2] Axe", "[3] Pickaxe", "[4] Torch" };
            for (int i = 0; i < 4; i++)
            {
                EquipmentItemDataSO eq = _playerHotbar != null ? _playerHotbar.GetEquipmentInSlot(i) : null;
                bool active = _playerHotbar != null && _playerHotbar.ActiveSlotIndex == i;

                if (_gearBgImgs[i] != null)
                {
                    IndieHUDTheme.ApplySlotStyle(_gearBgImgs[i], active);
                }
                if (_gearIconImgs[i] != null)
                {
                    if (eq != null && eq.weaponSprite != null)
                    {
                        _gearIconImgs[i].enabled = true;
                        _gearIconImgs[i].sprite = eq.weaponSprite;
                        _gearIconImgs[i].color = eq.tierTintColor;
                    }
                    else
                    {
                        _gearIconImgs[i].enabled = false;
                    }
                }
                if (_gearNameTexts[i] != null)
                {
                    if (eq != null)
                    {
                        string hex = ColorUtility.ToHtmlStringRGB(EquipmentItemDataSO.GetCanonicalTierColor(eq.materialTier));
                        string stat = eq.weaponDamageBonus > 0f ? $"+{eq.weaponDamageBonus:0} DMG" : $"x{eq.harvestPowerMultiplier:0.0} Mine";
                        _gearNameTexts[i].text = $"<b><color=#{hex}>{eq.displayName}</color></b>\n<size=10.5><color=#D8C8AE>{stat}</color></size>";
                    }
                    else
                    {
                        _gearNameTexts[i].text = $"<color=#9C8B74>{defaultSlotNames[i]}\n<size=10>(Empty)</size></color>";
                    }
                }
            }
        }

        private void RebuildBagGrid()
        {
            for (int i = 0; i < _spawnedBagSlots.Count; i++)
            {
                if (_spawnedBagSlots[i] != null) Destroy(_spawnedBagSlots[i]);
            }
            _spawnedBagSlots.Clear();

            IReadOnlyList<ItemStack> stacks = _playerInventory != null ? _playerInventory.Slots : null;
            int stackCount = stacks != null ? stacks.Count : 0;

            for (int i = 0; i < BagSlotCount; i++)
            {
                ItemStack st = i < stackCount ? stacks[i] : null;
                bool hasItem = st != null && st.itemData != null && st.quantity > 0;

                GameObject slotObj = new GameObject($"BagSlot_{i:00}", typeof(RectTransform));
                slotObj.transform.SetParent(_bagGridRoot, false);

                Image bg = slotObj.AddComponent<Image>();
                IndieHUDTheme.ApplySlotStyle(bg, isSelected: false, customTint: hasItem ? Color.white : new Color(0.80f, 0.74f, 0.68f, 0.85f));

                if (hasItem)
                {
                    GameObject iconGo = new GameObject("Icon", typeof(RectTransform));
                    iconGo.transform.SetParent(slotObj.transform, false);
                    RectTransform ir = iconGo.GetComponent<RectTransform>();
                    ir.anchorMin = new Vector2(0.14f, 0.22f);
                    ir.anchorMax = new Vector2(0.86f, 0.88f);
                    ir.offsetMin = Vector2.zero;
                    ir.offsetMax = Vector2.zero;
                    Image img = iconGo.AddComponent<Image>();
                    img.sprite = st.itemData.icon;
                    img.preserveAspect = true;
                    img.raycastTarget = false;

                    GameObject cntGo = new GameObject("Count", typeof(RectTransform));
                    cntGo.transform.SetParent(slotObj.transform, false);
                    RectTransform cr = cntGo.GetComponent<RectTransform>();
                    cr.anchorMin = new Vector2(0f, 0f);
                    cr.anchorMax = new Vector2(1f, 0.30f);
                    cr.offsetMin = new Vector2(4f, 3f);
                    cr.offsetMax = new Vector2(-5f, 0f);
                    TextMeshProUGUI cntTmp = cntGo.AddComponent<TextMeshProUGUI>();
                    cntTmp.text = $"x{st.quantity}";
                    cntTmp.fontSize = 11.5f;
                    cntTmp.fontStyle = FontStyles.Bold;
                    cntTmp.alignment = TextAlignmentOptions.BottomRight;
                    cntTmp.color = new Color(1.0f, 0.92f, 0.66f, 1f);
                    cntTmp.raycastTarget = false;

                    BagSlotDragHandler handler = slotObj.AddComponent<BagSlotDragHandler>();
                    handler.Bind(this, st.itemData, st.quantity);
                }

                _spawnedBagSlots.Add(slotObj);
            }
        }

        private void RefreshBenchVisuals(bool nearWorkbench)
        {
            var placedMap = new Dictionary<ItemDataSO, int>();
            for (int i = 0; i < BenchSlotCount; i++)
            {
                ItemDataSO it = _benchItems[i];
                int owned = (it != null && _playerInventory != null) ? _playerInventory.GetItemCount(it) : 0;
                if (it != null && owned <= 0)
                {
                    _benchItems[i] = null;
                    it = null;
                }

                if (it != null)
                {
                    placedMap[it] = owned;
                    if (_benchIconImgs[i] != null)
                    {
                        _benchIconImgs[i].enabled = true;
                        _benchIconImgs[i].sprite = it.icon;
                        _benchIconImgs[i].color = Color.white;
                    }
                    if (_benchLabelTexts[i] != null) _benchLabelTexts[i].text = $"{it.itemName}\n(x{owned})";
                    if (_benchBgImgs[i] != null) IndieHUDTheme.ApplySlotStyle(_benchBgImgs[i], isSelected: true);
                }
                else
                {
                    if (_benchIconImgs[i] != null) _benchIconImgs[i].enabled = false;
                    if (_benchLabelTexts[i] != null) _benchLabelTexts[i].text = "DROP\nITEM";
                    if (_benchBgImgs[i] != null) IndieHUDTheme.ApplySlotStyle(_benchBgImgs[i], isSelected: false);
                }
            }

            _matchedBenchRecipe = CraftingForge.Instance != null
                ? CraftingForge.Instance.FindMatchingRecipe(placedMap, nearWorkbench, out _matchedBenchBlockedByStation)
                : null;

            if (_matchedBenchRecipe != null)
            {
                if (_outputIconImg != null)
                {
                    _outputIconImg.enabled = true;
                    _outputIconImg.sprite = _matchedBenchRecipe.GetResultIcon();
                    _outputIconImg.color = _matchedBenchBlockedByStation ? new Color(0.55f, 0.50f, 0.45f, 0.8f) : _matchedBenchRecipe.GetResultTint();
                }
                if (_outputTitleText != null)
                {
                    _outputTitleText.text = _matchedBenchBlockedByStation
                        ? $"<b>{_matchedBenchRecipe.displayName}</b>\n<color=#FFBB66>Stand near a Workbench!</color>"
                        : $"<b><color=#88FFAA>{_matchedBenchRecipe.displayName}</color></b>\n<size=10.5><color=#E8DCC8>{_matchedBenchRecipe.description}</color></size>";
                }
                if (_benchCraftBtn != null) _benchCraftBtn.interactable = !_matchedBenchBlockedByStation;
                if (_benchCraftBtnImg != null)
                {
                    IndieHUDTheme.ApplyOakButton(_benchCraftBtnImg, _matchedBenchBlockedByStation
                        ? new Color(0.75f, 0.55f, 0.45f, 0.9f)
                        : new Color(0.68f, 1.0f, 0.72f, 1f));
                }
                if (_benchCraftBtnText != null)
                {
                    _benchCraftBtnText.text = _matchedBenchBlockedByStation
                        ? "NEED BENCH"
                        : (_matchedBenchRecipe.spawnsWorkbenchOnCraft ? "BUILD BENCH" : "CRAFT ITEM");
                }
            }
            else
            {
                if (_outputIconImg != null) _outputIconImg.enabled = false;
                if (_outputTitleText != null)
                {
                    _outputTitleText.text = placedMap.Count > 0
                        ? "<color=#FFCC77>No matching recipe yet</color>\n<size=10.5>Add more materials or click FILL below.</size>"
                        : "<color=#D8C8AE>Crafting Output</color>\n<size=10.5>Drag items from Bag or click FILL below.</size>";
                }
                if (_benchCraftBtn != null) _benchCraftBtn.interactable = false;
                if (_benchCraftBtnImg != null) IndieHUDTheme.ApplyOakButton(_benchCraftBtnImg, new Color(0.65f, 0.60f, 0.56f, 0.75f));
                if (_benchCraftBtnText != null) _benchCraftBtnText.text = "PLACE ITEMS";
            }
        }

        private void RebuildRecipeBook(bool nearWorkbench)
        {
            for (int i = 0; i < _spawnedRecipeRows.Count; i++)
            {
                if (_spawnedRecipeRows[i] != null) Destroy(_spawnedRecipeRows[i]);
            }
            _spawnedRecipeRows.Clear();

            var recipes = CraftingForge.Instance.Recipes;
            for (int i = 0; i < recipes.Count; i++)
            {
                CraftingRecipeSO recipe = recipes[i];
                if (recipe == null) continue;
                _spawnedRecipeRows.Add(BuildRecipeRow(recipe, nearWorkbench));
            }
        }

        private GameObject BuildRecipeRow(CraftingRecipeSO recipe, bool nearWorkbench)
        {
            bool stationLocked = recipe.requiresWorkbench && !nearWorkbench;
            bool canCraft = CraftingForge.Instance != null && CraftingForge.Instance.CanCraft(recipe, _playerInventory, nearWorkbench);
            Color tierColor = EquipmentItemDataSO.GetCanonicalTierColor(recipe.tier);

            GameObject row = new GameObject($"RecipeRow_{recipe.recipeId}", typeof(RectTransform));
            row.transform.SetParent(_benchRecipeListRoot, false);

            LayoutElement le = row.AddComponent<LayoutElement>();
            le.preferredHeight = 56f;
            le.minHeight = 56f;

            Image rowBg = row.AddComponent<Image>();
            rowBg.color = canCraft
                ? new Color(0.24f, 0.20f, 0.14f, 0.94f)
                : (stationLocked ? new Color(0.18f, 0.13f, 0.11f, 0.80f) : new Color(0.16f, 0.12f, 0.09f, 0.86f));

            // 1. Icon
            GameObject iconObj = new GameObject("Icon", typeof(RectTransform));
            iconObj.transform.SetParent(row.transform, false);
            RectTransform ir = iconObj.GetComponent<RectTransform>();
            ir.anchorMin = new Vector2(0f, 0.5f);
            ir.anchorMax = new Vector2(0f, 0.5f);
            ir.pivot = new Vector2(0f, 0.5f);
            ir.anchoredPosition = new Vector2(8f, 0f);
            ir.sizeDelta = new Vector2(38f, 38f);
            Image iconImg = iconObj.AddComponent<Image>();
            iconImg.sprite = recipe.GetResultIcon();
            iconImg.color = stationLocked ? new Color(0.55f, 0.50f, 0.45f, 0.8f) : recipe.GetResultTint();
            iconImg.preserveAspect = true;

            // 2. Title + Ingredients
            GameObject textObj = new GameObject("InfoText", typeof(RectTransform));
            textObj.transform.SetParent(row.transform, false);
            RectTransform tr = textObj.GetComponent<RectTransform>();
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = new Vector2(54f, 4f);
            tr.offsetMax = new Vector2(-156f, -4f);

            TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
            tmp.fontSize = 12.5f;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.text = FormatRecipeText(recipe, tierColor, stationLocked);

            // 3. Auto-Fill Button
            CraftingRecipeSO captured = recipe;
            Button fillBtn = CreateSmallRowButton(row.transform, "FillBtn", "FILL", new Vector2(-88f, 0f), new Vector2(58f, 32f),
                new Color(1.0f, 0.92f, 0.74f, 1f), true);
            fillBtn.onClick.AddListener(() => AutoFillBenchFromRecipe(captured));

            // 4. Direct Craft Button
            Color craftTint = canCraft
                ? new Color(0.68f, 1.0f, 0.72f, 1f)
                : (stationLocked ? new Color(0.78f, 0.58f, 0.48f, 0.85f) : new Color(0.60f, 0.55f, 0.52f, 0.75f));
            string craftLbl = canCraft ? (recipe.spawnsWorkbenchOnCraft ? "BUILD" : "CRAFT") : (stationLocked ? "BENCH" : "LOCKED");
            Button craftBtn = CreateSmallRowButton(row.transform, "CraftBtn", craftLbl, new Vector2(-8f, 0f), new Vector2(74f, 32f), craftTint, canCraft);
            craftBtn.onClick.AddListener(() =>
            {
                if (CraftingForge.Instance != null && CraftingForge.Instance.TryCraft(captured, _playerInventory, _playerHotbar, nearWorkbench))
                {
                    SetTooltip($"<color=#88FFAA>Crafted <b>{captured.displayName}</b>!</color>");
                    RebuildAllPanels();
                }
            });

            return row;
        }

        private string FormatRecipeText(CraftingRecipeSO recipe, Color tierColor, bool stationLocked)
        {
            string hex = ColorUtility.ToHtmlStringRGB(tierColor);
            string tag = recipe.requiresWorkbench
                ? (stationLocked ? " <color=#FFBB66>[BENCH]</color>" : " <color=#88FFAA>[BENCH]</color>")
                : " <color=#FFE89E>[HAND]</color>";

            StringBuilder sb = new StringBuilder();
            sb.Append($"<b><color=#{hex}>{recipe.displayName}</color></b><size=10.5>{tag}</size>\n<size=11>");
            for (int i = 0; i < recipe.ingredients.Count; i++)
            {
                var ing = recipe.ingredients[i];
                if (ing.item == null) continue;
                int owned = _playerInventory != null ? _playerInventory.GetItemCount(ing.item) : 0;
                string col = owned >= ing.requiredAmount ? "#88FF9E" : "#FF8877";
                if (i > 0) sb.Append("  |  ");
                sb.Append($"<color={col}>{ing.item.itemName} {owned}/{ing.requiredAmount}</color>");
            }
            sb.Append("</size>");
            return sb.ToString();
        }

        // =====================================================================
        // HANDCRAFTED RUSTIC WORKSPACE BUILDER (3 COLUMNS: GEAR | BAG | CRAFT)
        // =====================================================================
        private void EnsureUnifiedWorkspaceBuilt()
        {
            if (_workspaceRoot != null || _modalRootPanel == null) return;
            var cat = IndieHUDTheme.Catalog;

            for (int i = 0; i < _modalRootPanel.transform.childCount; i++)
            {
                _modalRootPanel.transform.GetChild(i).gameObject.SetActive(false);
            }

            _workspaceRoot = new GameObject("Unified_InventoryCrafting_Card", typeof(RectTransform));
            _workspaceRoot.transform.SetParent(_modalRootPanel.transform, false);
            RectTransform cardRt = _workspaceRoot.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(1060f, 606f);

            IndieHUDTheme.ApplyWoodPanel(_workspaceRoot.AddComponent<Image>());

            // Header Title + Close Button
            CreateText("HeaderTitle", _workspaceRoot.transform, "QUENE'S SATCHEL, GEAR  &  CRAFTING BENCH", 21f, FontStyles.Bold,
                cat != null ? cat.warmGoldText : new Color(1.0f, 0.88f, 0.48f, 1f),
                new Vector2(-210f, 272f), new Vector2(580f, 34f), TextAlignmentOptions.MidlineLeft);

            Button closeBtn = CreateAnchoredButton(_workspaceRoot.transform, "UnifiedCloseBtn", "CLOSE [ESC]",
                new Vector2(452f, 272f), new Vector2(116f, 32f), new Color(1.0f, 0.72f, 0.66f, 1f));
            closeBtn.onClick.AddListener(CloseModal);

            // Station Status Banner
            GameObject bannerGo = new GameObject("StationBanner", typeof(RectTransform));
            bannerGo.transform.SetParent(_workspaceRoot.transform, false);
            RectTransform brt = bannerGo.GetComponent<RectTransform>();
            brt.anchoredPosition = new Vector2(0f, 232f);
            brt.sizeDelta = new Vector2(1018f, 32f);
            _stationBannerBg = bannerGo.AddComponent<Image>();
            _stationBannerText = CreateText("BannerText", bannerGo.transform, "", 12.5f, FontStyles.Bold, Color.white,
                Vector2.zero, new Vector2(996f, 28f), TextAlignmentOptions.Center);

            // === COLUMN 1 (FAR LEFT): CHARACTER & 4 EQUIPPED WEAPONS ===
            GameObject charPanel = new GameObject("CharacterGearPanel", typeof(RectTransform));
            charPanel.transform.SetParent(_workspaceRoot.transform, false);
            charPanel.GetComponent<RectTransform>().anchoredPosition = new Vector2(-416f, -18f);
            charPanel.GetComponent<RectTransform>().sizeDelta = new Vector2(186f, 452f);
            IndieHUDTheme.ApplyParchmentPanel(charPanel.AddComponent<Image>());

            // Portrait + Stats header
            GameObject pBox = new GameObject("CharPortraitBox", typeof(RectTransform));
            pBox.transform.SetParent(charPanel.transform, false);
            pBox.GetComponent<RectTransform>().anchoredPosition = new Vector2(-44f, 174f);
            pBox.GetComponent<RectTransform>().sizeDelta = new Vector2(68f, 68f);
            IndieHUDTheme.ApplySlotStyle(pBox.AddComponent<Image>(), isSelected: true);

            GameObject pSprite = new GameObject("Sprite", typeof(RectTransform));
            pSprite.transform.SetParent(pBox.transform, false);
            pSprite.GetComponent<RectTransform>().sizeDelta = new Vector2(56f, 56f);
            Image psImg = pSprite.AddComponent<Image>();
            psImg.preserveAspect = true;
            if (cat != null && cat.portraitQuene != null) psImg.sprite = cat.portraitQuene;

            _charStatsText = CreateText("CharStats", charPanel.transform, "QUENE", 14f, FontStyles.Normal, Color.white,
                new Vector2(36f, 174f), new Vector2(88f, 68f), TextAlignmentOptions.MidlineLeft);

            CreateText("GearSubheader", charPanel.transform, "EQUIPPED GEAR", 12f, FontStyles.Bold,
                new Color(1.0f, 0.88f, 0.52f, 1f), new Vector2(0f, 122f), new Vector2(166f, 22f), TextAlignmentOptions.Center);

            // 4 Interactive Weapon/Tool Rows (Sword, Axe, Pickaxe, Torch)
            for (int i = 0; i < 4; i++)
            {
                int slotIdx = i;
                GameObject gRow = new GameObject($"GearSlot_{i}", typeof(RectTransform));
                gRow.transform.SetParent(charPanel.transform, false);
                gRow.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 70f - i * 74f);
                gRow.GetComponent<RectTransform>().sizeDelta = new Vector2(164f, 66f);

                Image gBg = gRow.AddComponent<Image>();
                IndieHUDTheme.ApplySlotStyle(gBg, isSelected: false);
                _gearBgImgs[i] = gBg;

                Button gBtn = gRow.AddComponent<Button>();
                gBtn.onClick.AddListener(() =>
                {
                    if (_playerHotbar != null)
                    {
                        _playerHotbar.SelectSlot(slotIdx);
                        RefreshCharacterGearColumn();
                    }
                });

                GameObject gIc = new GameObject("Icon", typeof(RectTransform));
                gIc.transform.SetParent(gRow.transform, false);
                gIc.GetComponent<RectTransform>().anchoredPosition = new Vector2(-52f, 0f);
                gIc.GetComponent<RectTransform>().sizeDelta = new Vector2(44f, 44f);
                Image giImg = gIc.AddComponent<Image>();
                giImg.preserveAspect = true;
                giImg.enabled = false;
                _gearIconImgs[i] = giImg;

                _gearNameTexts[i] = CreateText("GearName", gRow.transform, "", 11.5f, FontStyles.Normal, Color.white,
                    new Vector2(24f, 0f), new Vector2(102f, 52f), TextAlignmentOptions.MidlineLeft);
            }

            CreateText("GearTip", charPanel.transform, "<color=#B8A68C>Click gear to equip.\nRight-click food to eat.</color>",
                10.5f, FontStyles.Italic, Color.white, new Vector2(0f, -198f), new Vector2(164f, 34f), TextAlignmentOptions.Center);

            // === COLUMN 2 (CENTER): 20-SLOT CARVED WOOD SURVIVAL BAG ===
            GameObject bagPanel = new GameObject("InventoryBagPanel", typeof(RectTransform));
            bagPanel.transform.SetParent(_workspaceRoot.transform, false);
            bagPanel.GetComponent<RectTransform>().anchoredPosition = new Vector2(-150f, -18f);
            bagPanel.GetComponent<RectTransform>().sizeDelta = new Vector2(326f, 452f);
            IndieHUDTheme.ApplyParchmentPanel(bagPanel.AddComponent<Image>());

            CreateText("BagHeader", bagPanel.transform, "SURVIVAL BAG  <size=10.5><color=#D8C4A0>(Drag to Bench / Click)</color></size>",
                13.5f, FontStyles.Bold, new Color(1.0f, 0.90f, 0.56f, 1f),
                new Vector2(0f, 204f), new Vector2(302f, 24f), TextAlignmentOptions.MidlineLeft);

            GameObject gridGo = new GameObject("BagGrid", typeof(RectTransform));
            gridGo.transform.SetParent(bagPanel.transform, false);
            gridGo.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 16f);
            gridGo.GetComponent<RectTransform>().sizeDelta = new Vector2(300f, 338f);
            GridLayoutGroup glg = gridGo.AddComponent<GridLayoutGroup>();
            glg.cellSize = new Vector2(69f, 61f);
            glg.spacing = new Vector2(8f, 7f);
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 4;
            _bagGridRoot = gridGo.transform;

            GameObject tipBg = new GameObject("TooltipBox", typeof(RectTransform));
            tipBg.transform.SetParent(bagPanel.transform, false);
            tipBg.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -190f);
            tipBg.GetComponent<RectTransform>().sizeDelta = new Vector2(302f, 50f);
            tipBg.AddComponent<Image>().color = new Color(0.12f, 0.08f, 0.05f, 0.88f);
            _tooltipText = CreateText("TooltipText", tipBg.transform,
                "Drag materials into the Crafting Bench or click FILL on any recipe.",
                11f, FontStyles.Normal, new Color(0.95f, 0.90f, 0.80f, 0.95f), Vector2.zero, new Vector2(288f, 44f), TextAlignmentOptions.MidlineLeft);

            // === COLUMN 3 TOP (RIGHT): 3-SLOT DRAG-AND-DROP CRAFTING BENCH ===
            GameObject benchPanel = new GameObject("DragCraftingBenchPanel", typeof(RectTransform));
            benchPanel.transform.SetParent(_workspaceRoot.transform, false);
            benchPanel.GetComponent<RectTransform>().anchoredPosition = new Vector2(266f, 136f);
            benchPanel.GetComponent<RectTransform>().sizeDelta = new Vector2(486f, 144f);
            IndieHUDTheme.ApplyParchmentPanel(benchPanel.AddComponent<Image>());

            CreateText("BenchHeader", benchPanel.transform, "CRAFTING BENCH  <size=10.5><color=#E8D2A4>(Drop Ingredients)</color></size>",
                13f, FontStyles.Bold, new Color(1.0f, 0.90f, 0.56f, 1f),
                new Vector2(-42f, 52f), new Vector2(380f, 22f), TextAlignmentOptions.MidlineLeft);

            Button clearBenchBtn = CreateAnchoredButton(benchPanel.transform, "ClearBenchBtn", "CLEAR",
                new Vector2(198f, 52f), new Vector2(64f, 22f), new Color(1.0f, 0.78f, 0.72f, 1f));
            clearBenchBtn.onClick.AddListener(() =>
            {
                ClearBenchSlots();
                RefreshBenchVisuals(CraftingForge.Instance != null && CraftingForge.Instance.IsPlayerNearWorkbench());
            });

            for (int i = 0; i < BenchSlotCount; i++)
            {
                int slotIdx = i;
                GameObject dropObj = new GameObject($"BenchDropSlot_{i}", typeof(RectTransform));
                dropObj.transform.SetParent(benchPanel.transform, false);
                dropObj.GetComponent<RectTransform>().anchoredPosition = new Vector2(-194f + i * 74f, -12f);
                dropObj.GetComponent<RectTransform>().sizeDelta = new Vector2(66f, 78f);

                Image dBg = dropObj.AddComponent<Image>();
                IndieHUDTheme.ApplySlotStyle(dBg, isSelected: false);
                _benchBgImgs[i] = dBg;

                GameObject icGo = new GameObject("Icon", typeof(RectTransform));
                icGo.transform.SetParent(dropObj.transform, false);
                icGo.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 12f);
                icGo.GetComponent<RectTransform>().sizeDelta = new Vector2(38f, 38f);
                Image icImg = icGo.AddComponent<Image>();
                icImg.preserveAspect = true;
                icImg.enabled = false;
                icImg.raycastTarget = false;
                _benchIconImgs[i] = icImg;

                TextMeshProUGUI lbl = CreateText("SlotLabel", dropObj.transform, "DROP\nITEM", 9.5f, FontStyles.Bold,
                    new Color(0.90f, 0.84f, 0.72f, 0.88f), new Vector2(0f, -22f), new Vector2(60f, 26f), TextAlignmentOptions.Center);
                lbl.raycastTarget = false;
                _benchLabelTexts[i] = lbl;

                BenchDropSlotHandler dropHandler = dropObj.AddComponent<BenchDropSlotHandler>();
                dropHandler.Bind(this, slotIdx);
            }

            CreateText("Arrow", benchPanel.transform, "->", 20f, FontStyles.Bold, new Color(1f, 0.86f, 0.38f, 1f),
                new Vector2(-4f, -12f), new Vector2(28f, 32f), TextAlignmentOptions.Center);

            GameObject outBox = new GameObject("OutputPreview", typeof(RectTransform));
            outBox.transform.SetParent(benchPanel.transform, false);
            outBox.GetComponent<RectTransform>().anchoredPosition = new Vector2(46f, -12f);
            outBox.GetComponent<RectTransform>().sizeDelta = new Vector2(66f, 66f);
            IndieHUDTheme.ApplySlotStyle(outBox.AddComponent<Image>(), isSelected: true);

            GameObject outIc = new GameObject("OutIcon", typeof(RectTransform));
            outIc.transform.SetParent(outBox.transform, false);
            outIc.GetComponent<RectTransform>().sizeDelta = new Vector2(48f, 48f);
            _outputIconImg = outIc.AddComponent<Image>();
            _outputIconImg.preserveAspect = true;
            _outputIconImg.enabled = false;

            _outputTitleText = CreateText("OutTitle", benchPanel.transform, "", 11.5f, FontStyles.Normal, Color.white,
                new Vector2(160f, 12f), new Vector2(146f, 48f), TextAlignmentOptions.MidlineLeft);

            _benchCraftBtn = CreateAnchoredButton(benchPanel.transform, "BenchCraftBtn", "PLACE ITEMS",
                new Vector2(160f, -34f), new Vector2(144f, 30f), new Color(0.65f, 0.60f, 0.56f, 0.85f));
            _benchCraftBtnImg = _benchCraftBtn.GetComponent<Image>();
            _benchCraftBtnText = _benchCraftBtn.GetComponentInChildren<TextMeshProUGUI>();
            _benchCraftBtn.onClick.AddListener(OnBenchCraftClicked);

            // === COLUMN 3 BOTTOM (RIGHT): SCROLLABLE RECIPE BOOK ===
            GameObject bookPanel = new GameObject("RecipeBookPanel", typeof(RectTransform));
            bookPanel.transform.SetParent(_workspaceRoot.transform, false);
            bookPanel.GetComponent<RectTransform>().anchoredPosition = new Vector2(266f, -94f);
            bookPanel.GetComponent<RectTransform>().sizeDelta = new Vector2(486f, 298f);
            IndieHUDTheme.ApplyParchmentPanel(bookPanel.AddComponent<Image>());

            CreateText("BookHeader", bookPanel.transform, "RECIPE BOOK  <size=10.5><color=#D8C4A0>(Hand-Craft & Workbench)</color></size>",
                13f, FontStyles.Bold, new Color(1.0f, 0.90f, 0.56f, 1f),
                new Vector2(0f, 132f), new Vector2(462f, 22f), TextAlignmentOptions.MidlineLeft);

            GameObject scrollGo = new GameObject("RecipeScroll", typeof(RectTransform));
            scrollGo.transform.SetParent(bookPanel.transform, false);
            scrollGo.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -12f);
            scrollGo.GetComponent<RectTransform>().sizeDelta = new Vector2(464f, 256f);

            ScrollRect sr = scrollGo.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.vertical = true;
            sr.scrollSensitivity = 28f;

            GameObject viewport = new GameObject("Viewport", typeof(RectTransform));
            viewport.transform.SetParent(scrollGo.transform, false);
            RectTransform vpRt = viewport.GetComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = Vector2.zero;
            vpRt.offsetMax = Vector2.zero;
            viewport.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.01f);
            viewport.AddComponent<Mask>().showMaskGraphic = false;

            GameObject content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(viewport.transform, false);
            RectTransform cRt = content.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(0.5f, 1f);
            cRt.offsetMin = Vector2.zero;
            cRt.offsetMax = Vector2.zero;

            VerticalLayoutGroup vlg = content.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = content.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            sr.viewport = vpRt;
            sr.content = cRt;
            _benchRecipeListRoot = content.transform;

            // Floating Drag Ghost
            GameObject ghostGo = new GameObject("DragGhostIcon", typeof(RectTransform));
            ghostGo.transform.SetParent(_workspaceRoot.transform, false);
            ghostGo.GetComponent<RectTransform>().sizeDelta = new Vector2(52f, 52f);
            _dragGhostImage = ghostGo.AddComponent<Image>();
            _dragGhostImage.preserveAspect = true;
            _dragGhostImage.raycastTarget = false;
            ghostGo.SetActive(false);
        }

        private static TextMeshProUGUI CreateText(string name, Transform parent, string text, float size, FontStyles style, Color color, Vector2 pos, Vector2 dims, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = dims;
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            return tmp;
        }

        private static Button CreateAnchoredButton(Transform parent, string name, string label, Vector2 pos, Vector2 size, Color tintColor)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            IndieHUDTheme.ApplyOakButton(go.AddComponent<Image>(), tintColor);
            Button btn = go.AddComponent<Button>();
            CreateText("Label", go.transform, label, 12.5f, FontStyles.Bold, new Color(1f, 0.96f, 0.88f, 1f), Vector2.zero, size, TextAlignmentOptions.Center);
            return btn;
        }

        private static Button CreateSmallRowButton(Transform parent, string name, string label, Vector2 rightPos, Vector2 size, Color tintColor, bool interactable)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = rightPos;
            rt.sizeDelta = size;
            IndieHUDTheme.ApplyOakButton(go.AddComponent<Image>(), tintColor);
            Button btn = go.AddComponent<Button>();
            btn.interactable = interactable;
            CreateText("Label", go.transform, label, 12f, FontStyles.Bold, new Color(1f, 0.96f, 0.88f, 1f), Vector2.zero, size, TextAlignmentOptions.Center);
            return btn;
        }

        private void HandleInventoryChanged()
        {
            if (_isOpen) RebuildAllPanels();
        }

        private void HandleHotbarChanged(int _)
        {
            if (_isOpen) RefreshCharacterGearColumn();
        }

        private void LocatePlayerComponents()
        {
            if (_playerHotbar == null) _playerHotbar = FindAnyObjectByType<PlayerHotbarController>();
            if (_playerInventory == null)
            {
                _playerInventory = _playerHotbar != null
                    ? _playerHotbar.GetComponent<InventorySystem>()
                    : FindAnyObjectByType<InventorySystem>();
            }
            if (_playerHealth == null)
            {
                _playerHealth = _playerHotbar != null
                    ? _playerHotbar.GetComponent<HealthSystem>()
                    : FindAnyObjectByType<HealthSystem>();
            }
        }
    }

    public class BagSlotDragHandler : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerEnterHandler, IPointerClickHandler
    {
        private CraftingModalUI _owner;
        private ItemDataSO _item;
        private int _quantity;

        public void Bind(CraftingModalUI owner, ItemDataSO item, int quantity)
        {
            _owner = owner;
            _item = item;
            _quantity = quantity;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_owner == null || _item == null) return;
            _owner.SetTooltip($"<b>{_item.itemName} (x{_quantity})</b> — {_item.description}");
        }

        public void OnBeginDrag(PointerEventData eventData) => _owner?.BeginItemDrag(_item, eventData.position);
        public void OnDrag(PointerEventData eventData) => _owner?.UpdateItemDrag(eventData.position);
        public void OnEndDrag(PointerEventData eventData) => _owner?.EndItemDrag();

        public void OnPointerClick(PointerEventData eventData)
        {
            _owner?.QuickPlaceOrUseBagItem(_item, eventData.button == PointerEventData.InputButton.Right);
        }
    }

    public class BenchDropSlotHandler : MonoBehaviour, IDropHandler, IPointerClickHandler
    {
        private CraftingModalUI _owner;
        private int _slotIndex;

        public void Bind(CraftingModalUI owner, int slotIndex)
        {
            _owner = owner;
            _slotIndex = slotIndex;
        }

        public void OnDrop(PointerEventData eventData) => _owner?.DropItemOntoBenchSlot(_slotIndex);
        public void OnPointerClick(PointerEventData eventData) => _owner?.ClearSingleBenchSlot(_slotIndex);
    }
}
