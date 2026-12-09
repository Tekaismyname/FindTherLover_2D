using System;
using System.Collections.Generic;
using UnityEngine;
using FindTheLover.Core;
using FindTheLover.Crafting.Data;
using FindTheLover.Items;
using FindTheLover.Player;

namespace FindTheLover.Crafting
{
    /// <summary>
    /// Logic Layer: Muck-Style Crafting Forge evaluating ingredient availability in InventorySystem,
    /// deducting resources atomically, upgrading PlayerHotbarController modular weapons/tools,
    /// and synchronizing live state to GameDataManager.
    /// </summary>
    public class CraftingForge : MonoBehaviour
    {
        public static CraftingForge Instance { get; private set; }

        [Header("Data Layer Recipe Catalog")]
        [Tooltip("Ordered list of craftable 5-tier weapons, tools, torches, and healing consumables.")]
        [SerializeField] private List<CraftingRecipeSO> _recipes = new List<CraftingRecipeSO>();

        [Header("Audio Feedback")]
        [SerializeField] private AudioClip _anvilCraftSFX;

        /// <summary>Broadcast whenever a recipe is successfully crafted.</summary>
        public event Action<CraftingRecipeSO> OnItemCrafted;

        /// <summary>Broadcast whenever the player builds a Crafting Workbench in the world.</summary>
        public event Action<WorkbenchStation> OnWorkbenchBuilt;

        public IReadOnlyList<CraftingRecipeSO> Recipes => _recipes;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        /// <summary>
        /// Replaces the recipe list dynamically (used by Editor builders and automated unit tests).
        /// </summary>
        public void SetRecipes(List<CraftingRecipeSO> recipes)
        {
            _recipes = recipes ?? new List<CraftingRecipeSO>();
        }

        /// <summary>
        /// Returns true if the active Player is currently standing within crafting range of any placed WorkbenchStation.
        /// </summary>
        public bool IsPlayerNearWorkbench()
        {
            GameObject player = GameObject.Find("Quene_Player") ?? GameObject.FindGameObjectWithTag("Player");
            if (player == null) return false;
            return WorkbenchStation.IsPositionNearAnyWorkbench(player.transform.position);
        }

        /// <summary>
        /// Returns true if the specified inventory holds enough of every required ingredient for this recipe
        /// and satisfies the recipe's Workbench station requirement.
        /// </summary>
        public bool CanCraft(CraftingRecipeSO recipe, InventorySystem inventory)
        {
            return CanCraft(recipe, inventory, IsPlayerNearWorkbench());
        }

        /// <summary>
        /// Deterministic overload allowing explicit Workbench proximity injection (used by UI and automated Unit Tests).
        /// </summary>
        public bool CanCraft(CraftingRecipeSO recipe, InventorySystem inventory, bool isNearWorkbench)
        {
            if (recipe == null || inventory == null) return false;
            if (recipe.requiresWorkbench && !isNearWorkbench) return false;
            if (recipe.spawnsCampfireOnCraft && FindTheLover.Environment.CampfireSanctuary.HasActiveCampfire) return false;
            if (recipe.ingredients == null || recipe.ingredients.Count == 0) return true;

            for (int i = 0; i < recipe.ingredients.Count; i++)
            {
                CraftingIngredient req = recipe.ingredients[i];
                if (req.item == null || req.requiredAmount <= 0) continue;
                if (inventory.GetItemCount(req.item) < req.requiredAmount)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Returns true if the player has all required materials regardless of Workbench proximity.
        /// </summary>
        public bool HasRequiredIngredients(CraftingRecipeSO recipe, InventorySystem inventory)
        {
            if (recipe == null || inventory == null) return false;
            if (recipe.ingredients == null || recipe.ingredients.Count == 0) return true;

            for (int i = 0; i < recipe.ingredients.Count; i++)
            {
                CraftingIngredient req = recipe.ingredients[i];
                if (req.item == null || req.requiredAmount <= 0) continue;
                if (inventory.GetItemCount(req.item) < req.requiredAmount) return false;
            }
            return true;
        }

        /// <summary>
        /// Evaluates a set of manually dragged/placed bench ingredients (Minecraft/Valheim style) and returns
        /// the first matching CraftingRecipeSO whose required items & quantities are satisfied by the bench slots.
        /// </summary>
        public CraftingRecipeSO FindMatchingRecipe(Dictionary<ItemDataSO, int> benchIngredients, bool isNearWorkbench, out bool blockedByWorkbench)
        {
            blockedByWorkbench = false;
            if (benchIngredients == null || benchIngredients.Count == 0 || _recipes == null) return null;

            // Count how many distinct non-empty item types are placed on the bench
            int placedTypes = 0;
            foreach (var kv in benchIngredients)
            {
                if (kv.Key != null && kv.Value > 0) placedTypes++;
            }
            if (placedTypes == 0) return null;

            for (int i = 0; i < _recipes.Count; i++)
            {
                CraftingRecipeSO r = _recipes[i];
                if (r == null || r.ingredients == null || r.ingredients.Count != placedTypes) continue;

                bool allMatch = true;
                for (int j = 0; j < r.ingredients.Count; j++)
                {
                    CraftingIngredient req = r.ingredients[j];
                    if (req.item == null || req.requiredAmount <= 0) { allMatch = false; break; }
                    if (!benchIngredients.TryGetValue(req.item, out int placedAmt) || placedAmt < req.requiredAmount)
                    {
                        allMatch = false;
                        break;
                    }
                }

                if (allMatch)
                {
                    if (r.requiresWorkbench && !isNearWorkbench)
                    {
                        blockedByWorkbench = true;
                        return r;
                    }
                    return r;
                }
            }

            return null;
        }

        /// <summary>
        /// Atomically deducts required ingredients and grants the crafted weapon upgrade, consumable, or placed Workbench.
        /// </summary>
        public bool TryCraft(CraftingRecipeSO recipe, InventorySystem inventory, PlayerHotbarController hotbar = null)
        {
            return TryCraft(recipe, inventory, hotbar, IsPlayerNearWorkbench());
        }

        /// <summary>
        /// Deterministic crafting execution with explicit Workbench proximity check.
        /// </summary>
        public bool TryCraft(CraftingRecipeSO recipe, InventorySystem inventory, PlayerHotbarController hotbar, bool isNearWorkbench)
        {
            if (!CanCraft(recipe, inventory, isNearWorkbench))
            {
                Debug.LogWarning($"[CraftingForge] Cannot craft '{(recipe != null ? recipe.displayName : "null")}' (missing ingredients or Workbench).");
                return false;
            }

            // 1. Deduct all required ingredients
            for (int i = 0; i < recipe.ingredients.Count; i++)
            {
                CraftingIngredient req = recipe.ingredients[i];
                if (req.item != null && req.requiredAmount > 0)
                {
                    inventory.RemoveItem(req.item, req.requiredAmount);
                }
            }

            // 2. Grant crafted equipment directly into the matching Modular Hand Socket Hotbar slot
            if (recipe.resultEquipment != null)
            {
                PlayerHotbarController targetHotbar = hotbar ?? FindAnyObjectByType<PlayerHotbarController>();
                if (targetHotbar != null)
                {
                    targetHotbar.AssignAndEquipCraftedEquipment(recipe.resultEquipment);
                }
            }

            // 3. Enter interactive Ghost Build Placement Mode when crafting a Workbench, Smelting Furnace, or Campfire
            if (recipe.spawnsWorkbenchOnCraft || recipe.spawnsFurnaceOnCraft || recipe.spawnsCampfireOnCraft)
            {
                BuildPlacementController.EnsureBootstrapped();
                if (BuildPlacementController.Instance != null)
                {
                    BuildStationKind kind = recipe.spawnsFurnaceOnCraft
                        ? BuildStationKind.Furnace
                        : (recipe.spawnsCampfireOnCraft ? BuildStationKind.Campfire : BuildStationKind.Workbench);
                    BuildPlacementController.Instance.BeginPlacement(
                        kind,
                        recipe.GetResultIcon(),
                        recipe,
                        inventory,
                        station => OnWorkbenchBuilt?.Invoke(station));
                }
                else
                {
                    GameObject player = GameObject.Find("Quene_Player") ?? GameObject.FindGameObjectWithTag("Player");
                    Vector3 spawnPos = player != null ? player.transform.position + new Vector3(0f, 0f, 2.2f) : transform.position;
                    if (recipe.spawnsFurnaceOnCraft) FurnaceStation.SpawnFurnaceAt(spawnPos);
                    else if (recipe.spawnsCampfireOnCraft) FindTheLover.Environment.CampfireSanctuary.SpawnCampfireAt(spawnPos);
                    else OnWorkbenchBuilt?.Invoke(WorkbenchStation.SpawnWorkbenchAt(spawnPos, recipe.GetResultIcon()));
                }
            }
            // 4. Grant crafted inventory item (e.g., Healing Berries / Hearty Stew)
            else if (recipe.resultItem != null && recipe.resultItemQuantity > 0)
            {
                inventory.AddItem(recipe.resultItem, recipe.resultItemQuantity);
            }

            // 5. Sync with GameDataManager & play forge sound
            if (_anvilCraftSFX != null)
            {
                AudioSource.PlayClipAtPoint(_anvilCraftSFX, transform.position);
            }

            if (GameDataManager.Instance != null)
            {
                GameDataManager.Instance.CaptureSnapshotFromWorld();
            }

            Debug.Log($"<color=#FFD700>[CraftingForge]</color> Crafted [{recipe.tier}] {recipe.displayName}!");
            OnItemCrafted?.Invoke(recipe);
            return true;
        }
    }
}
