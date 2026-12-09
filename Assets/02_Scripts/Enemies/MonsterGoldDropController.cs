using UnityEngine;
using FindTheLover.Core;
using FindTheLover.Environment;
using FindTheLover.Items;

namespace FindTheLover.Enemies
{
    /// <summary>
    /// Logic Layer: Self-bootstrapping observer subscribing to EnemyAI.OnAnyEnemyDefeated.
    /// Spawns a physical fountain of collectible GoldCoinDrop pickups whenever any enemy falls,
    /// scaling total bounty by enemy max health, Elite rank, and current survival day.
    /// </summary>
    public class MonsterGoldDropController : MonoBehaviour
    {
        public static MonsterGoldDropController Instance { get; private set; }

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
            MonsterGoldDropController existing = FindAnyObjectByType<MonsterGoldDropController>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return;
            }

            GameObject go = new GameObject("MonsterGoldDrop_Controller");
            Instance = go.AddComponent<MonsterGoldDropController>();
        }

        private void OnEnable()
        {
            EnemyAI.OnAnyEnemyDefeated += HandleEnemyDefeated;
        }

        private void OnDisable()
        {
            EnemyAI.OnAnyEnemyDefeated -= HandleEnemyDefeated;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void HandleEnemyDefeated(EnemyAI enemy, Vector3 deathPosition)
        {
            if (enemy == null) return;

            float maxHp = enemy.EnemyData != null ? enemy.EnemyData.maxHealth : 45f;
            int currentDay = DayNightCycleManager.Instance != null ? DayNightCycleManager.Instance.CurrentDay : 1;

            int baselineGold = PlayerGoldWallet.ComputeEnemyGoldReward(maxHp, enemy.IsElite, currentDay);
            int variance = enemy.IsElite ? Random.Range(-3, 5) : Random.Range(-2, 3);
            int totalGold = Mathf.Max(6, baselineGold + variance);

            int coinCount = enemy.IsElite ? Random.Range(4, 6) : Random.Range(2, 4);
            coinCount = Mathf.Min(coinCount, totalGold);

            int remaining = totalGold;
            for (int i = 0; i < coinCount; i++)
            {
                int coinsLeft = coinCount - i;
                int value = (i == coinCount - 1)
                    ? remaining
                    : Mathf.Max(1, remaining / coinsLeft);
                remaining -= value;

                float angle = (i * (360f / coinCount) + Random.Range(-24f, 24f)) * Mathf.Deg2Rad;
                float horizSpeed = Random.Range(1.6f, 3.2f);
                Vector3 velocity = new Vector3(
                    Mathf.Cos(angle) * horizSpeed,
                    Random.Range(4.2f, 6.0f),
                    Mathf.Sin(angle) * horizSpeed);

                Vector3 spawnPos = deathPosition + Vector3.up * 0.55f;
                GoldCoinDrop.SpawnCoin(spawnPos, value, velocity);
            }
        }
    }
}
