using System;
using UnityEngine;
using FindTheLover.Equipment.Data;
using FindTherLover.Player;

namespace FindTheLover.Player
{
    /// <summary>
    /// Represents the current flame state of the player's survival torch/lantern.
    /// </summary>
    public enum TorchFlameType
    {
        Unlit = 0,       // Torch is extinguished, offers no protection against poison gas
        NormalFlame = 1, // Warm orange flame, protects against poison gas
        SoulFlame = 2    // Mystical cyan flame, protects against poison gas AND burns Thorn Barriers
    }

    /// <summary>
    /// Logic & Presentation Layer: Manages the burn decay of the player's torch (55s balanced for Zone 2),
    /// flame type transitions (Normal vs Soul Flame), and dynamic light/color feedback strictly scoped
    /// to the equipped Torch visual (never tinting Sword, Axe, or Pickaxe sprites).
    /// </summary>
    public class PlayerTorchController : MonoBehaviour
    {
        [Header("Torch Decay Configuration")]
        [Tooltip("Maximum burn duration in seconds when fully lit (balanced at 55s for 115m Zone 2 relay)")]
        [SerializeField] private float maxBurnDuration = 55.0f;

        [Tooltip("Whether the torch starts lit when entering the scene")]
        [SerializeField] private bool startLit = true;

        [Header("Light Visual Feedback")]
        [Tooltip("Maximum intensity of the torch point light when fuel is full")]
        [SerializeField] private float maxLightIntensity = 2.2f;

        [Tooltip("Minimum intensity right before the torch extinguishes")]
        [SerializeField] private float minLightIntensity = 0.4f;

        [Tooltip("Warm orange color for Normal Flame")]
        [SerializeField] private Color normalFlameColor = new Color(1.0f, 0.65f, 0.2f, 1.0f);

        [Tooltip("Mystical cyan color for Soul Flame")]
        [SerializeField] private Color soulFlameColor = new Color(0.15f, 0.95f, 1.0f, 1.0f);

        // Runtime state
        private TorchFlameType _currentFlameType = TorchFlameType.Unlit;
        private float _remainingBurnTime = 0f;
        private float _baseMaxBurnDuration = 55.0f;
        private Light _torchLight;
        private SpriteRenderer _torchSpriteRenderer;
        private PlayerEquipment _playerEquipment;

        private void Awake()
        {
            // Ensure legacy serialized 40s scenes receive the balanced 55s Zone 2 minimum
            if (maxBurnDuration < 55f) maxBurnDuration = 55f;
            _baseMaxBurnDuration = maxBurnDuration;
            _playerEquipment = GetComponent<PlayerEquipment>();
        }

        private void OnEnable()
        {
            if (_playerEquipment != null)
            {
                _playerEquipment.OnEquipmentChanged += HandleEquipmentChanged;
            }
        }

        private void OnDisable()
        {
            if (_playerEquipment != null)
            {
                _playerEquipment.OnEquipmentChanged -= HandleEquipmentChanged;
            }
        }

        private void HandleEquipmentChanged(EquipmentItemDataSO newEquip)
        {
            // Invalidate cached socket references so switching to Sword/Axe/Pickaxe NEVER inherits torch tint!
            _torchLight = null;
            _torchSpriteRenderer = null;
            RefreshSocketVisualReferences();
            UpdateVisualFeedback();
        }

        /// <summary>
        /// Scales the torch maximum burn duration based on survival augments (e.g., Eternal Wick x2).
        /// </summary>
        public void SetBurnDurationMultiplier(float multiplier)
        {
            float clamped = Mathf.Clamp(multiplier, 0.5f, 4.0f);
            float ratio = NormalizedFuel;
            maxBurnDuration = _baseMaxBurnDuration * clamped;
            if (IsFlameActive)
            {
                _remainingBurnTime = maxBurnDuration * ratio;
                OnTorchFuelChanged?.Invoke(_remainingBurnTime, maxBurnDuration);
            }
        }

        // Events for UI HUD & Puzzle feedback
        public event Action<float, float> OnTorchFuelChanged;
        public event Action<TorchFlameType> OnFlameTypeChanged;
        public event Action OnTorchExtinguished;

        public TorchFlameType CurrentFlameType => _currentFlameType;
        public float RemainingBurnTime => _remainingBurnTime;
        public float MaxBurnDuration => maxBurnDuration;
        public float NormalizedFuel => maxBurnDuration > 0f ? Mathf.Clamp01(_remainingBurnTime / maxBurnDuration) : 0f;
        public bool IsFlameActive => _currentFlameType != TorchFlameType.Unlit && _remainingBurnTime > 0f;
        public bool HasSoulFlame => _currentFlameType == TorchFlameType.SoulFlame && _remainingBurnTime > 0f;

        private void Start()
        {
            RefreshSocketVisualReferences();

            if (startLit)
            {
                IgniteNormalFlame();
            }
            else
            {
                ExtinguishTorch();
            }
        }

        private void Update()
        {
            // Never burn torch fuel while player is in Main Menu, Intro Cutscene, Pause Menu, or Game Over
            if (FindTheLover.UI.GameModalState.IsWorldClockPaused) return;

            // Automatically refill torch when standing inside the main Campfire Sanctuary
            if (Environment.CampfireSanctuary.Instance != null &&
                Environment.CampfireSanctuary.Instance.IsPositionInSanctuary(transform.position))
            {
                if (_currentFlameType == TorchFlameType.Unlit)
                {
                    IgniteNormalFlame();
                }
                else if (_remainingBurnTime < maxBurnDuration)
                {
                    _remainingBurnTime = maxBurnDuration;
                    OnTorchFuelChanged?.Invoke(_remainingBurnTime, maxBurnDuration);
                }
                UpdateVisualFeedback();
                return;
            }

            if (!IsFlameActive) return;

            // Burn fuel down over real time
            _remainingBurnTime = Mathf.Max(0f, _remainingBurnTime - Time.deltaTime);
            OnTorchFuelChanged?.Invoke(_remainingBurnTime, maxBurnDuration);

            UpdateVisualFeedback();

            if (_remainingBurnTime <= 0f)
            {
                ExtinguishTorch();
            }
        }

        /// <summary>
        /// Ignites or refills the torch with a standard warm survival flame (40s).
        /// </summary>
        public void IgniteNormalFlame()
        {
            RefreshSocketVisualReferences();
            _remainingBurnTime = maxBurnDuration;

            if (_currentFlameType != TorchFlameType.SoulFlame)
            {
                _currentFlameType = TorchFlameType.NormalFlame;
                OnFlameTypeChanged?.Invoke(_currentFlameType);
            }

            UpdateVisualFeedback();
            OnTorchFuelChanged?.Invoke(_remainingBurnTime, maxBurnDuration);
            Debug.Log($"[PlayerTorchController] Torch ignited with {_currentFlameType}! Fuel: {_remainingBurnTime}s");
        }

        /// <summary>
        /// Imbues the player's torch with the mystical cyan Soul Flame and refills duration to 40s.
        /// </summary>
        public void IgniteSoulFlame()
        {
            RefreshSocketVisualReferences();
            _remainingBurnTime = maxBurnDuration;
            _currentFlameType = TorchFlameType.SoulFlame;

            UpdateVisualFeedback();
            OnFlameTypeChanged?.Invoke(_currentFlameType);
            OnTorchFuelChanged?.Invoke(_remainingBurnTime, maxBurnDuration);
            Debug.Log("<color=cyan>[PlayerTorchController] SOUL FLAME ACQUIRED! Ready to burn the Thorn Barrier!</color>");
        }

        /// <summary>
        /// Restores exact torch flame type and remaining burn duration from GameData.
        /// </summary>
        public void RestoreTorchState(TorchFlameType flameType, float remainingFuel)
        {
            RefreshSocketVisualReferences();
            _currentFlameType = flameType;
            _remainingBurnTime = Mathf.Clamp(remainingFuel, 0f, maxBurnDuration);
            if (_remainingBurnTime <= 0f)
            {
                _currentFlameType = TorchFlameType.Unlit;
            }

            UpdateVisualFeedback();
            OnFlameTypeChanged?.Invoke(_currentFlameType);
            OnTorchFuelChanged?.Invoke(_remainingBurnTime, maxBurnDuration);
        }

        /// <summary>
        /// Completely extinguishes the torch when fuel runs out or doused.
        /// </summary>
        public void ExtinguishTorch()
        {
            RefreshSocketVisualReferences();
            _remainingBurnTime = 0f;
            _currentFlameType = TorchFlameType.Unlit;

            UpdateVisualFeedback();
            OnFlameTypeChanged?.Invoke(_currentFlameType);
            OnTorchExtinguished?.Invoke();
            Debug.Log("<color=orange>[PlayerTorchController] Torch has burned out! Beware of poison gas!</color>");
        }

        /// <summary>
        /// Locates the Point Light and SpriteRenderer strictly when the Torch equipment is actively held,
        /// preventing torch tinting from ever overwriting Sword, Axe, or Pickaxe material colors!
        /// </summary>
        private void RefreshSocketVisualReferences()
        {
            bool isHoldingTorch = _playerEquipment == null || _playerEquipment.CurrentEquipmentType == EquipmentType.Torch;
            if (!isHoldingTorch)
            {
                _torchSpriteRenderer = null;
                return;
            }

            if (_torchLight != null && _torchSpriteRenderer != null) return;

            Transform belt = transform.Find("Belt_Socket");
            if (belt != null)
            {
                _torchLight = belt.GetComponentInChildren<Light>(true);
                _torchSpriteRenderer = belt.GetComponentInChildren<SpriteRenderer>(true);
            }
            else
            {
                _torchLight = GetComponentInChildren<Light>(true);
            }
        }

        private void UpdateVisualFeedback()
        {
            RefreshSocketVisualReferences();

            bool lit = IsFlameActive;
            bool isHoldingTorch = _playerEquipment == null || _playerEquipment.CurrentEquipmentType == EquipmentType.Torch;
            Color targetColor = (_currentFlameType == TorchFlameType.SoulFlame) ? soulFlameColor : normalFlameColor;

            if (_torchLight != null)
            {
                _torchLight.enabled = lit;
                if (lit)
                {
                    _torchLight.color = targetColor;
                    float baseIntensity = Mathf.Lerp(minLightIntensity, maxLightIntensity, NormalizedFuel);
                    float flicker = Mathf.PingPong(Time.time * 3.0f, 0.25f);
                    _torchLight.intensity = baseIntensity + flicker;
                }
            }

            // Strictly tint sprite ONLY when the active Belt_Socket item is actually the Torch
            if (isHoldingTorch && _torchSpriteRenderer != null)
            {
                _torchSpriteRenderer.color = lit ? targetColor : new Color(0.42f, 0.42f, 0.42f, 1.0f);
            }
        }
    }
}
