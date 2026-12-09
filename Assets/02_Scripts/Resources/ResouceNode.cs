using System.Collections;
using FindTheLover.Combat;
using FindTheLover.Combat.Data;
using UnityEngine;

namespace FindTheLover.Environment
{
    /// <summary>
    /// Controller for destructible trees, rocks, and foliage.
    /// Implements IDamageable to receive strikes, plays elastic hit-bounce shake, and spawns loot.
    /// </summary>
    public class ResourceNode : MonoBehaviour, IDamageable,  IHarvestable
    {
        [Header("Data Configuration")]
        [Tooltip("Resource blueprint holding health, sounds, and drop parameters.")]
        [SerializeField] private ResourceDataSO resourceData;

        private float _currentHealth;
        private Vector3 _originalScale;
        private Coroutine _shakeCoroutine;
        private bool _isDead = false;
        private float _sizeMultiplier = 1f;

        /// <summary>Deterministic scale factor applied to mineral nodes (0.72..1.48), scaling HP and ore drop yield.</summary>
        public float SizeMultiplier => _sizeMultiplier;

        /// <summary>
        /// Broadcast whenever any resource node is struck (finalDamage, hitPoint, wasBlockedByWrongTool, requiredTool).
        /// Observed by DamageNumberSpawner to pop floating harvest numbers or "NEED PICKAXE!" warnings.
        /// </summary>
        public static event System.Action<float, Vector3, bool, HarvestToolType> OnAnyResourceHarvested;

        // IHarvestable (Data-Driven from ResourceDataSO!)
        public HarvestToolType RequiredTool => resourceData != null ? resourceData.requiredTool : HarvestToolType.Axe;
        public int RequiredToolTier => resourceData != null ? resourceData.requiredToolTier : 0;
        public float ToolEfficiencyMultiplier => resourceData != null ? resourceData.toolEfficiencyMultiplier : 2.0f;
        public ResourceDataSO ResourceData => resourceData;

        public float CurrentHealth => _currentHealth;
        public bool IsDead => _isDead;

        /// <summary>
        /// Assigns or overrides the blueprint data at runtime or in automated tests.
        /// </summary>
        public void ConfigureData(ResourceDataSO data)
        {
            resourceData = data;
            if (resourceData != null)
            {
                _currentHealth = resourceData.maxHealth;
                _isDead = false;
            }
        }

        private void Awake()
        {
            _originalScale = transform.localScale;
            if (resourceData != null)
            {
                _currentHealth = resourceData.maxHealth;
            }
        }

        private void OnEnable()
        {
            if (SeededWorldTerrainManager.Instance != null)
            {
                SeededWorldTerrainManager.Instance.OnWorldSeedGenerated += HandleTerrainRegenerated;
            }
        }

        private void OnDisable()
        {
            if (SeededWorldTerrainManager.Instance != null)
            {
                SeededWorldTerrainManager.Instance.OnWorldSeedGenerated -= HandleTerrainRegenerated;
            }
        }

        private void Start()
        {
            if (SeededWorldTerrainManager.Instance != null)
            {
                SeededWorldTerrainManager.Instance.OnWorldSeedGenerated -= HandleTerrainRegenerated;
                SeededWorldTerrainManager.Instance.OnWorldSeedGenerated += HandleTerrainRegenerated;
            }
            ApplyMineralRandomSizeAndGroundSnap();
        }

        private void HandleTerrainRegenerated(int _)
        {
            SnapToTerrainGround();
        }

        /// <summary>
        /// Applies deterministic random size variation (0.72x..1.48x), proportional Max HP scaling,
        /// and slope-safe Terrain grounding to all mineral/rock nodes so zero boulders float in midair.
        /// </summary>
        private void ApplyMineralRandomSizeAndGroundSnap()
        {
            bool isPickaxeMineral = resourceData != null && resourceData.requiredTool == HarvestToolType.Pickaxe;
            string lowerName = gameObject.name.ToLowerInvariant();
            bool isRockProp = isPickaxeMineral || lowerName.Contains("rock") || lowerName.Contains("stone") ||
                              lowerName.Contains("ore") || lowerName.Contains("crystal") || lowerName.Contains("obsidian");
            if (!isRockProp) return;

            if (isPickaxeMineral)
            {
                // Deterministic hash from world XZ keeps vein sizes consistent per world layout
                int hash = Mathf.RoundToInt(transform.position.x * 73.1f) * 397 ^ Mathf.RoundToInt(transform.position.z * 131.7f);
                float t01 = (Mathf.Abs(hash) % 1000) / 999f;
                _sizeMultiplier = Mathf.Lerp(0.72f, 1.48f, t01);

                transform.localScale = _originalScale * _sizeMultiplier;
                _originalScale = transform.localScale;
                _currentHealth = Mathf.Round(resourceData.maxHealth * _sizeMultiplier);
            }

            SnapToTerrainGround();
        }

        /// <summary>
        /// Embeds the visible base of this mineral/rock node firmly into the Terrain surface,
        /// compensating for ~11% transparent bottom padding on billboard rock sprites and hillside slopes.
        /// </summary>
        public void SnapToTerrainGround()
        {
            Terrain owner = FindTerrainCovering(transform.position);
            if (owner == null) return;

            float groundY = owner.SampleHeight(transform.position) + owner.transform.position.y;
            Renderer rend = GetComponentInChildren<Renderer>();
            if (rend != null)
            {
                // Account for ~11% transparent bottom padding in rocks_0..4 billboard textures + hillside slope embed
                float spriteHeight = rend.bounds.size.y;
                float padAndSlopeSink = Mathf.Max(0.32f, spriteHeight * 0.16f);
                float bottomY = rend.bounds.min.y;
                float deltaY = (groundY - padAndSlopeSink) - bottomY;
                transform.position += Vector3.up * deltaY;
            }
            else
            {
                Vector3 p = transform.position;
                p.y = groundY - 0.25f;
                transform.position = p;
            }
        }

        private static Terrain FindTerrainCovering(Vector3 worldPos)
        {
            Terrain[] terrains = Terrain.activeTerrains;
            for (int i = 0; i < terrains.Length; i++)
            {
                Terrain t = terrains[i];
                if (t == null || t.terrainData == null) continue;
                Vector3 tp = t.transform.position;
                Vector3 ts = t.terrainData.size;
                if (worldPos.x >= tp.x && worldPos.x <= tp.x + ts.x && worldPos.z >= tp.z && worldPos.z <= tp.z + ts.z)
                {
                    return t;
                }
            }
            return Terrain.activeTerrain;
        }

        /// <summary>
        /// Pure deterministic drop-count calculator scaling mineral yield proportionally to vein size and augments.
        /// </summary>
        public static int ComputeScaledDropCount(int baseRoll, float sizeMultiplier, float augmentYieldMultiplier = 1f)
        {
            float clampedSize = Mathf.Clamp(sizeMultiplier, 0.5f, 2.0f);
            return Mathf.Max(1, Mathf.RoundToInt(baseRoll * clampedSize * Mathf.Max(0.1f, augmentYieldMultiplier)));
        }

        /// <summary>
        /// Receives damage, triggers elastic squashing feedback, and destroys node if health depleted.
        /// </summary>
        public void TakeDamage(float damage, Vector3 hitPoint, Vector3 hitNormal)
        {
            if (_isDead) return;

            _currentHealth -= damage;

            // Trigger elastic hit-shake bounce (Juice)
            if (_shakeCoroutine != null) StopCoroutine(_shakeCoroutine);
            _shakeCoroutine = StartCoroutine(HitBounceRoutine(hitNormal));

            // Play hit audio
            if (resourceData != null && resourceData.hitSound != null)
            {
                AudioSource.PlayClipAtPoint(resourceData.hitSound, transform.position);
            }

            if (_currentHealth <= 0f)
            {
                Die();
            }
        }

        /// <summary>
        /// Elastic squash & stretch animation providing tactile combat feel (Juice).
        /// </summary>
        private IEnumerator HitBounceRoutine(Vector3 hitNormal)
        {
            float duration = resourceData != null ? resourceData.hitShakeDuration : 0.18f;
            float intensity = resourceData != null ? resourceData.hitShakeIntensity : 0.15f;
            float elapsed = 0f;

            // Squash scale: expands horizontally, compresses vertically
            Vector3 squashedScale = new Vector3(
                _originalScale.x * (1f + intensity * 0.5f),
                _originalScale.y * (1f - intensity),
                _originalScale.z * (1f + intensity * 0.5f)
            );

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                // Decaying sine wave for springy rubber bounce
                float curve = Mathf.Sin(t * Mathf.PI * 3f) * (1f - t);
                transform.localScale = Vector3.LerpUnclamped(_originalScale, squashedScale, curve);
                yield return null;
            }

            transform.localScale = _originalScale;
        }

        private void Die()
        {
            _isDead = true;

            // Play break sound
            if (resourceData != null && resourceData.breakSound != null)
            {
                AudioSource.PlayClipAtPoint(resourceData.breakSound, transform.position);
            }

            // Scatter loot
            SpawnLoot();

            // Destroy the tree/rock entity
            Destroy(gameObject);
        }

        /// <summary>
        /// Spawns physical loot items and bursts them outward, scaled by any active Harvest Yield Augments.
        /// </summary>
        private void SpawnLoot()
        {
            if (resourceData == null || resourceData.dropPrefab == null) return;

            int baseCount = Random.Range(resourceData.minDropCount, resourceData.maxDropCount + 1);
            float yieldMultiplier = 1f;
            var augmentStats = Object.FindAnyObjectByType<FindTheLover.Augments.PlayerAugmentStats>();
            if (augmentStats != null)
            {
                yieldMultiplier = augmentStats.HarvestMultiplier;
            }

            int count = ComputeScaledDropCount(baseCount, _sizeMultiplier, yieldMultiplier);
            Vector3 spawnOrigin = transform.position + Vector3.up * (1.2f * _sizeMultiplier);

            for (int i = 0; i < count; i++)
            {
                Vector3 burstDir = (Random.insideUnitSphere + Vector3.up * 1.2f).normalized;
                GameObject loot = Instantiate(resourceData.dropPrefab, spawnOrigin, Random.rotation);

                if (loot.TryGetComponent<Rigidbody>(out var rb))
                {
                    rb.AddForce(burstDir * resourceData.dropEjectionForce, ForceMode.Impulse);
                }
            }
        }

        /// <summary>
        /// Evaluates tool compatibility (legacy overload assuming Wood tier 0).
        /// </summary>
        public void Harvest(float baseDamage, HarvestToolType usedTool, Vector3 hitPoint)
        {
            Harvest(baseDamage, usedTool, usedTool == HarvestToolType.None ? -1 : 0, hitPoint);
        }

        /// <summary>
        /// Evaluates strict tool type AND material tier compatibility (Wood Pickaxe -> Stone only;
        /// Stone Pickaxe -> Iron; Iron Pickaxe -> Obsidian; Obsidian Pickaxe -> Amber Crystal).
        /// Deals 0 damage with clear tier feedback whenever tool tier is too low.
        /// </summary>
        public void Harvest(float baseDamage, HarvestToolType usedTool, int toolTier, Vector3 hitPoint)
        {
            if (_isDead) return;

            Vector3 hitNormal = (hitPoint - transform.position).normalized;
            float finalDamage = ComputeHarvestDamage(baseDamage, usedTool, toolTier, resourceData);

            if (finalDamage <= 0f)
            {
                if (_shakeCoroutine != null) StopCoroutine(_shakeCoroutine);
                _shakeCoroutine = StartCoroutine(HitBounceRoutine(hitNormal));
                OnAnyResourceHarvested?.Invoke(0f, hitPoint, true, RequiredTool);

                if (resourceData != null && usedTool == resourceData.requiredTool && toolTier < resourceData.requiredToolTier)
                {
                    string tierLabel = FormatTierName(resourceData.requiredToolTier);
                    FindTheLover.UI.DamageNumberSpawner.Instance?.SpawnText(
                        $"NEED {tierLabel} {RequiredTool.ToString().ToUpperInvariant()}!",
                        hitPoint + Vector3.up * 0.55f,
                        FindTheLover.UI.Data.DamagePopupStyle.Blocked);
                }
                return;
            }

            OnAnyResourceHarvested?.Invoke(finalDamage, hitPoint, false, RequiredTool);
            TakeDamage(finalDamage, hitPoint, hitNormal);
        }

        public static string FormatTierName(int tier)
        {
            return tier switch
            {
                1 => "STONE",
                2 => "IRON",
                3 => "OBSIDIAN",
                4 => "ADAMANTITE",
                _ => "WOOD"
            };
        }

        /// <summary>
        /// Pure deterministic formula calculating harvest/mining damage (legacy 3-arg overload defaults to tier 0).
        /// </summary>
        public static float ComputeHarvestDamage(float baseDamage, HarvestToolType usedTool, ResourceDataSO data)
        {
            return ComputeHarvestDamage(baseDamage, usedTool, usedTool == HarvestToolType.None ? -1 : 0, data);
        }

        /// <summary>
        /// Pure deterministic formula enforcing both tool type AND minimum material tier gating.
        /// </summary>
        public static float ComputeHarvestDamage(float baseDamage, HarvestToolType usedTool, int toolTier, ResourceDataSO data)
        {
            if (baseDamage <= 0f) return 0f;
            if (data == null) return baseDamage;

            if (usedTool == data.requiredTool)
            {
                if (toolTier < data.requiredToolTier)
                {
                    return 0f;
                }
                return baseDamage * Mathf.Max(1f, data.toolEfficiencyMultiplier);
            }

            if (data.requireExactTool)
            {
                return 0f;
            }

            return baseDamage * Mathf.Clamp01(data.wrongToolDamageMultiplier);
        }
    }
}