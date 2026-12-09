using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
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
    /// Presentation Layer: Minimal, Icon-First Handcrafted Rustic Valheim / Minecraft Inventory & Crafting Workspace.
    /// Designed with zero text clutter: compact station/gold pills, clean 4-slot Gear showcase, 20-slot Bag grid,
    /// visual 3-slot Drag-and-Drop Bench, and Icon-Driven Recipe rows ([Icon] owned/req).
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
        private TextMeshProUGUI _stationPillText;
        private Image _stationPillBg;
        private TextMeshProUGUI _goldHeaderText;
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
        private readonly TextMeshProUGUI[] _benchCountTexts = new TextMeshProUGUI[BenchSlotCount];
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
                if (_isOpen) CloseModal();
                else if (GameModalState.CanOpenCraftingModal()) OpenModal();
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
            SetTooltip(string.Empty);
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
            UpdateHeaderPills(nearWorkbench);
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
            SetTooltip($"<b>{item.itemName}</b>");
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
                SetTooltip($"<color=#88FFAA>+ {_matchedBenchRecipe.displayName}</color>");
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
        // PANEL REFRESHERS (ICON-FIRST, MINIMAL TEXT)
        // =====================================================================
        private void UpdateHeaderPills(bool nearWorkbench)
        {
            if (_stationPillBg != null)
            {
                _stationPillBg.color = nearWorkbench
                    ? new Color(0.18f, 0.42f, 0.24f, 0.95f)
                    : new Color(0.32f, 0.22f, 0.13f, 0.95f);
            }
            if (_stationPillText != null)
            {
                _stationPillText.text = nearWorkbench ? "<color=#98FFAA>BENCH</color>" : "<color=#FFE088>HAND</color>";
            }
            if (_goldHeaderText != null)
            {
                int gold = PlayerGoldWallet.Instance != null ? PlayerGoldWallet.Instance.CurrentGold : 0;
                _goldHeaderText.text = $"{gold} G";
            }
        }

        private void RefreshCharacterGearColumn()
        {
            if (_charStatsText != null)
            {
                int hp = _playerHealth != null ? Mathf.CeilToInt(_playerHealth.CurrentHealth) : 100;
                int maxHp = _playerHealth != null ? Mathf.CeilToInt(_playerHealth.MaxHealth) : 100;
                _charStatsText.text = $"<b><color=#FFE078>QUENE</color></b>\n<size=11.5><color=#FF9E9E>HP {hp}/{maxHp}</color></size>";
            }

            string[] shortKeys = { "[1]", "[2]", "[3]", "[4]" };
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
                        _gearNameTexts[i].text = $"<b><color=#{hex}>{eq.displayName}</color></b>";
                    }
                    else
                    {
                        _gearNameTexts[i].text = $"<color=#8C7D68>{shortKeys[i]} —</color>";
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
                IndieHUDTheme.ApplySlotStyle(bg, isSelected: false, customTint: hasItem ? Color.white : new Color(0.76f, 0.70f, 0.64f, 0.80f));

                if (hasItem)
                {
                    GameObject iconGo = new GameObject("Icon", typeof(RectTransform));
                    iconGo.transform.SetParent(slotObj.transform, false);
                    RectTransform ir = iconGo.GetComponent<RectTransform>();
                    ir.anchorMin = new Vector2(0.14f, 0.20f);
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
                    cr.offsetMin = new Vector2(4f, 2f);
                    cr.offsetMax = new Vector2(-5f, 0f);
                    TextMeshProUGUI cntTmp = cntGo.AddComponent<TextMeshProUGUI>();
                    cntTmp.text = st.quantity.ToString();
                    cntTmp.fontSize = 12f;
                    cntTmp.fontStyle = FontStyles.Bold;
                    cntTmp.alignment = TextAlignmentOptions.BottomRight;
                    cntTmp.color = new Color(1.0f, 0.94f, 0.72f, 1f);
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
                    if (_benchCountTexts[i] != null)
                    {
                        _benchCountTexts[i].text = owned.ToString();
                        _benchCountTexts[i].alignment = TextAlignmentOptions.BottomRight;
                        _benchCountTexts[i].color = new Color(1f, 0.92f, 0.68f, 1f);
                    }
                    if (_benchBgImgs[i] != null) IndieHUDTheme.ApplySlotStyle(_benchBgImgs[i], isSelected: true);
                }
                else
                {
                    if (_benchIconImgs[i] != null) _benchIconImgs[i].enabled = false;
                    if (_benchCountTexts[i] != null)
                    {
                        _benchCountTexts[i].text = "+";
                        _benchCountTexts[i].alignment = TextAlignmentOptions.Center;
                        _benchCountTexts[i].color = new Color(0.75f, 0.68f, 0.56f, 0.50f);
                    }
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
                        ? $"<b>{_matchedBenchRecipe.displayName}</b>\n<size=10.5><color=#FFBB66>Needs Bench</color></size>"
                        : $"<b><color=#88FFAA>{_matchedBenchRecipe.displayName}</color></b>";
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
                    bool isBuild = _matchedBenchRecipe.spawnsWorkbenchOnCraft || _matchedBenchRecipe.spawnsFurnaceOnCraft || _matchedBenchRecipe.spawnsCampfireOnCraft;
                    _benchCraftBtnText.text = _matchedBenchBlockedByStation
                        ? "BENCH"
                        : (isBuild ? "BUILD" : "CRAFT");
                }
            }
            else
            {
                if (_outputIconImg != null) _outputIconImg.enabled = false;
                if (_outputTitleText != null)
                {
                    _outputTitleText.text = placedMap.Count > 0
                        ? "<color=#FFCC77>—</color>"
                        : string.Empty;
                }
                if (_benchCraftBtn != null) _benchCraftBtn.interactable = false;
                if (_benchCraftBtnImg != null) IndieHUDTheme.ApplyOakButton(_benchCraftBtnImg, new Color(0.60f, 0.55f, 0.52f, 0.70f));
                if (_benchCraftBtnText != null) _benchCraftBtnText.text = "CRAFT";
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
            le.preferredHeight = 54f;
            le.minHeight = 54f;

            Image rowBg = row.AddComponent<Image>();
            rowBg.color = canCraft
                ? new Color(0.24f, 0.20f, 0.14f, 0.94f)
                : (stationLocked ? new Color(0.17f, 0.13f, 0.11f, 0.78f) : new Color(0.15f, 0.11f, 0.08f, 0.86f));

            // 1. Result Icon
            GameObject iconObj = new GameObject("Icon", typeof(RectTransform));
            iconObj.transform.SetParent(row.transform, false);
            RectTransform ir = iconObj.GetComponent<RectTransform>();
            ir.anchorMin = new Vector2(0f, 0.5f);
            ir.anchorMax = new Vector2(0f, 0.5f);
            ir.pivot = new Vector2(0f, 0.5f);
            ir.anchoredPosition = new Vector2(8f, 0f);
            ir.sizeDelta = new Vector2(36f, 36f);
            Image iconImg = iconObj.AddComponent<Image>();
            iconImg.sprite = recipe.GetResultIcon();
            iconImg.color = stationLocked ? new Color(0.55f, 0.50f, 0.45f, 0.8f) : recipe.GetResultTint();
            iconImg.preserveAspect = true;

            // 2. Concise Title (Top line)
            string hex = ColorUtility.ToHtmlStringRGB(tierColor);
            string benchDot = recipe.requiresWorkbench ? (stationLocked ? " <color=#FFBB66>[B]</color>" : " <color=#88FFAA>[B]</color>") : "";
            CreateAnchoredLeftText("Title", row.transform, $"<b><color=#{hex}>{recipe.displayName}</color></b><size=10>{benchDot}</size>",
                12.5f, new Vector2(52f, 11f), new Vector2(260f, 18f));

            // 3. Visual Mini Ingredient Icons + compact "owned/req" counts (Bottom line — ZERO long item names!)
            float ingX = 52f;
            for (int i = 0; i < recipe.ingredients.Count && i < 3; i++)
            {
                var ing = recipe.ingredients[i];
                if (ing.item == null) continue;
                int owned = _playerInventory != null ? _playerInventory.GetItemCount(ing.item) : 0;
                bool enough = owned >= ing.requiredAmount;

                GameObject miniIc = new GameObject($"IngIcon_{i}", typeof(RectTransform));
                miniIc.transform.SetParent(row.transform, false);
                RectTransform mir = miniIc.GetComponent<RectTransform>();
                mir.anchorMin = new Vector2(0f, 0.5f);
                mir.anchorMax = new Vector2(0f, 0.5f);
                mir.pivot = new Vector2(0f, 0.5f);
                mir.anchoredPosition = new Vector2(ingX, -11f);
                mir.sizeDelta = new Vector2(18f, 18f);
                Image mImg = miniIc.AddComponent<Image>();
                mImg.sprite = ing.item.icon;
                mImg.preserveAspect = true;
                mImg.color = enough ? Color.white : new Color(0.75f, 0.65f, 0.65f, 0.85f);

                string col = enough ? "#88FF9E" : "#FF8877";
                CreateAnchoredLeftText($"IngCnt_{i}", row.transform, $"<color={col}>{owned}/{ing.requiredAmount}</color>",
                    11f, new Vector2(ingX + 21f, -11f), new Vector2(44f, 18f));
                ingX += 70f;
            }

            // 4. Compact "+" Fill Button
            CraftingRecipeSO captured = recipe;
            Button fillBtn = CreateSmallRowButton(row.transform, "FillBtn", "+", new Vector2(-82f, 0f), new Vector2(32f, 30f),
                new Color(1.0f, 0.92f, 0.74f, 1f), true);
            fillBtn.onClick.AddListener(() => AutoFillBenchFromRecipe(captured));

            // 5. Compact Direct Craft Button
            Color craftTint = canCraft
                ? new Color(0.68f, 1.0f, 0.72f, 1f)
                : (stationLocked ? new Color(0.78f, 0.58f, 0.48f, 0.85f) : new Color(0.60f, 0.55f, 0.52f, 0.75f));
            bool campfireAtLimit = recipe.spawnsCampfireOnCraft && FindTheLover.Environment.CampfireSanctuary.HasActiveCampfire;
            bool isBuildRecipe = recipe.spawnsWorkbenchOnCraft || recipe.spawnsFurnaceOnCraft || recipe.spawnsCampfireOnCraft;
            string craftLbl = canCraft
                ? (isBuildRecipe ? "BUILD" : "CRAFT")
                : (campfireAtLimit ? "MAX 1" : (stationLocked ? "BENCH" : "LOCK"));
            Button craftBtn = CreateSmallRowButton(row.transform, "CraftBtn", craftLbl, new Vector2(-8f, 0f), new Vector2(68f, 30f), craftTint, canCraft);
            craftBtn.onClick.AddListener(() =>
            {
                if (CraftingForge.Instance != null && CraftingForge.Instance.TryCraft(captured, _playerInventory, _playerHotbar, nearWorkbench))
                {
                    SetTooltip($"<color=#88FFAA>+ {captured.displayName}</color>");
                    RebuildAllPanels();
                }
            });

            return row;
        }

        // =====================================================================
        // COMPACT HANDCRAFTED RUSTIC WORKSPACE BUILDER (3 CLEAN COLUMNS)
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
            cardRt.sizeDelta = new Vector2(1010f, 548f);
            IndieHUDTheme.ApplyWoodPanel(_workspaceRoot.AddComponent<Image>());

            // Slim Top Bar: Title + Station Pill + Gold + X
            CreateText("HeaderTitle", _workspaceRoot.transform, "INVENTORY", 20f, FontStyles.Bold,
                cat != null ? cat.warmGoldText : new Color(1.0f, 0.88f, 0.48f, 1f),
                new Vector2(-410f, 244f), new Vector2(150f, 30f), TextAlignmentOptions.MidlineLeft);

            GameObject pillGo = new GameObject("StationPill", typeof(RectTransform));
            pillGo.transform.SetParent(_workspaceRoot.transform, false);
            pillGo.GetComponent<RectTransform>().anchoredPosition = new Vector2(-280f, 244f);
            pillGo.GetComponent<RectTransform>().sizeDelta = new Vector2(84f, 24f);
            _stationPillBg = pillGo.AddComponent<Image>();
            _stationPillText = CreateText("StationPillText", pillGo.transform, "HAND", 11.5f, FontStyles.Bold, Color.white,
                Vector2.zero, new Vector2(80f, 22f), TextAlignmentOptions.Center);

            _goldHeaderText = CreateText("GoldHeaderText", _workspaceRoot.transform, "0 G", 14.5f, FontStyles.Bold,
                new Color(1f, 0.88f, 0.42f, 1f), new Vector2(360f, 244f), new Vector2(110f, 26f), TextAlignmentOptions.MidlineRight);

            Button closeBtn = CreateAnchoredButton(_workspaceRoot.transform, "UnifiedCloseBtn", "X",
                new Vector2(468f, 244f), new Vector2(34f, 28f), new Color(1.0f, 0.68f, 0.62f, 1f));
            closeBtn.onClick.AddListener(CloseModal);

            // === COLUMN 1 (LEFT): QUENE & 4 EQUIPPED GEAR ===
            GameObject charPanel = new GameObject("CharacterGearPanel", typeof(RectTransform));
            charPanel.transform.SetParent(_workspaceRoot.transform, false);
            charPanel.GetComponent<RectTransform>().anchoredPosition = new Vector2(-396f, -18f);
            charPanel.GetComponent<RectTransform>().sizeDelta = new Vector2(180f, 464f);
            IndieHUDTheme.ApplyParchmentPanel(charPanel.AddComponent<Image>());

            GameObject pBox = new GameObject("CharPortraitBox", typeof(RectTransform));
            pBox.transform.SetParent(charPanel.transform, false);
            pBox.GetComponent<RectTransform>().anchoredPosition = new Vector2(-46f, 184f);
            pBox.GetComponent<RectTransform>().sizeDelta = new Vector2(58f, 58f);
            IndieHUDTheme.ApplySlotStyle(pBox.AddComponent<Image>(), isSelected: true);

            GameObject pSprite = new GameObject("Sprite", typeof(RectTransform));
            pSprite.transform.SetParent(pBox.transform, false);
            pSprite.GetComponent<RectTransform>().sizeDelta = new Vector2(48f, 48f);
            Image psImg = pSprite.AddComponent<Image>();
            psImg.preserveAspect = true;
            if (cat != null && cat.portraitQuene != null) psImg.sprite = cat.portraitQuene;

            _charStatsText = CreateText("CharStats", charPanel.transform, "QUENE", 13.5f, FontStyles.Normal, Color.white,
                new Vector2(32f, 184f), new Vector2(90f, 54f), TextAlignmentOptions.MidlineLeft);

            CreateText("GearSubheader", charPanel.transform, "GEAR", 12f, FontStyles.Bold,
                new Color(1.0f, 0.88f, 0.52f, 1f), new Vector2(0f, 134f), new Vector2(156f, 20f), TextAlignmentOptions.MidlineLeft);

            for (int i = 0; i < 4; i++)
            {
                int slotIdx = i;
                GameObject gRow = new GameObject($"GearSlot_{i}", typeof(RectTransform));
                gRow.transform.SetParent(charPanel.transform, false);
                gRow.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 82f - i * 78f);
                gRow.GetComponent<RectTransform>().sizeDelta = new Vector2(158f, 68f);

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
                gIc.GetComponent<RectTransform>().anchoredPosition = new Vector2(-48f, 0f);
                gIc.GetComponent<RectTransform>().sizeDelta = new Vector2(44f, 44f);
                Image giImg = gIc.AddComponent<Image>();
                giImg.preserveAspect = true;
                giImg.enabled = false;
                _gearIconImgs[i] = giImg;

                _gearNameTexts[i] = CreateText("GearName", gRow.transform, "", 12f, FontStyles.Normal, Color.white,
                    new Vector2(24f, 0f), new Vector2(96f, 46f), TextAlignmentOptions.MidlineLeft);
            }

            // === COLUMN 2 (CENTER): 20-SLOT BAG GRID ===
            GameObject bagPanel = new GameObject("InventoryBagPanel", typeof(RectTransform));
            bagPanel.transform.SetParent(_workspaceRoot.transform, false);
            bagPanel.GetComponent<RectTransform>().anchoredPosition = new Vector2(-134f, -18f);
            bagPanel.GetComponent<RectTransform>().sizeDelta = new Vector2(322f, 464f);
            IndieHUDTheme.ApplyParchmentPanel(bagPanel.AddComponent<Image>());

            CreateText("BagHeader", bagPanel.transform, "BAG", 12.5f, FontStyles.Bold,
                new Color(1.0f, 0.90f, 0.56f, 1f), new Vector2(0f, 212f), new Vector2(296f, 20f), TextAlignmentOptions.MidlineLeft);

            GameObject gridGo = new GameObject("BagGrid", typeof(RectTransform));
            gridGo.transform.SetParent(bagPanel.transform, false);
            gridGo.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 16f);
            gridGo.GetComponent<RectTransform>().sizeDelta = new Vector2(298f, 356f);
            GridLayoutGroup glg = gridGo.AddComponent<GridLayoutGroup>();
            glg.cellSize = new Vector2(68f, 64f);
            glg.spacing = new Vector2(8f, 8f);
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 4;
            _bagGridRoot = gridGo.transform;

            GameObject tipBg = new GameObject("TooltipBox", typeof(RectTransform));
            tipBg.transform.SetParent(bagPanel.transform, false);
            tipBg.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -200f);
            tipBg.GetComponent<RectTransform>().sizeDelta = new Vector2(298f, 36f);
            tipBg.AddComponent<Image>().color = new Color(0.11f, 0.08f, 0.05f, 0.82f);
            _tooltipText = CreateText("TooltipText", tipBg.transform, string.Empty,
                11.5f, FontStyles.Normal, new Color(0.95f, 0.90f, 0.80f, 0.96f), Vector2.zero, new Vector2(284f, 30f), TextAlignmentOptions.MidlineLeft);

            // === COLUMN 3 TOP (RIGHT): COMPACT 3-SLOT CRAFT BENCH ===
            GameObject benchPanel = new GameObject("DragCraftingBenchPanel", typeof(RectTransform));
            benchPanel.transform.SetParent(_workspaceRoot.transform, false);
            benchPanel.GetComponent<RectTransform>().anchoredPosition = new Vector2(262f, 152f);
            benchPanel.GetComponent<RectTransform>().sizeDelta = new Vector2(446f, 124f);
            IndieHUDTheme.ApplyParchmentPanel(benchPanel.AddComponent<Image>());

            CreateText("BenchHeader", benchPanel.transform, "CRAFT", 12.5f, FontStyles.Bold,
                new Color(1.0f, 0.90f, 0.56f, 1f), new Vector2(-130f, 44f), new Vector2(160f, 20f), TextAlignmentOptions.MidlineLeft);

            Button clearBenchBtn = CreateAnchoredButton(benchPanel.transform, "ClearBenchBtn", "CLR",
                new Vector2(190f, 44f), new Vector2(44f, 20f), new Color(1.0f, 0.78f, 0.72f, 1f));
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
                dropObj.GetComponent<RectTransform>().anchoredPosition = new Vector2(-176f + i * 66f, -12f);
                dropObj.GetComponent<RectTransform>().sizeDelta = new Vector2(58f, 58f);

                Image dBg = dropObj.AddComponent<Image>();
                IndieHUDTheme.ApplySlotStyle(dBg, isSelected: false);
                _benchBgImgs[i] = dBg;

                GameObject icGo = new GameObject("Icon", typeof(RectTransform));
                icGo.transform.SetParent(dropObj.transform, false);
                icGo.GetComponent<RectTransform>().sizeDelta = new Vector2(38f, 38f);
                Image icImg = icGo.AddComponent<Image>();
                icImg.preserveAspect = true;
                icImg.enabled = false;
                icImg.raycastTarget = false;
                _benchIconImgs[i] = icImg;

                TextMeshProUGUI cnt = CreateText("SlotCount", dropObj.transform, "+", 12f, FontStyles.Bold,
                    new Color(0.75f, 0.68f, 0.56f, 0.50f), Vector2.zero, new Vector2(48f, 48f), TextAlignmentOptions.Center);
                cnt.raycastTarget = false;
                _benchCountTexts[i] = cnt;

                BenchDropSlotHandler dropHandler = dropObj.AddComponent<BenchDropSlotHandler>();
                dropHandler.Bind(this, slotIdx);
            }

            CreateText("Arrow", benchPanel.transform, "->", 18f, FontStyles.Bold, new Color(1f, 0.86f, 0.38f, 1f),
                new Vector2(-10f, -12f), new Vector2(26f, 28f), TextAlignmentOptions.Center);

            GameObject outBox = new GameObject("OutputPreview", typeof(RectTransform));
            outBox.transform.SetParent(benchPanel.transform, false);
            outBox.GetComponent<RectTransform>().anchoredPosition = new Vector2(38f, -12f);
            outBox.GetComponent<RectTransform>().sizeDelta = new Vector2(58f, 58f);
            IndieHUDTheme.ApplySlotStyle(outBox.AddComponent<Image>(), isSelected: true);

            GameObject outIc = new GameObject("OutIcon", typeof(RectTransform));
            outIc.transform.SetParent(outBox.transform, false);
            outIc.GetComponent<RectTransform>().sizeDelta = new Vector2(42f, 42f);
            _outputIconImg = outIc.AddComponent<Image>();
            _outputIconImg.preserveAspect = true;
            _outputIconImg.enabled = false;

            _outputTitleText = CreateText("OutTitle", benchPanel.transform, string.Empty, 12f, FontStyles.Normal, Color.white,
                new Vector2(142f, 4f), new Vector2(130f, 34f), TextAlignmentOptions.MidlineLeft);

            _benchCraftBtn = CreateAnchoredButton(benchPanel.transform, "BenchCraftBtn", "CRAFT",
                new Vector2(142f, -26f), new Vector2(126f, 28f), new Color(0.60f, 0.55f, 0.52f, 0.75f));
            _benchCraftBtnImg = _benchCraftBtn.GetComponent<Image>();
            _benchCraftBtnText = _benchCraftBtn.GetComponentInChildren<TextMeshProUGUI>();
            _benchCraftBtn.onClick.AddListener(OnBenchCraftClicked);

            // === COLUMN 3 BOTTOM (RIGHT): ICON-DRIVEN RECIPE LIST ===
            GameObject bookPanel = new GameObject("RecipeBookPanel", typeof(RectTransform));
            bookPanel.transform.SetParent(_workspaceRoot.transform, false);
            bookPanel.GetComponent<RectTransform>().anchoredPosition = new Vector2(262f, -84f);
            bookPanel.GetComponent<RectTransform>().sizeDelta = new Vector2(446f, 332f);
            IndieHUDTheme.ApplyParchmentPanel(bookPanel.AddComponent<Image>());

            CreateText("BookHeader", bookPanel.transform, "RECIPES", 12.5f, FontStyles.Bold,
                new Color(1.0f, 0.90f, 0.56f, 1f), new Vector2(0f, 148f), new Vector2(420f, 20f), TextAlignmentOptions.MidlineLeft);

            GameObject scrollGo = new GameObject("RecipeScroll", typeof(RectTransform));
            scrollGo.transform.SetParent(bookPanel.transform, false);
            scrollGo.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -12f);
            scrollGo.GetComponent<RectTransform>().sizeDelta = new Vector2(424f, 290f);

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
            vlg.spacing = 5f;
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
            ghostGo.GetComponent<RectTransform>().sizeDelta = new Vector2(48f, 48f);
            _dragGhostImage = ghostGo.AddComponent<Image>();
            _dragGhostImage.preserveAspect = true;
            _dragGhostImage.raycastTarget = false;
            ghostGo.SetActive(false);
        }

        private static void CreateAnchoredLeftText(string name, Transform parent, string text, float size, Vector2 leftPos, Vector2 dims)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = leftPos;
            rt.sizeDelta = dims;
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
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
            CreateText("Label", go.transform, label, 12f, FontStyles.Bold, new Color(1f, 0.96f, 0.88f, 1f), Vector2.zero, size, TextAlignmentOptions.Center);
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
            CreateText("Label", go.transform, label, 11.5f, FontStyles.Bold, new Color(1f, 0.96f, 0.88f, 1f), Vector2.zero, size, TextAlignmentOptions.Center);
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

    public class BagSlotDragHandler : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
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
            _owner.SetTooltip($"<b>{_item.itemName}</b>  <color=#FFE078>x{_quantity}</color>");
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _owner?.SetTooltip(string.Empty);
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
