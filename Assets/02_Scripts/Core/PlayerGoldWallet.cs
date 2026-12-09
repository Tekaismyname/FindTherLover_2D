using System;
using UnityEngine;
using FindTheLover.Augments.Data;

namespace FindTheLover.Core
{
    /// <summary>
    /// Logic Layer: Central Singleplayer Gold Economy & Campfire Revive Ledger (Single Source of Truth).
    /// Manages Quene's gold balance, Augment tier pricing, monster bounty formulas, and the
    /// 1-time Free -> Escalating Paid Campfire Revive system.
    /// Designed with clean public events & methods so future Merchant NPCs can plug in directly.
    /// </summary>
    public class PlayerGoldWallet : MonoBehaviour
    {
        public static PlayerGoldWallet Instance { get; private set; }

        public const int DefaultFreeRevives = 1;
        public const int BronzeAugmentCost = 25;
        public const int SilverAugmentCost = 55;
        public const int GoldAugmentCost = 100;

        public const int BasePaidReviveCost = 30;
        public const int PaidReviveStepCost = 35;
        public const int PaidReviveDayMultiplier = 10;

        [Header("Live Economy State (Read-Only in Inspector)")]
        [SerializeField] private int _currentGold;
        [SerializeField] private int _freeRevivesRemaining = DefaultFreeRevives;
        [SerializeField] private int _paidReviveCount;

        /// <summary>Broadcast whenever gold changes: (newBalance, delta).</summary>
        public event Action<int, int> OnGoldChanged;

        /// <summary>Broadcast whenever free/paid revive counters change: (freeRevivesRemaining, paidReviveCount).</summary>
        public event Action<int, int> OnReviveStateChanged;

        public int CurrentGold => _currentGold;
        public int FreeRevivesRemaining => _freeRevivesRemaining;
        public int PaidReviveCount => _paidReviveCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            EnsureInstance();
        }

        /// <summary>
        /// Guarantees a live PlayerGoldWallet instance exists at runtime without requiring manual scene wiring.
        /// </summary>
        public static PlayerGoldWallet EnsureInstance()
        {
            if (Instance != null) return Instance;

            PlayerGoldWallet existing = FindAnyObjectByType<PlayerGoldWallet>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return Instance;
            }

            GameObject go = new GameObject("PlayerGoldWallet_Manager");
            Instance = go.AddComponent<PlayerGoldWallet>();
            return Instance;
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

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>
        /// Pure pricing helper returning the Gold required to claim a TFT Augment of the given rarity tier.
        /// </summary>
        public static int GetAugmentCost(AugmentTier tier)
        {
            return tier switch
            {
                AugmentTier.Silver => SilverAugmentCost,
                AugmentTier.Gold => GoldAugmentCost,
                _ => BronzeAugmentCost
            };
        }

        /// <summary>
        /// Pure pricing formula for Campfire Revives:
        /// First death is FREE (0G) while freeRevivesRemaining > 0; subsequent revives scale with both
        /// prior paid revives and current survival day: 30 + (paidReviveCount * 35) + (currentDay * 10).
        /// </summary>
        public static int ComputeNextReviveCost(int freeRevivesRemaining, int paidReviveCount, int currentDay)
        {
            if (freeRevivesRemaining > 0) return 0;

            int safePaid = Mathf.Max(0, paidReviveCount);
            int safeDay = Mathf.Max(1, currentDay);
            return BasePaidReviveCost + (safePaid * PaidReviveStepCost) + (safeDay * PaidReviveDayMultiplier);
        }

        /// <summary>
        /// Pure bounty formula determining baseline Gold dropped by a defeated monster based on
        /// its EnemyDataSO max health, Elite status, and current survival day.
        /// </summary>
        public static int ComputeEnemyGoldReward(float enemyMaxHealth, bool isElite, int currentDay)
        {
            int baseGold;
            if (enemyMaxHealth >= 120f)
            {
                baseGold = 22;
            }
            else if (enemyMaxHealth >= 65f)
            {
                baseGold = 16;
            }
            else
            {
                baseGold = 12;
            }

            int dayBonus = Mathf.Clamp((Mathf.Max(1, currentDay) - 1) / 3, 0, 6);
            int total = baseGold + dayBonus;
            if (isElite)
            {
                total = Mathf.RoundToInt(total * 2.2f);
            }

            return Mathf.Max(6, total);
        }

        /// <summary>
        /// Adds a positive amount of Gold to Quene's wallet and notifies all listeners (HUD, Save Manager).
        /// </summary>
        public void AddGold(int amount)
        {
            if (amount <= 0) return;

            _currentGold += amount;
            OnGoldChanged?.Invoke(_currentGold, amount);
        }

        /// <summary>
        /// Returns true if Quene holds at least <paramref name="cost"/> Gold (0 cost is always affordable).
        /// </summary>
        public bool CanAfford(int cost)
        {
            if (cost <= 0) return true;
            return _currentGold >= cost;
        }

        /// <summary>
        /// Atomically deducts <paramref name="cost"/> Gold if affordable; returns false with zero mutation if insufficient.
        /// </summary>
        public bool TrySpendGold(int cost)
        {
            if (cost < 0) return false;
            if (cost == 0) return true;
            if (_currentGold < cost) return false;

            _currentGold -= cost;
            OnGoldChanged?.Invoke(_currentGold, -cost);
            return true;
        }

        /// <summary>
        /// Returns the Gold cost of Quene's next Campfire Revive on <paramref name="currentDay"/> (0 if free revive remains).
        /// </summary>
        public int GetNextReviveCost(int currentDay)
        {
            return ComputeNextReviveCost(_freeRevivesRemaining, _paidReviveCount, currentDay);
        }

        /// <summary>
        /// Returns true if Quene can revive at the Campfire (either via free revive or by paying Gold).
        /// </summary>
        public bool CanReviveAtCampfire(int currentDay)
        {
            return CanAfford(GetNextReviveCost(currentDay));
        }

        /// <summary>
        /// Consumes either the 1-time Free Campfire Revive or deducts the escalating Paid Revive Gold fee.
        /// </summary>
        public bool TryConsumeRevive(int currentDay, out int spentGold)
        {
            spentGold = 0;

            if (_freeRevivesRemaining > 0)
            {
                _freeRevivesRemaining--;
                OnReviveStateChanged?.Invoke(_freeRevivesRemaining, _paidReviveCount);
                return true;
            }

            int cost = ComputeNextReviveCost(0, _paidReviveCount, currentDay);
            if (!TrySpendGold(cost))
            {
                return false;
            }

            spentGold = cost;
            _paidReviveCount++;
            OnReviveStateChanged?.Invoke(_freeRevivesRemaining, _paidReviveCount);
            return true;
        }

        /// <summary>
        /// Resets Gold and Revive charges cleanly for a fresh New Survival playthrough.
        /// </summary>
        public void ResetForNewSurvival()
        {
            RestoreState(0, DefaultFreeRevives, 0);
        }

        /// <summary>
        /// Restores persisted Gold and Revive counters from JSON save data.
        /// </summary>
        public void RestoreState(int gold, int freeRevivesRemaining, int paidReviveCount)
        {
            int prevGold = _currentGold;
            _currentGold = Mathf.Max(0, gold);
            _freeRevivesRemaining = Mathf.Max(0, freeRevivesRemaining);
            _paidReviveCount = Mathf.Max(0, paidReviveCount);

            OnGoldChanged?.Invoke(_currentGold, _currentGold - prevGold);
            OnReviveStateChanged?.Invoke(_freeRevivesRemaining, _paidReviveCount);
        }
    }
}
