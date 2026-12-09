using UnityEngine;
using FindTheLover.Audio.Data;
using FindTheLover.Augments;
using FindTheLover.Augments.Data;
using FindTheLover.Combat;
using FindTheLover.Crafting;
using FindTheLover.Crafting.Data;
using FindTheLover.Enemies;
using FindTheLover.Environment;
using FindTheLover.Items;
using FindTheLover.Player;

namespace FindTheLover.Audio
{
    /// <summary>
    /// Presentation Layer (Observer Bridge): Strictly decoupled event listener connecting
    /// Day/Night Cycle, Melee Combat, Resource Harvesting, Crafting, Inventory Pickups,
    /// TFT Augments, Player Damage, Enemy Defeats, and Soul Flame transitions to AudioManager.
    /// Zero tight coupling inside gameplay logic scripts.
    /// </summary>
    public class GameplayAudioBridge : MonoBehaviour
    {
        public static GameplayAudioBridge Instance { get; private set; }

        private PlayerCombat _playerCombat;
        private HealthSystem _playerHealth;
        private InventorySystem _playerInventory;
        private PlayerTorchController _playerTorch;

        private int _lastTotalInventoryItems;
        private float _lastPickupSfxTime = -10f;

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
            GameObject host = new GameObject("GameplayAudioBridge_Runtime");
            Instance = host.AddComponent<GameplayAudioBridge>();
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
            LocatePlayerSystems();
            SubscribeAllEvents();

            // Start matching island BGM immediately on launch
            if (AudioManager.Instance != null)
            {
                bool isNight = DayNightCycleManager.Instance != null && DayNightCycleManager.Instance.IsNight;
                AudioManager.Instance.CrossfadeToBgm(isNight ? BgmTrack.NightSurvival : BgmTrack.DayIsland, 0.5f);
            }
        }

        private void OnDestroy()
        {
            UnsubscribeAllEvents();
            if (Instance == this) Instance = null;
        }

        private void LocatePlayerSystems()
        {
            GameObject player = GameObject.Find("Quene_Player") ?? GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                _playerCombat = player.GetComponentInChildren<PlayerCombat>() ?? player.GetComponent<PlayerCombat>();
                _playerHealth = player.GetComponentInChildren<HealthSystem>() ?? player.GetComponent<HealthSystem>();
                _playerInventory = player.GetComponentInChildren<InventorySystem>() ?? player.GetComponent<InventorySystem>();
                _playerTorch = player.GetComponentInChildren<PlayerTorchController>() ?? player.GetComponent<PlayerTorchController>();
            }
            else
            {
                _playerCombat = FindAnyObjectByType<PlayerCombat>();
                _playerInventory = FindAnyObjectByType<InventorySystem>();
                _playerTorch = FindAnyObjectByType<PlayerTorchController>();
            }

            _lastTotalInventoryItems = CountAllInventoryItems();
        }

        private void SubscribeAllEvents()
        {
            if (DayNightCycleManager.Instance != null)
            {
                DayNightCycleManager.Instance.OnDayStarted += HandleDayStarted;
                DayNightCycleManager.Instance.OnNightStarted += HandleNightStarted;
            }

            if (_playerCombat != null)
            {
                _playerCombat.OnAttackSwingStarted += HandleAttackSwing;
                _playerCombat.OnEnemyStruck += HandleEnemyStruck;
            }

            if (_playerHealth != null)
            {
                _playerHealth.OnDamaged += HandlePlayerDamaged;
            }

            if (_playerInventory != null)
            {
                _playerInventory.OnInventoryChanged += HandleInventoryChanged;
            }

            if (_playerTorch != null)
            {
                _playerTorch.OnFlameTypeChanged += HandleTorchFlameChanged;
            }

            if (CraftingForge.Instance != null)
            {
                CraftingForge.Instance.OnItemCrafted += HandleItemCrafted;
            }

            if (AugmentManager.Instance != null)
            {
                AugmentManager.Instance.OnAugmentSelected += HandleAugmentSelected;
            }

            ResourceNode.OnAnyResourceHarvested += HandleResourceHarvested;
            EnemyAI.OnAnyEnemyDefeated += HandleEnemyDefeated;
        }

        private void UnsubscribeAllEvents()
        {
            if (DayNightCycleManager.Instance != null)
            {
                DayNightCycleManager.Instance.OnDayStarted -= HandleDayStarted;
                DayNightCycleManager.Instance.OnNightStarted -= HandleNightStarted;
            }

            if (_playerCombat != null)
            {
                _playerCombat.OnAttackSwingStarted -= HandleAttackSwing;
                _playerCombat.OnEnemyStruck -= HandleEnemyStruck;
            }

            if (_playerHealth != null)
            {
                _playerHealth.OnDamaged -= HandlePlayerDamaged;
            }

            if (_playerInventory != null)
            {
                _playerInventory.OnInventoryChanged -= HandleInventoryChanged;
            }

            if (_playerTorch != null)
            {
                _playerTorch.OnFlameTypeChanged -= HandleTorchFlameChanged;
            }

            if (CraftingForge.Instance != null)
            {
                CraftingForge.Instance.OnItemCrafted -= HandleItemCrafted;
            }

            if (AugmentManager.Instance != null)
            {
                AugmentManager.Instance.OnAugmentSelected -= HandleAugmentSelected;
            }

            ResourceNode.OnAnyResourceHarvested -= HandleResourceHarvested;
            EnemyAI.OnAnyEnemyDefeated -= HandleEnemyDefeated;
        }

        private void HandleDayStarted(int day)
        {
            AudioManager.Instance?.CrossfadeToBgm(BgmTrack.DayIsland);
        }

        private void HandleNightStarted(int day)
        {
            AudioManager.Instance?.CrossfadeToBgm(BgmTrack.NightSurvival);
        }

        private void HandleAttackSwing(int comboStep, Vector2 facing)
        {
            AudioManager.Instance?.PlaySfx(SoundEffectId.SwordSwing);
        }

        private void HandleEnemyStruck(IDamageable target, float damage, Vector3 hitPoint)
        {
            bool isFinisher = _playerCombat != null && _playerCombat.CurrentExecutingComboStep >= 3;
            AudioManager.Instance?.PlaySfx(isFinisher ? SoundEffectId.CritImpact : SoundEffectId.HitImpact);
        }

        private void HandleResourceHarvested(float damage, Vector3 hitPoint, bool blocked, HarvestToolType requiredTool)
        {
            if (blocked)
            {
                AudioManager.Instance?.PlaySfx(SoundEffectId.ToolBlocked);
                return;
            }
            AudioManager.Instance?.PlaySfx(requiredTool == HarvestToolType.Pickaxe
                ? SoundEffectId.RockMine
                : SoundEffectId.WoodChop);
        }

        private void HandlePlayerDamaged(Vector3 hitNormal)
        {
            AudioManager.Instance?.PlaySfx(SoundEffectId.PlayerHurt);
        }

        private void HandleEnemyDefeated(EnemyAI enemy, Vector3 pos)
        {
            AudioManager.Instance?.PlaySfx(SoundEffectId.EnemyDefeat);
        }

        private void HandleItemCrafted(CraftingRecipeSO recipe)
        {
            if (recipe != null && recipe.spawnsWorkbenchOnCraft)
            {
                AudioManager.Instance?.PlaySfx(SoundEffectId.WorkbenchBuild);
            }
            else
            {
                AudioManager.Instance?.PlaySfx(SoundEffectId.CraftAnvil);
            }
        }

        private void HandleAugmentSelected(AugmentDataSO augment, int newStack)
        {
            AudioManager.Instance?.PlaySfx(SoundEffectId.AugmentSelect);
        }

        private void HandleTorchFlameChanged(TorchFlameType flame)
        {
            if (flame == TorchFlameType.SoulFlame)
            {
                AudioManager.Instance?.PlaySfx(SoundEffectId.SoulFlameGate);
            }
        }

        private void HandleInventoryChanged()
        {
            int currentTotal = CountAllInventoryItems();
            if (currentTotal > _lastTotalInventoryItems && Time.unscaledTime - _lastPickupSfxTime >= 0.08f)
            {
                _lastPickupSfxTime = Time.unscaledTime;
                AudioManager.Instance?.PlaySfx(SoundEffectId.PickupItem);
            }
            _lastTotalInventoryItems = currentTotal;
        }

        private int CountAllInventoryItems()
        {
            if (_playerInventory == null) return 0;
            int total = 0;
            var slots = _playerInventory.Slots;
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i] != null) total += slots[i].quantity;
            }
            return total;
        }
    }
}
