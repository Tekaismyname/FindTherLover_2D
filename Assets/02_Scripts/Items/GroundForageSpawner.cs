using System.Collections.Generic;
using UnityEngine;
using FindTheLover.Core;
using FindTheLover.Environment;

namespace FindTheLover.Items
{
    /// <summary>
    /// Logic Layer: Self-mounting Muck-style ground forage spawner scattering Branches, Stones,
    /// Red Berries, and Wild Mushrooms deterministically around the Southern Beach & Zone 1 Grassland
    /// so bare-handed players can forage, hand-craft Wood Tools, and build their first Workbench.
    /// </summary>
    public class GroundForageSpawner : MonoBehaviour
    {
        public static GroundForageSpawner Instance { get; private set; }

        [Header("Spawn Budget (Zone 1 Beach & Meadow)")]
        [SerializeField] private int _branchCount = 16;
        [SerializeField] private int _fiberCount = 16;
        [SerializeField] private int _stoneCount = 15;
        [SerializeField] private int _berryCount = 10;
        [SerializeField] private int _mushroomCount = 8;

        private readonly List<GameObject> _spawnedPickups = new List<GameObject>();
        private Transform _container;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap() => EnsureBootstrapped();

        public static void EnsureBootstrapped()
        {
            if (Instance != null) return;
            if (Terrain.activeTerrains == null || Terrain.activeTerrains.Length == 0) return;
            GameObject host = new GameObject("GroundForageSpawner_Runtime");
            Instance = host.AddComponent<GroundForageSpawner>();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            int seed = SeededWorldTerrainManager.Instance != null
                ? SeededWorldTerrainManager.Instance.WorldSeed
                : 20261119;
            RespawnForageables(seed);
        }

        /// <summary>
        /// Clears any existing ground forageables and deterministically scatters fresh beach & meadow pickups.
        /// </summary>
        public void RespawnForageables(int worldSeed)
        {
            ClearSpawned();

            if (GameDataManager.Instance == null || GameDataManager.Instance.MasterCatalog == null)
            {
                return;
            }

            var catalog = GameDataManager.Instance.MasterCatalog;
            ItemDataSO branch = catalog.GetItemById("branch");
            ItemDataSO fiber = catalog.GetItemById("plant_fiber") ?? catalog.GetItemById("fiber");
            ItemDataSO stone = catalog.GetItemById("stone_rock") ?? catalog.GetItemById("stone");
            ItemDataSO berries = catalog.GetItemById("red_berries") ?? catalog.GetItemById("berries");
            ItemDataSO mushroom = catalog.GetItemById("wild_mushroom");

            // Fallback scan by display name if an itemId differs slightly
            if (branch == null || fiber == null || stone == null || berries == null || mushroom == null)
            {
                for (int i = 0; i < catalog.items.Count; i++)
                {
                    ItemDataSO it = catalog.items[i];
                    if (it == null) continue;
                    string n = (it.itemName ?? string.Empty).ToLowerInvariant();
                    if (branch == null && n.Contains("branch")) branch = it;
                    if (fiber == null && n.Contains("fiber")) fiber = it;
                    if (stone == null && n.Contains("stone")) stone = it;
                    if (berries == null && n.Contains("berr")) berries = it;
                    if (mushroom == null && n.Contains("mushroom")) mushroom = it;
                }
            }

            if (_container == null)
            {
                GameObject c = new GameObject("Zone1_GroundForageables");
                _container = c.transform;
            }

            System.Random rng = new System.Random(worldSeed ^ 0x5F3759DF);

            // Guarantee an immediate starter cluster right beside the Southern Intro Beach (0, y, -90)
            SpawnGuaranteedStarterCluster(branch, fiber, stone, berries);

            // Scatter additional forageables along the Southern Beach -> Campfire trail -> Sunlit Forest (uniform 0.85 scale @ PPU=128)
            ScatterItemBatch(branch, _branchCount, rng, minX: -48f, maxX: 48f, minZ: -92f, maxZ: 28f, scale: 0.85f);
            ScatterItemBatch(fiber, _fiberCount, rng, minX: -48f, maxX: 48f, minZ: -92f, maxZ: 28f, scale: 0.85f);
            ScatterItemBatch(stone, _stoneCount, rng, minX: -48f, maxX: 48f, minZ: -92f, maxZ: 28f, scale: 0.82f);
            ScatterItemBatch(berries, _berryCount, rng, minX: -42f, maxX: 42f, minZ: -80f, maxZ: 30f, scale: 0.80f);
            ScatterItemBatch(mushroom, _mushroomCount, rng, minX: -40f, maxX: 46f, minZ: -45f, maxZ: 38f, scale: 0.82f);
        }

        private void SpawnGuaranteedStarterCluster(ItemDataSO branch, ItemDataSO fiber, ItemDataSO stone, ItemDataSO berries)
        {
            Vector3[] branchOffsets =
            {
                new Vector3(-3.2f, 0f, -84.5f),
                new Vector3( 3.6f, 0f, -82.0f),
                new Vector3(-1.8f, 0f, -76.5f),
                new Vector3( 2.8f, 0f, -72.0f),
            };
            Vector3[] fiberOffsets =
            {
                new Vector3(-2.4f, 0f, -86.8f),
                new Vector3( 2.9f, 0f, -84.2f),
                new Vector3(-3.8f, 0f, -75.0f),
                new Vector3( 4.1f, 0f, -70.5f),
            };
            Vector3[] stoneOffsets =
            {
                new Vector3( 4.0f, 0f, -86.2f),
                new Vector3(-4.4f, 0f, -79.5f),
                new Vector3( 1.9f, 0f, -74.0f),
            };
            Vector3[] berryOffsets =
            {
                new Vector3(-2.6f, 0f, -70.5f),
                new Vector3( 4.8f, 0f, -66.0f),
            };

            for (int i = 0; i < branchOffsets.Length; i++) TrySpawnSingle(branch, branchOffsets[i], 0.85f);
            for (int i = 0; i < fiberOffsets.Length; i++) TrySpawnSingle(fiber, fiberOffsets[i], 0.85f);
            for (int i = 0; i < stoneOffsets.Length; i++) TrySpawnSingle(stone, stoneOffsets[i], 0.82f);
            for (int i = 0; i < berryOffsets.Length; i++) TrySpawnSingle(berries, berryOffsets[i], 0.80f);
        }

        private void ScatterItemBatch(ItemDataSO item, int count, System.Random rng, float minX, float maxX, float minZ, float maxZ, float scale)
        {
            if (item == null || count <= 0) return;

            int spawned = 0;
            int attempts = 0;
            int maxAttempts = count * 8;

            while (spawned < count && attempts < maxAttempts)
            {
                attempts++;
                float x = Mathf.Lerp(minX, maxX, (float)rng.NextDouble());
                float z = Mathf.Lerp(minZ, maxZ, (float)rng.NextDouble());

                // Keep Campfire center (0, 0) uncluttered within 4.5m
                if (x * x + z * z < 20.25f) continue;

                if (TrySpawnSingle(item, new Vector3(x, 0f, z), scale))
                {
                    spawned++;
                }
            }
        }

        private bool TrySpawnSingle(ItemDataSO item, Vector3 xzPos, float spriteScale)
        {
            if (item == null) return false;

            if (!TrySampleDryLandHeight(xzPos, out float groundY))
            {
                return false;
            }

            bool isStone = item.itemId != null && item.itemId.ToLowerInvariant().Contains("stone");
            float groundLift = isStone ? 0.10f : 0.18f;
            Vector3 spawnPos = new Vector3(xzPos.x, groundY + groundLift, xzPos.z);

            GameObject obj = new GameObject($"Forage_{item.itemId}");
            obj.transform.SetParent(_container, true);
            obj.transform.position = spawnPos;
            obj.transform.localScale = Vector3.one * spriteScale;

            SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
            sr.sprite = item.icon;
            // Strictly render ground pickups BELOW Quene (sortingOrder 0) so items never overlap her legs/body!
            sr.sortingOrder = -2;

            ForageableGroundPickup pickup = obj.AddComponent<ForageableGroundPickup>();
            pickup.Initialize(item, 1);

            _spawnedPickups.Add(obj);
            return true;
        }

        private static bool TrySampleDryLandHeight(Vector3 pos, out float groundY)
        {
            groundY = 0f;
            Terrain[] terrains = Terrain.activeTerrains;
            for (int i = 0; i < terrains.Length; i++)
            {
                Terrain t = terrains[i];
                if (t == null || t.terrainData == null) continue;
                Vector3 tp = t.transform.position;
                Vector3 ts = t.terrainData.size;
                if (pos.x >= tp.x + 2f && pos.x <= tp.x + ts.x - 2f && pos.z >= tp.z + 2f && pos.z <= tp.z + ts.z - 2f)
                {
                    float h = t.SampleHeight(pos) + tp.y;
                    // Reject underwater shoreline & steep peaks
                    if (h >= 5.6f && h <= 24f)
                    {
                        groundY = h;
                        return true;
                    }
                    return false;
                }
            }
            return false;
        }

        public void ClearSpawned()
        {
            for (int i = 0; i < _spawnedPickups.Count; i++)
            {
                if (_spawnedPickups[i] != null) Destroy(_spawnedPickups[i]);
            }
            _spawnedPickups.Clear();
        }
    }
}
