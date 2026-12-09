#if UNITY_EDITOR || UNITY_INCLUDE_TESTS
using NUnit.Framework;
using UnityEngine;
using FindTheLover.Combat;
using FindTheLover.Combat.Data;
using FindTheLover.Crafting;
using FindTheLover.Environment;
using FindTheLover.UI;

namespace FindTheLover.Core
{
    /// <summary>
    /// Co-Located QA Unit Tests validating the Gameplay Overhaul:
    /// Tiered Pickaxe Gating (Wood->Stone only; lower tier = 0 DMG), Manual Ghost Placement checks,
    /// Furnace Smelting recipe table, and Island Map UV projection.
    /// </summary>
    public class OverhaulProgressionTests
    {
        [Test]
        public void TC_OVR_01_TieredPickaxe_WoodMinesStoneOnly_DealsZeroToHigherOres()
        {
            ResourceDataSO stone = ScriptableObject.CreateInstance<ResourceDataSO>();
            stone.requiredTool = HarvestToolType.Pickaxe;
            stone.requireExactTool = true;
            stone.requiredToolTier = 0; // Wood Pickaxe (0)
            stone.toolEfficiencyMultiplier = 2.0f;

            ResourceDataSO ironOre = ScriptableObject.CreateInstance<ResourceDataSO>();
            ironOre.requiredTool = HarvestToolType.Pickaxe;
            ironOre.requireExactTool = true;
            ironOre.requiredToolTier = 1; // Stone Pickaxe (1)
            ironOre.toolEfficiencyMultiplier = 2.1f;

            ResourceDataSO obsidian = ScriptableObject.CreateInstance<ResourceDataSO>();
            obsidian.requiredTool = HarvestToolType.Pickaxe;
            obsidian.requireExactTool = true;
            obsidian.requiredToolTier = 2; // Iron Pickaxe (2)
            obsidian.toolEfficiencyMultiplier = 2.2f;

            try
            {
                // Wood Pickaxe (tier 0) mines Stone -> > 0 DMG
                Assert.Greater(ResourceNode.ComputeHarvestDamage(10f, HarvestToolType.Pickaxe, 0, stone), 0f);
                // Wood Pickaxe (tier 0) on Iron Ore (req tier 1) -> STRICTLY 0 DMG!
                Assert.AreEqual(0f, ResourceNode.ComputeHarvestDamage(10f, HarvestToolType.Pickaxe, 0, ironOre));
                // Stone Pickaxe (tier 1) mines Iron Ore -> > 0 DMG, but deals 0 DMG to Obsidian (req tier 2)!
                Assert.Greater(ResourceNode.ComputeHarvestDamage(10f, HarvestToolType.Pickaxe, 1, ironOre), 0f);
                Assert.AreEqual(0f, ResourceNode.ComputeHarvestDamage(10f, HarvestToolType.Pickaxe, 1, obsidian));
                // Iron Pickaxe (tier 2) mines Obsidian -> > 0 DMG
                Assert.Greater(ResourceNode.ComputeHarvestDamage(10f, HarvestToolType.Pickaxe, 2, obsidian), 0f);
            }
            finally
            {
                Object.DestroyImmediate(stone);
                Object.DestroyImmediate(ironOre);
                Object.DestroyImmediate(obsidian);
            }
        }

        [Test]
        public void TC_OVR_02_BuildPlacement_RejectsWaterObstaclesAndFarRange()
        {
            Vector3 player = Vector3.zero;
            // Valid dry spot 4m away
            Assert.IsTrue(BuildPlacementController.EvaluatePlacementSpot(player, new Vector3(4f, 7f, 0f), 7f, 5.65f, false));
            // Underwater spot -> rejected
            Assert.IsFalse(BuildPlacementController.EvaluatePlacementSpot(player, new Vector3(4f, 4.2f, 0f), 4.2f, 5.65f, false));
            // Blocked by tree/rock -> rejected
            Assert.IsFalse(BuildPlacementController.EvaluatePlacementSpot(player, new Vector3(4f, 7f, 0f), 7f, 5.65f, true));
            // Too far (> 14m) -> rejected
            Assert.IsFalse(BuildPlacementController.EvaluatePlacementSpot(player, new Vector3(25f, 7f, 0f), 7f, 5.65f, false));
        }

        [Test]
        public void TC_OVR_03_FurnaceSmeltRecipes_CoverAllThreeMetalTiers()
        {
            Assert.AreEqual(3, FurnaceStation.SmeltRecipes.Length);
            Assert.AreEqual("iron_ingot", FurnaceStation.SmeltRecipes[0].IngotItemId);
            Assert.AreEqual("obsidian_ingot", FurnaceStation.SmeltRecipes[1].IngotItemId);
            Assert.AreEqual("adamantite_ingot", FurnaceStation.SmeltRecipes[2].IngotItemId);
        }

        [Test]
        public void TC_OVR_04_IslandMapUV_ProjectsIsland1AndIsland2WithinUnitSquare()
        {
            Vector2 campfireUv = IslandMapUI.WorldToMapUV(Vector3.zero);
            Vector2 soulFlameUv = IslandMapUI.WorldToMapUV(new Vector3(435f, 0f, -68f));

            Assert.Greater(campfireUv.x, 0.1f);
            Assert.Less(campfireUv.x, 0.4f);
            Assert.Greater(soulFlameUv.x, campfireUv.x);
            Assert.LessOrEqual(soulFlameUv.x, 1.0f);
        }

        [Test]
        public void TC_OVR_05_EightDirAttacks_NeverFlipSpriteOnLeftOrRight()
        {
            int atk1 = Animator.StringToHash("Attack01_Blend");
            int atk2 = Animator.StringToHash("Attack02_Blend");
            int atk3 = Animator.StringToHash("Attack03_Blend");

            Assert.IsFalse(FindTherLover.Player.PlayerEquipment.ShouldFlipSpriteForState(atk1, FindTherLover.Player.PlayerEquipment.FacingDirection2D.Left));
            Assert.IsFalse(FindTherLover.Player.PlayerEquipment.ShouldFlipSpriteForState(atk2, FindTherLover.Player.PlayerEquipment.FacingDirection2D.Left));
            Assert.IsFalse(FindTherLover.Player.PlayerEquipment.ShouldFlipSpriteForState(atk3, FindTherLover.Player.PlayerEquipment.FacingDirection2D.Left));
            Assert.IsFalse(FindTherLover.Player.PlayerEquipment.ShouldFlipSpriteForState(atk1, FindTherLover.Player.PlayerEquipment.FacingDirection2D.Right));
        }

        [Test]
        public void TC_OVR_06_Campfire_MaxOneActiveAndConsumedAfterSingleRevive()
        {
            CampfireSanctuary.ClearAllRuntimeCampfires();
            Assert.IsFalse(CampfireSanctuary.HasActiveCampfire);

            // Spawn 1st Campfire -> succeeds
            CampfireSanctuary first = CampfireSanctuary.SpawnCampfireAt(new Vector3(5f, 7f, 5f));
            Assert.IsNotNull(first);
            Assert.IsTrue(CampfireSanctuary.HasActiveCampfire);

            // Attempt to spawn 2nd Campfire while 1st is active -> blocked (Max 1!)
            CampfireSanctuary second = CampfireSanctuary.SpawnCampfireAt(new Vector3(12f, 7f, 5f));
            Assert.IsNull(second);

            // Single-use revive consumes & extinguishes the Campfire!
            Assert.IsTrue(CampfireSanctuary.ConsumeActiveCampfireOnRevive());
            Assert.IsFalse(CampfireSanctuary.HasActiveCampfire);

            // Now player can place a new Campfire again
            CampfireSanctuary fresh = CampfireSanctuary.SpawnCampfireAt(new Vector3(10f, 7f, 10f));
            Assert.IsNotNull(fresh);
            CampfireSanctuary.ClearAllRuntimeCampfires();
        }
    }
}
#endif
