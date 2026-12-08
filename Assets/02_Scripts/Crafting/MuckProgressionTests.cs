#if UNITY_EDITOR || UNITY_INCLUDE_TESTS
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using FindTheLover.Crafting;
using FindTheLover.Crafting.Data;
using FindTheLover.Equipment.Data;
using FindTheLover.Items;
using FindTheLover.Player;

namespace FindTheLover.Tests.Crafting
{
    /// <summary>
    /// Co-located Automated Unit Test Suite validating Stage 2 Muck-like progression:
    /// bare-handed New Survival reset, ground foraging pickup, Hand-Craft vs Workbench gating,
    /// multi-food heal priority, and Workbench spatial proximity.
    /// </summary>
    [TestFixture]
    public class MuckProgressionTests
    {
        private GameObject _playerObj;
        private GameObject _forgeObj;
        private InventorySystem _inventory;
        private PlayerHotbarController _hotbar;
        private CraftingForge _forge;

        private ItemDataSO _branch;
        private ItemDataSO _stone;
        private ItemDataSO _berries;
        private ItemDataSO _mushroom;
        private ItemDataSO _stew;
        private EquipmentItemDataSO _woodAxe;
        private EquipmentItemDataSO _stoneSword;
        private CraftingRecipeSO _handRecipe;
        private CraftingRecipeSO _workbenchRecipe;

        [SetUp]
        public void SetUp()
        {
            WorkbenchStation.ActiveStations.Clear();

            _playerObj = new GameObject("Test_MuckPlayer");
            _inventory = _playerObj.AddComponent<InventorySystem>();
            _hotbar = _playerObj.AddComponent<PlayerHotbarController>();

            _forgeObj = new GameObject("Test_MuckForge");
            _forge = _forgeObj.AddComponent<CraftingForge>();

            _branch = ScriptableObject.CreateInstance<ItemDataSO>();
            _branch.itemId = "branch";
            _branch.itemName = "Branch";

            _stone = ScriptableObject.CreateInstance<ItemDataSO>();
            _stone.itemId = "stone_rock";
            _stone.itemName = "Stone";

            _berries = ScriptableObject.CreateInstance<ItemDataSO>();
            _berries.itemId = "red_berries";
            _berries.itemName = "Red Berries";

            _mushroom = ScriptableObject.CreateInstance<ItemDataSO>();
            _mushroom.itemId = "wild_mushroom";
            _mushroom.itemName = "Wild Mushroom";

            _stew = ScriptableObject.CreateInstance<ItemDataSO>();
            _stew.itemId = "hearty_stew";
            _stew.itemName = "Hearty Stew";

            _woodAxe = ScriptableObject.CreateInstance<EquipmentItemDataSO>();
            _woodAxe.itemId = "axe_wood";
            _woodAxe.equipmentType = EquipmentType.Axe;
            _woodAxe.materialTier = WeaponMaterialTier.Wood;

            _stoneSword = ScriptableObject.CreateInstance<EquipmentItemDataSO>();
            _stoneSword.itemId = "sword_stone";
            _stoneSword.equipmentType = EquipmentType.Sword;
            _stoneSword.materialTier = WeaponMaterialTier.Stone;

            _handRecipe = ScriptableObject.CreateInstance<CraftingRecipeSO>();
            _handRecipe.recipeId = "recipe_wood_axe";
            _handRecipe.requiresWorkbench = false;
            _handRecipe.resultEquipment = _woodAxe;
            _handRecipe.ingredients = new List<CraftingIngredient>
            {
                new CraftingIngredient { item = _branch, requiredAmount = 3 },
                new CraftingIngredient { item = _stone, requiredAmount = 2 }
            };

            _workbenchRecipe = ScriptableObject.CreateInstance<CraftingRecipeSO>();
            _workbenchRecipe.recipeId = "recipe_stone_sword";
            _workbenchRecipe.requiresWorkbench = true;
            _workbenchRecipe.resultEquipment = _stoneSword;
            _workbenchRecipe.ingredients = new List<CraftingIngredient>
            {
                new CraftingIngredient { item = _stone, requiredAmount = 4 }
            };
        }

        [TearDown]
        public void TearDown()
        {
            WorkbenchStation.ActiveStations.Clear();
            Object.DestroyImmediate(_playerObj);
            Object.DestroyImmediate(_forgeObj);
            Object.DestroyImmediate(_branch);
            Object.DestroyImmediate(_stone);
            Object.DestroyImmediate(_berries);
            Object.DestroyImmediate(_mushroom);
            Object.DestroyImmediate(_stew);
            Object.DestroyImmediate(_woodAxe);
            Object.DestroyImmediate(_stoneSword);
            Object.DestroyImmediate(_handRecipe);
            Object.DestroyImmediate(_workbenchRecipe);
        }

        [Test]
        public void ClearAllEquipmentSlotsForNewSurvival_EmptiesAllFourSlots()
        {
            _hotbar.AssignAndEquipCraftedEquipment(_woodAxe);
            Assert.IsNotNull(_hotbar.GetEquipmentInSlot(1));

            _hotbar.ClearAllEquipmentSlotsForNewSurvival();

            for (int i = 0; i < 4; i++)
            {
                Assert.IsNull(_hotbar.GetEquipmentInSlot(i), $"Slot {i} must be null on bare-handed New Survival start.");
            }
        }

        [Test]
        public void CanCraft_HandRecipeAllowedWithoutWorkbench_WorkbenchRecipeBlocked()
        {
            _inventory.AddItem(_branch, 3);
            _inventory.AddItem(_stone, 6);

            Assert.IsTrue(_forge.CanCraft(_handRecipe, _inventory, isNearWorkbench: false));
            Assert.IsFalse(_forge.CanCraft(_workbenchRecipe, _inventory, isNearWorkbench: false),
                "Stone tier recipe must stay locked when player is not near a Workbench.");
            Assert.IsTrue(_forge.CanCraft(_workbenchRecipe, _inventory, isNearWorkbench: true),
                "Stone tier recipe must unlock when standing near a placed Workbench.");
        }

        [Test]
        public void TryCraft_HandCraftedWoodAxeEquipsSlot1AndDeductsIngredients()
        {
            _inventory.AddItem(_branch, 4);
            _inventory.AddItem(_stone, 2);

            bool crafted = _forge.TryCraft(_handRecipe, _inventory, _hotbar, isNearWorkbench: false);

            Assert.IsTrue(crafted);
            Assert.AreEqual(1, _inventory.GetItemCount(_branch));
            Assert.AreEqual(0, _inventory.GetItemCount(_stone));
            Assert.AreEqual(_woodAxe, _hotbar.GetEquipmentInSlot(1));
        }

        [Test]
        public void TryGetBestHealFood_PrioritizesHeartyStewOverBerriesAndMushrooms()
        {
            _inventory.AddItem(_mushroom, 2);
            _inventory.AddItem(_berries, 3);
            _inventory.AddItem(_stew, 1);

            bool found = _hotbar.TryGetBestHealFood(out ItemDataSO best, out float heal, out int total);

            Assert.IsTrue(found);
            Assert.AreEqual(_stew, best);
            Assert.AreEqual(65f, heal, 0.01f);
            Assert.AreEqual(6, total);
        }

        [Test]
        public void ForageableGroundPickup_TryCollectAddsToInventoryOnce()
        {
            GameObject pickupObj = new GameObject("Test_ForageBranch");
            ForageableGroundPickup pickup = pickupObj.AddComponent<ForageableGroundPickup>();
            pickup.Initialize(_branch, 2);

            bool first = pickup.TryCollect(_inventory);
            bool second = pickup.TryCollect(_inventory);

            Assert.IsTrue(first);
            Assert.IsFalse(second, "Second collect on same pickup must fail to prevent item duplication.");
            Assert.AreEqual(2, _inventory.GetItemCount(_branch));

            if (pickupObj != null) Object.DestroyImmediate(pickupObj);
        }

        [Test]
        public void FindMatchingRecipe_DragAndDropBenchMatchesHandAndWorkbenchRecipesAccurately()
        {
            _forge.SetRecipes(new List<CraftingRecipeSO> { _handRecipe, _workbenchRecipe });

            var bench = new Dictionary<ItemDataSO, int>
            {
                { _branch, 3 },
                { _stone, 2 }
            };

            CraftingRecipeSO handMatch = _forge.FindMatchingRecipe(bench, isNearWorkbench: false, out bool blockedHand);
            Assert.AreEqual(_handRecipe, handMatch);
            Assert.IsFalse(blockedHand);

            var stoneBench = new Dictionary<ItemDataSO, int> { { _stone, 4 } };
            CraftingRecipeSO wbLocked = _forge.FindMatchingRecipe(stoneBench, isNearWorkbench: false, out bool blockedWb);
            Assert.AreEqual(_workbenchRecipe, wbLocked);
            Assert.IsTrue(blockedWb, "Workbench recipe must report blockedByWorkbench=true when away from a Workbench.");

            CraftingRecipeSO wbUnlocked = _forge.FindMatchingRecipe(stoneBench, isNearWorkbench: true, out bool blockedWb2);
            Assert.AreEqual(_workbenchRecipe, wbUnlocked);
            Assert.IsFalse(blockedWb2);
        }
    }
}
#endif
