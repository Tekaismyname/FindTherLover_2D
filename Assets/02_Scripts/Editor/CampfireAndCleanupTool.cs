using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using FindTheLover.Combat;
using FindTheLover.Core.Data;
using FindTheLover.Crafting;
using FindTheLover.Crafting.Data;
using FindTheLover.Environment;
using FindTheLover.Environment.Hazards;
using FindTheLover.Environment.Puzzles;
using FindTheLover.Equipment.Data;
using FindTheLover.Items;

namespace FindTheLover.EditorTools
{
    /// <summary>
    /// Editor Tool:
    /// 1. Strips all EyeGlow/EyeRaid child objects from Enemy Prefabs and Game.unity.
    /// 2. Deletes pre-placed test Campfire, legacy Anvil, and Island 1 test puzzles (PressurePlate/PuzzleLever/SpikeTrap).
    /// 3. Creates Item_Campfire + Recipe_00f_Campfire (6 Wood + 4 Stone, Hand-Craft, Single-Use Max 1).
    /// 4. Redistributes Island 1 Stone/Iron/Oak resources cleanly into readable, well-spaced zones & grounds all nodes.
    /// </summary>
    public static class CampfireAndCleanupTool
    {
        private const string GameScenePath = "Assets/05_Scenes/Game.unity";
        private const string PickupSpriteDir = "Assets/03_Art/Sprites/Environment/Pickup_Items/Extracted";
        private const string ItemDataDir = "Assets/01_Data/Items/PickupItems";
        private const string RecipeDir = "Assets/01_Data/Crafting";
        private const string CatalogPath = "Assets/01_Data/Master_GameCatalog.asset";

        [MenuItem("Tools/Find The Lover/Clean EyeGlow & Test Props + Add Campfire Recipe & Balance Map Resources")]
        public static void RunCleanupAndCampfireSetup()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== CLEANUP, CRAFTABLE CAMPFIRE & RESOURCE REDISTRIBUTION ===");

            StripEyeGlowFromPrefabs(sb);
            CraftingRecipeSO campfireRecipe = CreateCampfireItemAndRecipe(sb);
            CleanAndRedistributeGameScene(campfireRecipe, sb);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"<color=#FFCC55><b>[CampfireAndCleanupTool]</b>\n{sb}</color>");
        }

        private static void StripEyeGlowFromPrefabs(StringBuilder sb)
        {
            int stripped = 0;
            string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/04_Prefabs" });
            for (int i = 0; i < prefabGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(prefabGuids[i]);
                if (!path.ToLowerInvariant().Contains("enemy") && !path.ToLowerInvariant().Contains("monster") &&
                    !path.ToLowerInvariant().Contains("goblin") && !path.ToLowerInvariant().Contains("skeleton") &&
                    !path.ToLowerInvariant().Contains("scarab") && !path.ToLowerInvariant().Contains("shroom") &&
                    !path.ToLowerInvariant().Contains("bat"))
                {
                    continue;
                }

                GameObject root = PrefabUtility.LoadPrefabContents(path);
                if (root == null) continue;

                bool modified = false;
                var toDelete = new List<GameObject>();
                foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
                {
                    if (tr == root.transform) continue;
                    string n = tr.name.ToLowerInvariant();
                    if (n.Contains("eyeglow") || n.Contains("eyeraid") || n.Contains("eye_glow") || n.Contains("redeye"))
                    {
                        toDelete.Add(tr.gameObject);
                    }
                }
                for (int d = 0; d < toDelete.Count; d++)
                {
                    if (toDelete[d] != null)
                    {
                        UnityEngine.Object.DestroyImmediate(toDelete[d]);
                        modified = true;
                        stripped++;
                    }
                }

                if (modified)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                PrefabUtility.UnloadPrefabContents(root);
            }
            sb.AppendLine($"  [PREFABS] Stripped {stripped} EyeGlow/EyeRaid child object(s) from Enemy Prefabs.");
        }

        private static CraftingRecipeSO CreateCampfireItemAndRecipe(StringBuilder sb)
        {
            Directory.CreateDirectory(Path.GetFullPath(PickupSpriteDir));
            Directory.CreateDirectory(Path.GetFullPath(ItemDataDir));

            string spritePath = $"{PickupSpriteDir}/Item_Campfire.png";
            Sprite icon = CreateCampfirePixelIcon(spritePath);

            string itemPath = $"{ItemDataDir}/Item_Campfire_Data.asset";
            ItemDataSO item = AssetDatabase.LoadAssetAtPath<ItemDataSO>(itemPath);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<ItemDataSO>();
                AssetDatabase.CreateAsset(item, itemPath);
            }
            item.itemId = "campfire";
            item.itemName = "Campfire";
            item.description = "Placeable 1-use Campfire (Max 1 active). Heals nearby & revives Quene once before extinguishing.";
            item.icon = icon;
            item.maxStack = 5;
            EditorUtility.SetDirty(item);

            GameCatalogSO catalog = AssetDatabase.LoadAssetAtPath<GameCatalogSO>(CatalogPath);
            if (catalog != null)
            {
                if (!catalog.items.Contains(item)) catalog.items.Add(item);
                catalog.RebuildLookups();
                EditorUtility.SetDirty(catalog);
            }

            ItemDataSO wood = catalog?.GetItemById("wood");
            ItemDataSO stone = catalog?.GetItemById("stone_rock") ?? catalog?.GetItemById("stone");

            string recipePath = $"{RecipeDir}/Recipe_00f_Campfire.asset";
            CraftingRecipeSO recipe = AssetDatabase.LoadAssetAtPath<CraftingRecipeSO>(recipePath);
            if (recipe == null)
            {
                recipe = ScriptableObject.CreateInstance<CraftingRecipeSO>();
                AssetDatabase.CreateAsset(recipe, recipePath);
            }
            recipe.recipeId = "recipe_campfire";
            recipe.displayName = "Campfire";
            recipe.description = "Build 1 active Campfire (6 Wood + 4 Stone). Single-use revive point.";
            recipe.tier = WeaponMaterialTier.Wood;
            recipe.requiresWorkbench = false;
            recipe.spawnsWorkbenchOnCraft = false;
            recipe.spawnsFurnaceOnCraft = false;
            recipe.spawnsCampfireOnCraft = true;
            recipe.resultItem = item;
            recipe.resultItemQuantity = 1;
            recipe.ingredients = new List<CraftingIngredient>();
            if (wood != null) recipe.ingredients.Add(new CraftingIngredient { item = wood, requiredAmount = 6 });
            if (stone != null) recipe.ingredients.Add(new CraftingIngredient { item = stone, requiredAmount = 4 });
            EditorUtility.SetDirty(recipe);

            sb.AppendLine("  [CAMPFIRE] Created Item_Campfire + Recipe_00f_Campfire (6 Wood + 4 Stone, Hand-Craft, Single-Use Max 1).");
            return recipe;
        }

        private static void CleanAndRedistributeGameScene(CraftingRecipeSO campfireRecipe, StringBuilder sb)
        {
            var scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                sb.AppendLine($"  [WARN] Could not open {GameScenePath}");
                return;
            }

            // 1. Register Recipe_00f_Campfire into CraftingForge
            CraftingForge forge = UnityEngine.Object.FindAnyObjectByType<CraftingForge>(FindObjectsInactive.Include);
            if (forge != null && campfireRecipe != null)
            {
                var list = new List<CraftingRecipeSO>(forge.Recipes);
                if (!list.Contains(campfireRecipe))
                {
                    int insertIdx = Mathf.Min(4, list.Count);
                    list.Insert(insertIdx, campfireRecipe);
                    forge.SetRecipes(list);
                    EditorUtility.SetDirty(forge);
                }
            }

            // 2. Strip any EyeGlow/EyeRaid children from scene enemies
            int sceneEyeRemoved = 0;
            var toDestroy = new List<GameObject>();
            foreach (Transform tr in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                if (tr == null) continue;
                string n = tr.name.ToLowerInvariant();
                if (n.Contains("eyeglow") || n.Contains("eyeraid") || n.Contains("eye_glow") || n.Contains("redeye"))
                {
                    toDestroy.Add(tr.gameObject);
                }
            }
            for (int i = 0; i < toDestroy.Count; i++)
            {
                if (toDestroy[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(toDestroy[i]);
                    sceneEyeRemoved++;
                }
            }

            // 3. Delete pre-placed test Campfire, legacy Anvil Forge, and Island 1 test puzzles (PressurePlate / PuzzleLever / SpikeTrap)
            int testPropsRemoved = 0;
            foreach (var cf in UnityEngine.Object.FindObjectsByType<CampfireSanctuary>(FindObjectsInactive.Include))
            {
                if (cf != null) { UnityEngine.Object.DestroyImmediate(cf.gameObject); testPropsRemoved++; }
            }
            foreach (var pp in UnityEngine.Object.FindObjectsByType<PressurePlate>(FindObjectsInactive.Include))
            {
                if (pp != null && pp.transform.position.x < 220f) { UnityEngine.Object.DestroyImmediate(pp.gameObject); testPropsRemoved++; }
            }
            foreach (var pl in UnityEngine.Object.FindObjectsByType<PuzzleLever>(FindObjectsInactive.Include))
            {
                if (pl != null && pl.transform.position.x < 220f) { UnityEngine.Object.DestroyImmediate(pl.gameObject); testPropsRemoved++; }
            }
            foreach (var st in UnityEngine.Object.FindObjectsByType<SpikeTrap>(FindObjectsInactive.Include))
            {
                if (st != null && st.transform.position.x < 220f) { UnityEngine.Object.DestroyImmediate(st.gameObject); testPropsRemoved++; }
            }

            string[] strayTestNames = { "Crafting_Anvil_Forge", "Campfire_Sanctuary", "Campfire", "Test_Campfire", "Puzzle_Gate_Test", "Test_Door" };
            for (int i = 0; i < strayTestNames.Length; i++)
            {
                GameObject stray = GameObject.Find(strayTestNames[i]);
                if (stray != null && stray.transform.position.x < 220f)
                {
                    UnityEngine.Object.DestroyImmediate(stray);
                    testPropsRemoved++;
                }
            }

            // 4. Cleanly redistribute Island 1 Stone Boulders & Iron Ore veins into balanced, readable mineral zones
            Terrain[] terrains = Terrain.activeTerrains;
            var stoneNodes = new List<ResourceNode>();
            var ironNodes = new List<ResourceNode>();

            foreach (var node in UnityEngine.Object.FindObjectsByType<ResourceNode>(FindObjectsInactive.Exclude))
            {
                if (node == null || node.transform.position.x >= 220f || node.ResourceData == null) continue;
                string rn = (node.ResourceData.resourceName ?? "").ToLowerInvariant();
                if (rn.Contains("iron")) ironNodes.Add(node);
                else if (node.RequiredTool == HarvestToolType.Pickaxe && rn.Contains("stone")) stoneNodes.Add(node);
            }

            // Place Stones around North/West Foothills & East Trail Approach (clear of Campfire Valley & Beach)
            Vector2[] stoneZoneAnchors =
            {
                new Vector2(-24f,  24f), new Vector2(-38f,  34f), new Vector2(-18f,  46f), new Vector2( 16f,  32f),
                new Vector2( 28f,  26f), new Vector2( 36f, -22f), new Vector2( 26f, -38f), new Vector2(-32f, -26f),
                new Vector2(-48f,   8f), new Vector2( 42f,  10f), new Vector2( 12f,  58f), new Vector2(-12f,  64f)
            };
            int movedStones = RedistributeNodesToAnchors(stoneNodes, stoneZoneAnchors, terrains);

            // Place Iron Ore veins in distinct rich clusters on the East Iron Ridge leading toward Ancient Bridge
            Vector2[] ironZoneAnchors =
            {
                new Vector2( 54f,  18f), new Vector2( 66f,  12f), new Vector2( 76f,  24f), new Vector2( 62f,  -8f),
                new Vector2( 74f, -18f), new Vector2( 88f,   4f), new Vector2( 96f,  16f), new Vector2( 86f, -24f),
                new Vector2(104f,  -6f), new Vector2( 52f,  34f)
            };
            int movedIron = RedistributeNodesToAnchors(ironNodes, ironZoneAnchors, terrains);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            sb.AppendLine($"  [GAME.UNITY] Removed {sceneEyeRemoved} EyeGlow(s) & {testPropsRemoved} Island 1 test prop(s); redistributed {movedStones} Stone & {movedIron} Iron nodes into balanced zones.");
        }

        private static int RedistributeNodesToAnchors(List<ResourceNode> nodes, Vector2[] anchors, Terrain[] terrains)
        {
            int moved = 0;
            for (int i = 0; i < nodes.Count && i < anchors.Length; i++)
            {
                ResourceNode n = nodes[i];
                Vector3 candidate = new Vector3(anchors[i].x, 0f, anchors[i].y);
                Terrain owner = FindTerrain(terrains, candidate);
                if (owner == null) continue;
                float gy = owner.SampleHeight(candidate) + owner.transform.position.y;
                if (gy < 6.0f) continue;

                n.transform.position = new Vector3(candidate.x, gy, candidate.z);
                Renderer rend = n.GetComponentInChildren<Renderer>();
                if (rend != null)
                {
                    float sink = Mathf.Max(0.32f, rend.bounds.size.y * 0.16f);
                    n.transform.position += Vector3.up * ((gy - sink) - rend.bounds.min.y);
                }
                EditorUtility.SetDirty(n.transform);
                moved++;
            }
            return moved;
        }

        private static Sprite CreateCampfirePixelIcon(string assetPath)
        {
            string fullPath = Path.GetFullPath(assetPath);
            Texture2D tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            Color clear = new Color(0f, 0f, 0f, 0f);
            Color stone = new Color(0.50f, 0.48f, 0.46f, 1f);
            Color wood = new Color(0.42f, 0.24f, 0.12f, 1f);
            Color flameOuter = new Color(0.96f, 0.36f, 0.08f, 1f);
            Color flameInner = new Color(1.00f, 0.84f, 0.22f, 1f);
            Color outline = new Color(0.12f, 0.08f, 0.06f, 1f);

            for (int y = 0; y < 64; y++)
            {
                for (int x = 0; x < 64; x++)
                {
                    Color c = clear;
                    float dx = x - 32f;
                    // Stone ring & crossed logs at bottom
                    if (y >= 10 && y <= 24 && Mathf.Abs(dx) <= 22f)
                    {
                        if (y <= 17 && (Mathf.Abs(dx) > 14f || (Mathf.Abs(dx) < 6f && y < 15))) c = stone;
                        else if (Mathf.Abs(dx) <= 18f) c = wood;
                    }
                    // Flame teardrop above logs
                    if (y >= 20 && y <= 54)
                    {
                        float t = (y - 20f) / 34f;
                        float maxW = Mathf.Lerp(15f, 1f, Mathf.Pow(t, 0.85f));
                        float dist = Mathf.Abs(dx + Mathf.Sin(t * 5f) * 2f);
                        if (dist <= maxW)
                        {
                            if (dist >= maxW - 1.6f) c = outline;
                            else if (dist <= maxW * 0.48f && t < 0.68f) c = flameInner;
                            else c = flameOuter;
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
