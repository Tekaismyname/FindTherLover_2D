using System;
using System.Collections.Generic;
using UnityEngine;
using FindTheLover.Audio;
using FindTheLover.Audio.Data;
using FindTheLover.Core;
using FindTheLover.Items;
using FindTheLover.UI;
using FindTheLover.UI.Data;

namespace FindTheLover.Crafting
{
    public struct SmeltRecipeInfo
    {
        public string OreItemId;
        public string IngotItemId;
        public int FuelWoodCost;
        public float SmeltDurationSeconds;
        public string DisplayTitle;
    }

    /// <summary>
    /// Logic & Presentation Layer: Placeable 3D Stone Smelting Furnace transforming raw mined ores
    /// (Iron Ore, Obsidian Shard, Amber Crystal) + Wood fuel into refined Ingots (Iron / Obsidian / Adamantite Ingot).
    /// Continues smelting in real time even after closing the UI modal!
    /// </summary>
    public class FurnaceStation : MonoBehaviour
    {
        public static readonly HashSet<FurnaceStation> ActiveFurnaces = new HashSet<FurnaceStation>();
        public static event Action<FurnaceStation> OnAnyFurnaceSpawned;

        public static readonly SmeltRecipeInfo[] SmeltRecipes =
        {
            new SmeltRecipeInfo { OreItemId = "iron_ore",       IngotItemId = "iron_ingot",       FuelWoodCost = 1, SmeltDurationSeconds = 3.5f, DisplayTitle = "Iron Ingot" },
            new SmeltRecipeInfo { OreItemId = "obsidian_shard", IngotItemId = "obsidian_ingot",   FuelWoodCost = 2, SmeltDurationSeconds = 4.5f, DisplayTitle = "Obsidian Ingot" },
            new SmeltRecipeInfo { OreItemId = "amber_crystal",  IngotItemId = "adamantite_ingot", FuelWoodCost = 2, SmeltDurationSeconds = 5.5f, DisplayTitle = "Adamantite Ingot" }
        };

        [SerializeField] private float _interactRadius = 5.5f;

        private Transform _playerTransform;
        private bool _isPlayerInRange;
        private Light _fireLight;

        // Live active smelting job
        private bool _isSmelting;
        private SmeltRecipeInfo _activeJob;
        private float _smeltElapsed;
        private InventorySystem _ownerInventory;

        public bool IsSmelting => _isSmelting;
        public SmeltRecipeInfo ActiveJob => _activeJob;
        public float SmeltProgress01 => (_isSmelting && _activeJob.SmeltDurationSeconds > 0.01f)
            ? Mathf.Clamp01(_smeltElapsed / _activeJob.SmeltDurationSeconds)
            : 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ActiveFurnaces.Clear();
            OnAnyFurnaceSpawned = null;
        }

        private void OnEnable() => ActiveFurnaces.Add(this);

        private void OnDisable()
        {
            ActiveFurnaces.Remove(this);
            InteractPromptUI.HidePrompt(this);
            _isPlayerInRange = false;
        }

        private void Update()
        {
            // Advance live smelting job continuously in world time
            if (_isSmelting && !GameModalState.IsWorldClockPaused)
            {
                _smeltElapsed += Time.deltaTime;
                if (_fireLight != null)
                {
                    _fireLight.intensity = 2.6f + Mathf.Sin(Time.time * 14f) * 0.45f;
                }
                if (_smeltElapsed >= _activeJob.SmeltDurationSeconds)
                {
                    CompleteCurrentSmelt();
                }
            }
            else if (_fireLight != null)
            {
                _fireLight.intensity = 0.8f;
            }

            if (GameModalState.IsAnyModalBlockingGameplay)
            {
                if (_isPlayerInRange)
                {
                    InteractPromptUI.HidePrompt(this);
                    _isPlayerInRange = false;
                }
                return;
            }

            if (_playerTransform == null)
            {
                GameObject p = GameObject.Find("Quene_Player") ?? GameObject.FindGameObjectWithTag("Player");
                if (p != null) _playerTransform = p.transform;
                if (_playerTransform == null) return;
            }

            Vector3 a = transform.position;
            Vector3 b = _playerTransform.position;
            float dist = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

            if (dist <= _interactRadius)
            {
                _isPlayerInRange = true;
                string k = GameSettingsManager.GetInteractKeyLabel();
                string status = _isSmelting ? $" (SMELTING {Mathf.RoundToInt(SmeltProgress01 * 100f)}%)" : string.Empty;
                InteractPromptUI.ShowPrompt(this, $"[{k}] SMELTING FURNACE{status}", new Color(1.0f, 0.62f, 0.24f, 0.98f));

                if (GameSettingsManager.WasInteractPressedThisFrame())
                {
                    SmeltingModalUI.OpenForFurnace(this);
                }
            }
            else if (_isPlayerInRange)
            {
                _isPlayerInRange = false;
                InteractPromptUI.HidePrompt(this);
            }
        }

        public bool CanStartSmelt(int recipeIndex, InventorySystem inv)
        {
            if (_isSmelting || inv == null || recipeIndex < 0 || recipeIndex >= SmeltRecipes.Length) return false;
            var catalog = GameDataManager.Instance?.MasterCatalog;
            if (catalog == null) return false;

            SmeltRecipeInfo job = SmeltRecipes[recipeIndex];
            ItemDataSO ore = catalog.GetItemById(job.OreItemId);
            ItemDataSO wood = catalog.GetItemById("wood");
            if (ore == null || wood == null) return false;

            return inv.GetItemCount(ore) >= 1 && inv.GetItemCount(wood) >= job.FuelWoodCost;
        }

        public bool TryStartSmelt(int recipeIndex, InventorySystem inv)
        {
            if (!CanStartSmelt(recipeIndex, inv)) return false;

            var catalog = GameDataManager.Instance.MasterCatalog;
            SmeltRecipeInfo job = SmeltRecipes[recipeIndex];
            ItemDataSO ore = catalog.GetItemById(job.OreItemId);
            ItemDataSO wood = catalog.GetItemById("wood");

            inv.RemoveItem(ore, 1);
            inv.RemoveItem(wood, job.FuelWoodCost);

            _ownerInventory = inv;
            _activeJob = job;
            _smeltElapsed = 0f;
            _isSmelting = true;

            AudioManager.Instance?.PlaySfx(SoundEffectId.CraftAnvil);
            return true;
        }

        private void CompleteCurrentSmelt()
        {
            _isSmelting = false;
            _smeltElapsed = 0f;

            var catalog = GameDataManager.Instance?.MasterCatalog;
            ItemDataSO ingot = catalog != null ? catalog.GetItemById(_activeJob.IngotItemId) : null;
            InventorySystem inv = _ownerInventory ?? FindAnyObjectByType<InventorySystem>();

            if (ingot != null && inv != null)
            {
                inv.AddItem(ingot, 1);
                AudioManager.Instance?.PlaySfx(SoundEffectId.GoldCoin);
                DamageNumberSpawner.Instance?.SpawnText($"+1 {ingot.itemName.ToUpperInvariant()}!", transform.position + Vector3.up * 2.1f, DamagePopupStyle.Harvest);
                GameDataManager.Instance?.CaptureSnapshotFromWorld();
            }
        }

        public static FurnaceStation SpawnFurnaceAt(Vector3 worldPos)
        {
            float groundY = SampleGroundHeight(worldPos);
            Vector3 groundedPos = new Vector3(worldPos.x, groundY, worldPos.z);

            GameObject root = new GameObject("Smelting_Furnace_Station");
            root.transform.position = groundedPos;

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material stoneMat = new Material(urpLit) { color = new Color(0.36f, 0.35f, 0.38f, 1f) };
            Material darkStoneMat = new Material(urpLit) { color = new Color(0.22f, 0.21f, 0.24f, 1f) };
            Material fireMat = new Material(urpLit) { color = new Color(1.0f, 0.45f, 0.08f, 1f) };
            if (fireMat.HasProperty("_EmissionColor"))
            {
                fireMat.EnableKeyword("_EMISSION");
                fireMat.SetColor("_EmissionColor", new Color(2.4f, 0.9f, 0.15f, 1f));
            }

            // Stone Furnace Body + Tapered Chimney + Glowing Firebox
            CreatePart("Base", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.55f, 0f), new Vector3(1.55f, 1.10f, 1.45f), stoneMat);
            CreatePart("RoofCap", PrimitiveType.Cube, root.transform, new Vector3(0f, 1.22f, 0f), new Vector3(1.30f, 0.26f, 1.25f), darkStoneMat);
            CreatePart("Chimney", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 1.85f, 0.1f), new Vector3(0.55f, 0.65f, 0.55f), darkStoneMat);
            CreatePart("FireboxGlow", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.42f, -0.68f), new Vector3(0.66f, 0.48f, 0.16f), fireMat);

            // Warm Point Light inside firebox
            GameObject lightGo = new GameObject("FurnaceLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.65f, -0.95f);
            Light lt = lightGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(1.0f, 0.55f, 0.16f, 1f);
            lt.range = 7.5f;
            lt.intensity = 1.4f;

            FurnaceStation station = root.AddComponent<FurnaceStation>();
            station._fireLight = lt;
            OnAnyFurnaceSpawned?.Invoke(station);
            return station;
        }

        public static bool TryGetPrimaryFurnacePosition(out Vector3 pos)
        {
            foreach (var f in ActiveFurnaces)
            {
                if (f != null && f.gameObject.activeInHierarchy)
                {
                    pos = f.transform.position;
                    return true;
                }
            }
            pos = Vector3.zero;
            return false;
        }

        public static void ClearAllRuntimeFurnaces()
        {
            var copy = new List<FurnaceStation>(ActiveFurnaces);
            for (int i = 0; i < copy.Count; i++)
            {
                if (copy[i] != null) Destroy(copy[i].gameObject);
            }
            ActiveFurnaces.Clear();
        }

        private static void CreatePart(string n, PrimitiveType type, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = n;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var r = go.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = mat;
        }

        private static float SampleGroundHeight(Vector3 pos)
        {
            Terrain[] terrains = Terrain.activeTerrains;
            for (int i = 0; i < terrains.Length; i++)
            {
                Terrain t = terrains[i];
                if (t == null || t.terrainData == null) continue;
                Vector3 tp = t.transform.position;
                Vector3 ts = t.terrainData.size;
                if (pos.x >= tp.x && pos.x <= tp.x + ts.x && pos.z >= tp.z && pos.z <= tp.z + ts.z)
                {
                    return t.SampleHeight(pos) + tp.y;
                }
            }
            return pos.y;
        }
    }
}
