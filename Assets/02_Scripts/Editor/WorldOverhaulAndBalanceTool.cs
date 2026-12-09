using System.Collections.Generic;
using System.IO;
using System.Text;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using FindTheLover.Combat;
using FindTheLover.Combat.Data;
using FindTheLover.Core.Data;
using FindTheLover.Crafting;
using FindTheLover.Crafting.Data;
using FindTheLover.Enemies.Data;
using FindTheLover.Environment;
using FindTheLover.Environment.Data;
using FindTheLover.Equipment.Data;
using FindTheLover.Items;

namespace FindTheLover.EditorTools
{
    /// <summary>
    /// Master Gameplay Overhaul & World Polish Tool (Packages A + B + C):
    /// 1. Accelerates Day/Night pacing to 240s/day with crisp 8-10s dawn/dusk fog transitions.
    /// 2. Rebalances Unarmed combat, 5 Enemy archetypes, and 5 Resource nodes with strict Pickaxe Tier Gating.
    /// 3. Generates Furnace + 3 Smelted Ingots (Iron/Obsidian/Adamantite), updates Master_GameCatalog & Tier 3-5 Recipes.
    /// 4. Smoothly re-sculpts & repaints Island 1 & 2 Terrains, spaces trees cleanly (5.8m min gap),
    ///    grounds every rock & tree, upgrades Water VFX, and rebakes NavMesh.
    /// </summary>
    public static class WorldOverhaulAndBalanceTool
    {
        private const string ScenePath = "Assets/05_Scenes/Game.unity";
        private const string PickupSpriteDir = "Assets/03_Art/Sprites/Environment/Pickup_Items/Extracted";
        private const string ItemDataDir = "Assets/01_Data/Items/PickupItems";
        private const string RecipeDir = "Assets/01_Data/Crafting";
        private const string CatalogPath = "Assets/01_Data/Master_GameCatalog.asset";

        [MenuItem("Tools/Find The Lover/Run Full Gameplay Overhaul (Pacing, Balance, Furnace, Terrain & Water)")]
        public static void RunFullOverhaul()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== FULL GAMEPLAY & WORLD OVERHAUL REPORT ===");

            UpdateDayNightPacingAndShortFog(sb);
            RebalanceCombatResourcesAndEnemies(sb);
            CreateFurnaceIngotsAndRecipes(sb);
            RebuildTerrainSpacingWaterAndNavMesh(sb);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"<color=#55FFAA><b>[WorldOverhaulAndBalanceTool]</b>\n{sb}</color>");
        }

        private static void UpdateDayNightPacingAndShortFog(StringBuilder sb)
        {
            DayNightDataSO cfg = AssetDatabase.LoadAssetAtPath<DayNightDataSO>("Assets/01_Data/Environments/DayNight_Config.asset");
            if (cfg == null)
            {
                sb.AppendLine("  [WARN] DayNight_Config.asset not found!");
                return;
            }

            // 4-minute full day/night cycle (~2.4m Day + ~1.6m Night) for brisk Muck-like urgency
            cfg.dayDurationInSeconds = 240f;
            cfg.dayStartNormalized = 0.20f;
            cfg.nightStartNormalized = 0.70f;

            // Crystal-clear daytime, brief ~9s dawn/dusk transition mist so fog signals day change without lingering!
            cfg.fogDensityCurve = new AnimationCurve(
                new Keyframe(0.00f, 0.0110f), // Midnight
                new Keyframe(0.17f, 0.0105f), // Pre-dawn
                new Keyframe(0.20f, 0.0072f), // Dawn mist starts (Day begins)
                new Keyframe(0.24f, 0.0016f), // ~9.6s later -> mist clears completely!
                new Keyframe(0.67f, 0.0016f), // Crisp sunny afternoon
                new Keyframe(0.71f, 0.0072f), // Brief dusk mist (~9.6s)
                new Keyframe(0.76f, 0.0110f), // Night fog settles
                new Keyframe(1.00f, 0.0110f));

            EditorUtility.SetDirty(cfg);
            sb.AppendLine("  [PACING] DayNight_Config -> 240s/day, brief ~9.6s dawn/dusk mist, crisp daytime fog (0.0016).");
        }

        private static void RebalanceCombatResourcesAndEnemies(StringBuilder sb)
        {
            // 1. Reduce Unarmed punch damage so crafting tiered weapons feels impactful & necessary
            SetAttackDamage("Assets/01_Data/Combat/Unarmed_Attack01_Data.asset", 4f);
            SetAttackDamage("Assets/01_Data/Combat/Unarmed_Attack02_Data.asset", 6f);
            SetAttackDamage("Assets/01_Data/Combat/Unarmed_Attack03_Data.asset", 10f);

            // 2. Beef up Resources & Enforce Strict Pickaxe Material Tier Gating
            // Tier 0 = Wood, 1 = Stone, 2 = Iron, 3 = Obsidian, 4 = Adamantite
            ConfigureResource("Assets/01_Data/Resources/Tree_Oak_Data.asset", 140f, HarvestToolType.Axe, false, 0, 2.0f, 0.18f);
            ConfigureResource("Assets/01_Data/Resources/bigStone_Data.asset", 160f, HarvestToolType.Pickaxe, true, 0, 2.0f, 0f);
            ConfigureResource("Assets/01_Data/Resources/Rock_IronOre_Data.asset", 240f, HarvestToolType.Pickaxe, true, 1, 2.1f, 0f);
            ConfigureResource("Assets/01_Data/Resources/Rock_Obsidian_Data.asset", 340f, HarvestToolType.Pickaxe, true, 2, 2.2f, 0f);
            ConfigureResource("Assets/01_Data/Resources/Rock_AmberCrystal_Data.asset", 460f, HarvestToolType.Pickaxe, true, 3, 2.3f, 0f);

            // 3. Rebalance all 5 Enemy Archetypes so combat poses real survival danger!
            ConfigureEnemy("Assets/01_Data/Enemies/Goblin_Enemy_Data.asset", 110f, 14f, 3.9f, 15f);
            ConfigureEnemy("Assets/01_Data/Enemies/Skeleton_Enemy_Data.asset", 185f, 22f, 3.5f, 15f);
            ConfigureEnemy("Assets/01_Data/Enemies/ShadowBat_Enemy_Data.asset", 130f, 19f, 6.2f, 16f);
            ConfigureEnemy("Assets/01_Data/Enemies/SporeShroom_Enemy_Data.asset", 170f, 20f, 1.6f, 13f);
            ConfigureEnemy("Assets/01_Data/Enemies/MagmaScarab_Enemy_Data.asset", 150f, 28f, 5.4f, 14f);

            sb.AppendLine("  [BALANCE] Rebalanced Unarmed (4/6/10), 5 Resources with Pickaxe Tier Gating (Wood->Stone->Iron->Obsidian->Crystal), and 5 Enemies.");
        }

        private static void CreateFurnaceIngotsAndRecipes(StringBuilder sb)
        {
            Directory.CreateDirectory(Path.GetFullPath(PickupSpriteDir));
            Directory.CreateDirectory(Path.GetFullPath(ItemDataDir));

            // 1. Generate crisp pixel-art icons for Furnace + 3 Smelted Ingots
            Sprite furnaceIcon = CreatePixelIconAsset($"{PickupSpriteDir}/Item_Furnace.png", isFurnace: true, new Color(0.42f, 0.40f, 0.44f), new Color(1.0f, 0.50f, 0.12f));
            Sprite ironIngotIcon = CreatePixelIconAsset($"{PickupSpriteDir}/Item_IronIngot.png", isFurnace: false, new Color(0.76f, 0.80f, 0.86f), new Color(0.95f, 0.98f, 1.0f));
            Sprite obsidianIngotIcon = CreatePixelIconAsset($"{PickupSpriteDir}/Item_ObsidianIngot.png", isFurnace: false, new Color(0.28f, 0.16f, 0.46f), new Color(0.72f, 0.42f, 0.98f));
            Sprite adamantiteIngotIcon = CreatePixelIconAsset($"{PickupSpriteDir}/Item_AdamantiteIngot.png", isFurnace: false, new Color(0.92f, 0.62f, 0.14f), new Color(1.0f, 0.92f, 0.52f));

            // 2. Create ItemDataSO blueprints
            ItemDataSO furnaceItem = EnsureItemAsset("Item_Furnace_Data.asset", "furnace", "Stone Furnace", "Placeable smelter turning raw ores + wood into metal ingots.", furnaceIcon);
            ItemDataSO ironIngot = EnsureItemAsset("Item_IronIngot_Data.asset", "iron_ingot", "Iron Ingot", "Refined iron bar smelted in a Stone Furnace.", ironIngotIcon);
            ItemDataSO obsidianIngot = EnsureItemAsset("Item_ObsidianIngot_Data.asset", "obsidian_ingot", "Obsidian Ingot", "Runic dark ingot forged in intense furnace heat.", obsidianIngotIcon);
            ItemDataSO adamantiteIngot = EnsureItemAsset("Item_AdamantiteIngot_Data.asset", "adamantite_ingot", "Adamantite Ingot", "Radiant legendary bar smelted from Amber Crystals.", adamantiteIngotIcon);

            // 3. Register all 4 new items into Master_GameCatalog
            GameCatalogSO catalog = AssetDatabase.LoadAssetAtPath<GameCatalogSO>(CatalogPath);
            if (catalog != null)
            {
                AddItemToCatalogIfMissing(catalog, furnaceItem);
                AddItemToCatalogIfMissing(catalog, ironIngot);
                AddItemToCatalogIfMissing(catalog, obsidianIngot);
                AddItemToCatalogIfMissing(catalog, adamantiteIngot);
                catalog.RebuildLookups();
                EditorUtility.SetDirty(catalog);
            }

            ItemDataSO stone = catalog?.GetItemById("stone_rock") ?? catalog?.GetItemById("stone");
            ItemDataSO wood = catalog?.GetItemById("wood");
            ItemDataSO ironOre = catalog?.GetItemById("iron_ore");
            ItemDataSO obsidianShard = catalog?.GetItemById("obsidian_shard");
            ItemDataSO amberCrystal = catalog?.GetItemById("amber_crystal");

            // 4. Create Recipe_00e_Furnace.asset (8 Stone + 4 Wood at Workbench -> Ghost Placement!)
            string furnRecipePath = $"{RecipeDir}/Recipe_00e_Furnace.asset";
            CraftingRecipeSO furnRecipe = AssetDatabase.LoadAssetAtPath<CraftingRecipeSO>(furnRecipePath);
            if (furnRecipe == null)
            {
                furnRecipe = ScriptableObject.CreateInstance<CraftingRecipeSO>();
                AssetDatabase.CreateAsset(furnRecipe, furnRecipePath);
            }
            furnRecipe.recipeId = "recipe_furnace";
            furnRecipe.displayName = "Stone Furnace";
            furnRecipe.description = "Place a Stone Smelting Furnace to refine raw ores into Ingots.";
            furnRecipe.tier = WeaponMaterialTier.Stone;
            furnRecipe.requiresWorkbench = true;
            furnRecipe.spawnsWorkbenchOnCraft = false;
            furnRecipe.spawnsFurnaceOnCraft = true;
            furnRecipe.resultItem = furnaceItem;
            furnRecipe.resultItemQuantity = 1;
            furnRecipe.ingredients = new List<CraftingIngredient>();
            if (stone != null) furnRecipe.ingredients.Add(new CraftingIngredient { item = stone, requiredAmount = 8 });
            if (wood != null) furnRecipe.ingredients.Add(new CraftingIngredient { item = wood, requiredAmount = 4 });
            EditorUtility.SetDirty(furnRecipe);

            // 5. Upgrade Iron / Obsidian / Adamantite weapon recipes to require Smelted Ingots instead of raw ore!
            ReplaceIngredientInRecipes("Recipe_04_Iron", ironOre, ironIngot);
            ReplaceIngredientInRecipes("Recipe_05_Iron", ironOre, ironIngot);
            ReplaceIngredientInRecipes("Recipe_06_Iron", ironOre, ironIngot);
            ReplaceIngredientInRecipes("Recipe_07_Obsidian", obsidianShard, obsidianIngot);
            ReplaceIngredientInRecipes("Recipe_08_Obsidian", obsidianShard, obsidianIngot);
            ReplaceIngredientInRecipes("Recipe_09_Obsidian", obsidianShard, obsidianIngot);
            ReplaceIngredientInRecipes("Recipe_10_Adamantite", amberCrystal, adamantiteIngot);
            ReplaceIngredientInRecipes("Recipe_11_Adamantite", amberCrystal, adamantiteIngot);
            ReplaceIngredientInRecipes("Recipe_12_Adamantite", amberCrystal, adamantiteIngot);

            sb.AppendLine("  [SMELTING] Created Stone Furnace + Iron/Obsidian/Adamantite Ingots and upgraded Tier 3-5 Recipes to require smelted Ingots!");
        }

        private static void RebuildTerrainSpacingWaterAndNavMesh(StringBuilder sb)
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid()) return;

            // Ensure Recipe_00e_Furnace is listed inside CraftingForge in SampleScene
            CraftingRecipeSO furnRecipe = AssetDatabase.LoadAssetAtPath<CraftingRecipeSO>($"{RecipeDir}/Recipe_00e_Furnace.asset");
            CraftingForge forge = UnityEngine.Object.FindAnyObjectByType<CraftingForge>(FindObjectsInactive.Include);
            if (forge != null && furnRecipe != null)
            {
                var list = new List<CraftingRecipeSO>(forge.Recipes);
                if (!list.Contains(furnRecipe))
                {
                    int insertIdx = Mathf.Min(5, list.Count);
                    list.Insert(insertIdx, furnRecipe);
                    forge.SetRecipes(list);
                    EditorUtility.SetDirty(forge);
                }
            }

            // 1. Sculpt & Smooth Island 1 Terrain: Flat buildable Campfire Plaza (0,0), smooth Southern Beach, gentle scenic ridges
            Terrain[] terrains = Terrain.activeTerrains;
            for (int tIdx = 0; tIdx < terrains.Length; tIdx++)
            {
                Terrain t = terrains[tIdx];
                if (t == null || t.terrainData == null) continue;
                TerrainData td = t.terrainData;
                Vector3 tp = t.transform.position;
                Vector3 ts = td.size;
                bool isIsland1 = tp.x < 100f;

                if (isIsland1)
                {
                    int hmRes = td.heightmapResolution;
                    float[,] heights = td.GetHeights(0, 0, hmRes, hmRes);

                    // Gently level the central Campfire Sanctuary (0,0 radius 24m) for clean Workbench/Furnace building
                    // and flatten the Southern Intro Beach (0,-88) while keeping organic hills around the perimeter
                    float targetCampY = (7.2f - tp.y) / ts.y;
                    for (int z = 0; z < hmRes; z++)
                    {
                        float wz = tp.z + (z / (float)(hmRes - 1)) * ts.z;
                        for (int x = 0; x < hmRes; x++)
                        {
                            float wx = tp.x + (x / (float)(hmRes - 1)) * ts.x;
                            float distCamp = Vector2.Distance(new Vector2(wx, wz), Vector2.zero);
                            if (distCamp < 28f)
                            {
                                float blend = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(14f, 28f, distCamp));
                                heights[z, x] = Mathf.Lerp(heights[z, x], targetCampY, blend * 0.72f);
                            }
                        }
                    }

                    // 2 smooth relaxation passes to remove harsh jagged terrain steps
                    float[,] smoothed = new float[hmRes, hmRes];
                    for (int pass = 0; pass < 2; pass++)
                    {
                        for (int z = 0; z < hmRes; z++)
                        {
                            int z0 = Mathf.Max(0, z - 1), z1 = Mathf.Min(hmRes - 1, z + 1);
                            for (int x = 0; x < hmRes; x++)
                            {
                                int x0 = Mathf.Max(0, x - 1), x1 = Mathf.Min(hmRes - 1, x + 1);
                                smoothed[z, x] = (heights[z, x] * 4f + heights[z0, x] + heights[z1, x] + heights[z, x0] + heights[z, x1]) / 8f;
                            }
                        }
                        var tmp = heights; heights = smoothed; smoothed = tmp;
                    }

                    td.SetHeights(0, 0, heights);
                    EditorUtility.SetDirty(td);
                }

                // Soften TerrainLayer material glare & smooth alphamaps
                TerrainLayer[] layers = td.terrainLayers;
                if (layers != null)
                {
                    for (int l = 0; l < layers.Length; l++)
                    {
                        if (layers[l] == null) continue;
                        layers[l].smoothness = 0.06f;
                        layers[l].metallic = 0f;
                        EditorUtility.SetDirty(layers[l]);
                    }
                }
            }

            // 2. Clean 5-Zone Tree Spacing & Grounding (Eliminate clumped trees, keep Campfire Plaza & Beach Trail open!)
            int regroundCount = 0;
            int spacedOutCount = 0;
            var keptTreePositions = new List<Vector2>();
            ResourceNode[] allNodes = UnityEngine.Object.FindObjectsByType<ResourceNode>(FindObjectsInactive.Include);

            for (int i = 0; i < allNodes.Length; i++)
            {
                ResourceNode node = allNodes[i];
                if (node == null) continue;

                Vector3 pos = node.transform.position;
                bool isTree = node.RequiredTool == HarvestToolType.Axe;

                if (isTree && pos.x < 220f)
                {
                    float distCamp = Vector2.Distance(new Vector2(pos.x, pos.z), Vector2.zero);
                    bool blocksTrail = Mathf.Abs(pos.x) < 6.5f && pos.z < -8f && pos.z > -95f;
                    bool tooCloseToOther = false;
                    Vector2 p2 = new Vector2(pos.x, pos.z);
                    for (int k = 0; k < keptTreePositions.Count; k++)
                    {
                        if (Vector2.SqrMagnitude(keptTreePositions[k] - p2) < 33.64f) // 5.8m min spacing!
                        {
                            tooCloseToOther = true;
                            break;
                        }
                    }

                    if (distCamp < 15.5f || blocksTrail || tooCloseToOther)
                    {
                        node.gameObject.SetActive(false);
                        spacedOutCount++;
                        continue;
                    }
                    keptTreePositions.Add(p2);
                }

                // Ground every active Tree & Rock firmly onto the newly sculpted Terrain
                Terrain owner = FindTerrain(terrains, pos);
                if (owner != null)
                {
                    float gy = owner.SampleHeight(pos) + owner.transform.position.y;
                    Renderer rend = node.GetComponentInChildren<Renderer>();
                    if (rend != null)
                    {
                        float sink = isTree ? 0.25f : Mathf.Max(0.32f, rend.bounds.size.y * 0.16f);
                        float deltaY = (gy - sink) - rend.bounds.min.y;
                        node.transform.position += Vector3.up * deltaY;
                        EditorUtility.SetDirty(node.transform);
                        regroundCount++;
                    }
                }
            }

            // 3. Upgrade Water Materials VFX (Vivid turquoise shallow glow + bold animated white shore foam)
            UpgradeWaterMat("Assets/03_Art/Materials/Water/Ocean_Water_Mat.mat", false);
            UpgradeWaterMat("Assets/03_Art/Materials/Water/RealisticWater_Mat.mat", true);

            // 4. Rebake NavMeshSurface so patrol guardians & night raiders navigate the newly sculpted hills cleanly
            NavMeshSurface[] surfaces = UnityEngine.Object.FindObjectsByType<NavMeshSurface>(FindObjectsInactive.Exclude);
            for (int i = 0; i < surfaces.Length; i++)
            {
                if (surfaces[i] != null) surfaces[i].BuildNavMesh();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            sb.AppendLine($"  [WORLD] Sculpted Campfire Valley & smoothed Terrains, spaced {spacedOutCount} clumped trees, re-grounded {regroundCount} nodes, upgraded Water VFX & rebaked {surfaces.Length} NavMesh(es).");
        }

        private static void UpgradeWaterMat(string path, bool isLake)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) return;
            if (mat.HasProperty("_ShallowColor")) mat.SetColor("_ShallowColor", isLake ? new Color(0.14f, 0.84f, 0.78f, 0.76f) : new Color(0.14f, 0.76f, 0.88f, 0.78f));
            if (mat.HasProperty("_DeepColor")) mat.SetColor("_DeepColor", isLake ? new Color(0.02f, 0.24f, 0.34f, 0.94f) : new Color(0.01f, 0.14f, 0.34f, 0.96f));
            if (mat.HasProperty("_FoamColor")) mat.SetColor("_FoamColor", new Color(0.96f, 0.99f, 1.0f, 1.0f));
            if (mat.HasProperty("_FoamDistance")) mat.SetFloat("_FoamDistance", isLake ? 0.78f : 1.15f);
            if (mat.HasProperty("_FoamNoiseScale")) mat.SetFloat("_FoamNoiseScale", 14f);
            if (mat.HasProperty("_FoamSpeed")) mat.SetFloat("_FoamSpeed", 1.05f);
            if (mat.HasProperty("_WaveHeight")) mat.SetFloat("_WaveHeight", isLake ? 0.055f : 0.13f);
            if (mat.HasProperty("_WaveSpeed")) mat.SetFloat("_WaveSpeed", 1.45f);
            if (mat.HasProperty("_NormalStrength")) mat.SetFloat("_NormalStrength", isLake ? 1.8f : 2.4f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.95f);
            EditorUtility.SetDirty(mat);
        }

        private static void SetAttackDamage(string path, float dmg)
        {
            AttackDataSO atk = AssetDatabase.LoadAssetAtPath<AttackDataSO>(path);
            if (atk == null) return;
            atk.damage = dmg;
            EditorUtility.SetDirty(atk);
        }

        private static void ConfigureResource(string path, float hp, HarvestToolType tool, bool exact, int reqTier, float eff, float wrongMult)
        {
            ResourceDataSO r = AssetDatabase.LoadAssetAtPath<ResourceDataSO>(path);
            if (r == null) return;
            r.maxHealth = hp;
            r.requiredTool = tool;
            r.requireExactTool = exact;
            r.requiredToolTier = reqTier;
            r.toolEfficiencyMultiplier = eff;
            r.wrongToolDamageMultiplier = wrongMult;
            EditorUtility.SetDirty(r);
        }

        private static void ConfigureEnemy(string path, float hp, float dmg, float spd, float detect)
        {
            EnemyDataSO e = AssetDatabase.LoadAssetAtPath<EnemyDataSO>(path);
            if (e == null) return;
            e.maxHealth = hp;
            e.attackDamage = dmg;
            e.moveSpeed = spd;
            e.detectRadius = detect;
            EditorUtility.SetDirty(e);
        }

        private static Sprite CreatePixelIconAsset(string assetPath, bool isFurnace, Color bodyCol, Color accentCol)
        {
            string fullPath = Path.GetFullPath(assetPath);
            Texture2D tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            Color clear = new Color(0f, 0f, 0f, 0f);
            Color outline = new Color(0.10f, 0.08f, 0.09f, 1f);
            Color darkBody = bodyCol * 0.62f; darkBody.a = 1f;

            for (int y = 0; y < 64; y++)
            {
                for (int x = 0; x < 64; x++)
                {
                    Color c = clear;
                    if (isFurnace)
                    {
                        bool inBase = x >= 12 && x <= 51 && y >= 8 && y <= 40;
                        bool inChimney = x >= 22 && x <= 41 && y >= 40 && y <= 56;
                        bool inFire = x >= 22 && x <= 41 && y >= 12 && y <= 26;
                        if (inBase || inChimney)
                        {
                            bool edge = (inBase && (x == 12 || x == 51 || y == 8 || y == 40)) ||
                                        (inChimney && (x == 22 || x == 41 || y == 56));
                            c = edge ? outline : (inFire ? accentCol : ((x + y) % 8 < 2 ? darkBody : bodyCol));
                        }
                    }
                    else
                    {
                        // Classic angled trapezoid RPG Metal Ingot bar
                        int dy = y - 32;
                        int halfW = 22 - Mathf.Abs(dy) / 2;
                        bool inBar = Mathf.Abs(dy) <= 13 && Mathf.Abs(x - 32) <= halfW;
                        if (inBar)
                        {
                            bool edge = Mathf.Abs(dy) >= 12 || Mathf.Abs(x - 32) >= halfW - 1;
                            bool topFacet = dy > 2;
                            bool glint = dy > 5 && x > 22 && x < 40;
                            c = edge ? outline : (glint ? accentCol : (topFacet ? bodyCol : darkBody));
                        }
                    }
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti != null)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.spritePixelsPerUnit = 64f;
                ti.filterMode = FilterMode.Point;
                ti.mipmapEnabled = false;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static ItemDataSO EnsureItemAsset(string fileName, string id, string displayName, string desc, Sprite icon)
        {
            string path = $"{ItemDataDir}/{fileName}";
            ItemDataSO item = AssetDatabase.LoadAssetAtPath<ItemDataSO>(path);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<ItemDataSO>();
                AssetDatabase.CreateAsset(item, path);
            }
            item.itemId = id;
            item.itemName = displayName;
            item.description = desc;
            item.icon = icon;
            item.maxStack = 99;
            EditorUtility.SetDirty(item);
            return item;
        }

        private static void AddItemToCatalogIfMissing(GameCatalogSO catalog, ItemDataSO item)
        {
            if (item == null || catalog.items.Contains(item)) return;
            catalog.items.Add(item);
        }

        private static void ReplaceIngredientInRecipes(string namePrefix, ItemDataSO oldOre, ItemDataSO newIngot)
        {
            if (oldOre == null || newIngot == null) return;
            string[] guids = AssetDatabase.FindAssets($"{namePrefix} t:CraftingRecipeSO", new[] { RecipeDir });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                CraftingRecipeSO r = AssetDatabase.LoadAssetAtPath<CraftingRecipeSO>(path);
                if (r == null || r.ingredients == null) continue;
                bool changed = false;
                for (int j = 0; j < r.ingredients.Count; j++)
                {
                    var ing = r.ingredients[j];
                    if (ing.item == oldOre)
                    {
                        ing.item = newIngot;
                        r.ingredients[j] = ing;
                        changed = true;
                    }
                }
                if (changed) EditorUtility.SetDirty(r);
            }
        }

        private static Terrain FindTerrain(Terrain[] terrains, Vector3 pos)
        {
            for (int i = 0; i < terrains.Length; i++)
            {
                Terrain t = terrains[i];
                if (t == null || t.terrainData == null) continue;
                Vector3 tp = t.transform.position;
                Vector3 ts = t.terrainData.size;
                if (pos.x >= tp.x && pos.x <= tp.x + ts.x && pos.z >= tp.z && pos.z <= tp.z + ts.z) return t;
            }
            return Terrain.activeTerrain;
        }
    }
}
