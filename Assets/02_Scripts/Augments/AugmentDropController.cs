using UnityEngine;
using FindTheLover.Augments.Data;
using FindTheLover.Enemies;
using FindTheLover.Environment;

namespace FindTheLover.Augments
{
    /// <summary>
    /// Logic Layer: Event-Driven Augment Orb spawner subscribing to EnemyAI.OnAnyEnemyDefeated.
    /// Drops probabilistic Augment Orbs (15% normal enemies, 45% Elite night raiders) to pair with the Gold Economy.
    /// </summary>
    public class AugmentDropController : MonoBehaviour
    {
        public const float DefaultStandardDropChance = 0.15f;
        public const float DefaultEliteDropChance = 0.45f;

        [Header("Drop Prefab")]
        [Tooltip("Collectible AugmentOrb prefab spawned at defeated enemy positions.")]
        [SerializeField] private AugmentOrb _augmentOrbPrefab;

        [Header("Drop Probabilities")]
        [Tooltip("Drop chance (0..1) when defeating a standard enemy (default: 15%).")]
        [Range(0f, 1f)] [SerializeField] private float _standardEnemyDropChance = DefaultStandardDropChance;

        [Tooltip("Drop chance (0..1) when defeating an Elite night raider (default: 45%).")]
        [Range(0f, 1f)] [SerializeField] private float _eliteEnemyDropChance = DefaultEliteDropChance;

        [Tooltip("Vertical spawn elevation above the defeated enemy's ground point.")]
        [SerializeField] private float _dropHeightOffset = 0.9f;

        private void OnEnable()
        {
            EnemyAI.OnAnyEnemyDefeated += HandleEnemyDefeated;
        }

        private void OnDisable()
        {
            EnemyAI.OnAnyEnemyDefeated -= HandleEnemyDefeated;
        }

        /// <summary>
        /// Pure deterministic drop-roll check for unit testing and runtime orb spawning.
        /// Returns true when <paramref name="roll01"/> is strictly below the applicable chance threshold.
        /// </summary>
        public static bool ShouldDropAugmentOrb(
            bool isElite,
            float roll01,
            float standardChance = DefaultStandardDropChance,
            float eliteChance = DefaultEliteDropChance)
        {
            float threshold = Mathf.Clamp01(isElite ? eliteChance : standardChance);
            if (threshold <= 0f) return false;
            if (threshold >= 1f) return true;
            return Mathf.Clamp01(roll01) < threshold;
        }

        /// <summary>
        /// Determines the guaranteed minimum tier dropped based on enemy rank and current survival day.
        /// </summary>
        public static AugmentTier DetermineDropTier(bool isElite, int currentDay, bool isCalamityNight)
        {
            if (isElite && (isCalamityNight || currentDay >= 10))
            {
                return AugmentTier.Gold;
            }

            if (isElite || currentDay >= 5)
            {
                return AugmentTier.Silver;
            }

            return AugmentTier.Bronze;
        }

        private void HandleEnemyDefeated(EnemyAI enemy, Vector3 deathPosition)
        {
            if (_augmentOrbPrefab == null || enemy == null) return;

            bool isElite = enemy.IsElite;
            if (!ShouldDropAugmentOrb(isElite, Random.value, _standardEnemyDropChance, _eliteEnemyDropChance)) return;

            int currentDay = DayNightCycleManager.Instance != null ? DayNightCycleManager.Instance.CurrentDay : 1;
            bool isCalamity = NightRaidDirector.Instance != null && NightRaidDirector.Instance.IsCalamityNight;

            AugmentTier dropTier = DetermineDropTier(isElite, currentDay, isCalamity);
            Vector3 spawnPos = deathPosition + Vector3.up * _dropHeightOffset;

            AugmentOrb orb = Instantiate(_augmentOrbPrefab, spawnPos, Quaternion.identity);
            orb.InitializeTier(dropTier);

            Debug.Log($"<color=#FFD700>[AugmentDropController]</color> Dropped [{dropTier}] Augment Orb from {enemy.name}!");
        }
    }
}
