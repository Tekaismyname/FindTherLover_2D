using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using FindTheLover.Core;
using FindTheLover.Items;

namespace FindTheLover.Enemies
{
    /// <summary>
    /// Logic Layer: Daytime & Regional Patrol Guardian Spawner populating key progression zones
    /// (Zone 1 Oak Woods, East Iron Ridge, and Zone 2 Toxic Swamp) so exploration always has lively combat,
    /// risk-reward resource guarding, and region-specific bonus loot drops.
    /// </summary>
    public class ZonePatrolEnemySpawner : MonoBehaviour
    {
        public static ZonePatrolEnemySpawner Instance { get; private set; }

        private struct PatrolAnchor
        {
            public Vector3 Position;
            public string ArchetypeHint;
            public EnemyAI ActiveInstance;
            public float NextRespawnTime;
        }

        private readonly List<PatrolAnchor> _anchors = new List<PatrolAnchor>();
        private readonly Dictionary<string, EnemyAI> _templates = new Dictionary<string, EnemyAI>();
        private float _nextCheckTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        public static void EnsureBootstrapped()
        {
            if (Instance != null) return;
            GameObject host = new GameObject("ZonePatrolEnemySpawner_Runtime");
            Instance = host.AddComponent<ZonePatrolEnemySpawner>();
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

        private void OnEnable()
        {
            EnemyAI.OnAnyEnemyDefeated += HandleAnyEnemyDefeated;
        }

        private void OnDisable()
        {
            EnemyAI.OnAnyEnemyDefeated -= HandleAnyEnemyDefeated;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            DiscoverTemplates();
            BuildRegionalPatrolAnchors();
            SpawnMissingGuardians(initialSpawn: true);
        }

        private void Update()
        {
            if (FindTheLover.UI.GameModalState.IsWorldClockPaused) return;
            if (Time.time < _nextCheckTime) return;
            _nextCheckTime = Time.time + 4.0f;
            SpawnMissingGuardians(initialSpawn: false);
        }

        private void DiscoverTemplates()
        {
            _templates.Clear();
            EnemyAI[] sceneEnemies = FindObjectsByType<EnemyAI>(FindObjectsInactive.Include);
            for (int i = 0; i < sceneEnemies.Length; i++)
            {
                EnemyAI e = sceneEnemies[i];
                if (e == null) continue;
                string key = ClassifyArchetype(e.name);
                if (!_templates.ContainsKey(key))
                {
                    _templates[key] = e;
                }
            }
        }

        private static string ClassifyArchetype(string objName)
        {
            string n = (objName ?? string.Empty).ToLowerInvariant();
            if (n.Contains("skeleton")) return "skeleton";
            if (n.Contains("bat")) return "bat";
            if (n.Contains("spore") || n.Contains("shroom")) return "spore";
            if (n.Contains("scarab") || n.Contains("magma")) return "scarab";
            return "goblin";
        }

        private void BuildRegionalPatrolAnchors()
        {
            _anchors.Clear();
            // Zone 1 — Oak Woods & East Iron Ridge guardians (away from safe Campfire 0,0 and Intro Beach 0,-90)
            AddAnchor(new Vector3(-34f, 0f, 18f), "goblin");
            AddAnchor(new Vector3( 36f, 0f, 14f), "goblin");
            AddAnchor(new Vector3( 52f, 0f, -12f), "goblin");
            AddAnchor(new Vector3( 66f, 0f,  6f), "goblin");
            AddAnchor(new Vector3(-28f, 0f, -24f), "goblin");

            // Zone 2 — Toxic Swamp & Ancient Ruins guardians
            AddAnchor(new Vector3(332f, 0f,  16f), "skeleton");
            AddAnchor(new Vector3(372f, 0f, -22f), "spore");
            AddAnchor(new Vector3(410f, 0f, -52f), "bat");
            AddAnchor(new Vector3(468f, 0f,  18f), "scarab");
            AddAnchor(new Vector3(506f, 0f,  -8f), "skeleton");
        }

        private void AddAnchor(Vector3 xzPos, string archetype)
        {
            if (TrySampleTerrain(xzPos, out float y) && y >= 5.8f)
            {
                _anchors.Add(new PatrolAnchor
                {
                    Position = new Vector3(xzPos.x, y + 0.1f, xzPos.z),
                    ArchetypeHint = archetype,
                    ActiveInstance = null,
                    NextRespawnTime = 0f
                });
            }
        }

        private void SpawnMissingGuardians(bool initialSpawn)
        {
            if (_templates.Count == 0) DiscoverTemplates();
            if (_templates.Count == 0) return;

            for (int i = 0; i < _anchors.Count; i++)
            {
                PatrolAnchor a = _anchors[i];
                if (a.ActiveInstance != null && a.ActiveInstance.gameObject.activeInHierarchy && a.ActiveInstance.CurrentState != EnemyState.Dead)
                {
                    continue;
                }
                if (!initialSpawn && Time.time < a.NextRespawnTime) continue;

                EnemyAI template = _templates.TryGetValue(a.ArchetypeHint, out EnemyAI exact) ? exact : GetAnyTemplate();
                if (template == null) continue;

                Vector3 spawnPos = a.Position;
                if (NavMesh.SamplePosition(a.Position, out NavMeshHit hit, 8f, NavMesh.AllAreas))
                {
                    spawnPos = hit.position;
                }

                EnemyAI clone = Instantiate(template, spawnPos, Quaternion.identity);
                clone.name = $"ZonePatrol_{a.ArchetypeHint}_{i:00}";
                clone.gameObject.SetActive(true);
                a.ActiveInstance = clone;
                a.NextRespawnTime = Time.time + 65f;
                _anchors[i] = a;
            }
        }

        private void HandleAnyEnemyDefeated(EnemyAI enemy, Vector3 deathPos)
        {
            if (enemy == null) return;

            // Update respawn timer if this was a patrol guardian
            for (int i = 0; i < _anchors.Count; i++)
            {
                if (_anchors[i].ActiveInstance == enemy)
                {
                    PatrolAnchor a = _anchors[i];
                    a.ActiveInstance = null;
                    a.NextRespawnTime = Time.time + 65f;
                    _anchors[i] = a;
                    break;
                }
            }

            // Grant regional bonus material drops so hunting monsters directly accelerates crafting!
            if (GameDataManager.Instance == null || GameDataManager.Instance.MasterCatalog == null) return;
            var catalog = GameDataManager.Instance.MasterCatalog;
            bool isZone2 = deathPos.x > 250f;

            string dropId = isZone2
                ? (Random.value < 0.55f ? "obsidian_shard" : "iron_ore")
                : (Random.value < 0.45f ? "iron_ore" : (Random.value < 0.5f ? "rope" : "red_berries"));

            if (Random.value > (enemy.IsElite ? 0.85f : 0.40f)) return;

            ItemDataSO bonusItem = catalog.GetItemById(dropId);
            if (bonusItem == null) return;

            GameObject pickupObj = new GameObject($"MonsterDrop_{bonusItem.itemId}");
            pickupObj.transform.position = deathPos + new Vector3(Random.Range(-0.9f, 0.9f), 0.25f, Random.Range(-0.9f, 0.9f));
            pickupObj.transform.localScale = Vector3.one * 0.82f;
            SpriteRenderer sr = pickupObj.AddComponent<SpriteRenderer>();
            sr.sprite = bonusItem.icon;
            sr.sortingOrder = -2;
            ForageableGroundPickup fg = pickupObj.AddComponent<ForageableGroundPickup>();
            fg.Initialize(bonusItem, enemy.IsElite ? 2 : 1);
        }

        private EnemyAI GetAnyTemplate()
        {
            foreach (var kv in _templates)
            {
                if (kv.Value != null) return kv.Value;
            }
            return null;
        }

        private static bool TrySampleTerrain(Vector3 pos, out float y)
        {
            y = 0f;
            Terrain[] terrains = Terrain.activeTerrains;
            for (int i = 0; i < terrains.Length; i++)
            {
                Terrain t = terrains[i];
                if (t == null || t.terrainData == null) continue;
                Vector3 tp = t.transform.position;
                Vector3 ts = t.terrainData.size;
                if (pos.x >= tp.x + 2f && pos.x <= tp.x + ts.x - 2f && pos.z >= tp.z + 2f && pos.z <= tp.z + ts.z - 2f)
                {
                    y = t.SampleHeight(pos) + tp.y;
                    return true;
                }
            }
            return false;
        }
    }
}
