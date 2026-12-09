using TMPro;
using UnityEngine;
using UnityEngine.UI;
using FindTheLover.CameraSystem;
using FindTheLover.Combat;
using FindTheLover.Core;
using FindTheLover.Crafting;
using FindTheLover.Environment;
using FindTheLover.Items;
using FindTheLover.Player;

namespace FindTheLover.UI
{
    /// <summary>
    /// Presentation & Flow Layer: Full-screen Main Menu displayed on game launch.
    /// Provides New Survival (with deterministic Seed input/randomizer -> triggers Intro Cutscene & Beach Spawn),
    /// Continue (loads saved JSON state and skips cutscene), Controls Guide, and Quit to Desktop.
    /// 100% Standalone Windows 64-bit (.exe) compatible.
    /// </summary>
    public class MainMenuModalUI : MonoBehaviour
    {
        public static MainMenuModalUI Instance { get; private set; }

        [Header("Behavior")]
        [SerializeField] private bool _showOnStart = true;

        [Header("Menu Panels")]
        [SerializeField] private GameObject _menuRootPanel;
        [SerializeField] private GameObject _controlsPanel;

        [Header("Controls & Inputs")]
        [SerializeField] private TMP_InputField _seedInputField;
        [SerializeField] private Button _randomSeedButton;
        [SerializeField] private Button _newSurvivalButton;
        [SerializeField] private Button _continueButton;
        [SerializeField] private TextMeshProUGUI _continueButtonLabel;
        [SerializeField] private Button _controlsButton;
        [SerializeField] private Button _closeControlsButton;
        [SerializeField] private Button _quitButton;
        [SerializeField] private TextMeshProUGUI _statusFooterText;

        private bool _isOpen;
        private Transform _orbitCam;
        private float _menuOrbitAngle;

        public bool IsOpen => _isOpen;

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
            BindButtons();
            if (_controlsPanel != null) _controlsPanel.SetActive(false);

            // Upgrade Main Menu Controls button into the unified Audio + Keyboard/Display Settings entry
            if (_controlsButton != null)
            {
                TextMeshProUGUI ctrlLabel = _controlsButton.GetComponentInChildren<TextMeshProUGUI>();
                if (ctrlLabel != null) ctrlLabel.text = "SETTINGS & CONTROLS";
            }

            // Honor cross-scene launch intent from MenuGame.unity (Scene 0) without showing a duplicate menu
            if (GameLaunchBridge.TryConsumeIntent(out MenuLaunchMode launchMode, out int launchSeed))
            {
                if (_menuRootPanel != null) _menuRootPanel.SetActive(false);
                if (launchMode == MenuLaunchMode.NewSurvival)
                {
                    if (_seedInputField != null) _seedInputField.text = launchSeed.ToString();
                    OnNewSurvivalClicked();
                    return;
                }
                if (launchMode == MenuLaunchMode.ContinueSave)
                {
                    OnContinueClicked();
                    return;
                }
            }

            if (_showOnStart)
            {
                OpenMainMenu();
            }
            else if (_menuRootPanel != null)
            {
                _menuRootPanel.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            UnbindButtons();
            if (Instance == this)
            {
                GameModalState.IsMainMenuOpen = false;
            }
        }

        private void LateUpdate()
        {
            if (!_isOpen) return;

            // Gentle scenic live island camera orbit behind the translucent Main Menu
            if (_orbitCam == null && Camera.main != null) _orbitCam = Camera.main.transform;
            if (_orbitCam != null)
            {
                _menuOrbitAngle += Time.unscaledDeltaTime * 6.5f;
                float rad = _menuOrbitAngle * Mathf.Deg2Rad;
                Vector3 beachFocus = new Vector3(0f, 8.5f, -72f);
                Vector3 camPos = beachFocus + new Vector3(Mathf.Sin(rad) * 26f, 11.5f, -Mathf.Cos(rad) * 26f);
                _orbitCam.position = camPos;
                _orbitCam.LookAt(beachFocus);
            }
        }

        public void OpenMainMenu()
        {
            _isOpen = true;
            GameModalState.IsMainMenuOpen = true;
            if (_menuRootPanel != null) _menuRootPanel.SetActive(true);
            if (_controlsPanel != null) _controlsPanel.SetActive(false);

            SetGameplayControlsEnabled(false);
            SetGameplayHudVisible(false);
            RefreshContinueAvailability();

            if (_seedInputField != null && string.IsNullOrWhiteSpace(_seedInputField.text))
            {
                int currentSeed = SeededWorldTerrainManager.Instance != null ? SeededWorldTerrainManager.Instance.WorldSeed : 20261119;
                _seedInputField.text = currentSeed.ToString();
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void CloseMainMenu()
        {
            _isOpen = false;
            GameModalState.IsMainMenuOpen = false;
            if (_menuRootPanel != null) _menuRootPanel.SetActive(false);
            if (_controlsPanel != null) _controlsPanel.SetActive(false);
        }

        /// <summary>
        /// Pure deterministic parser converting optional Seed input text into a positive world seed integer.
        /// </summary>
        public static int ParseOrGenerateSeed(string rawText, int fallbackSeed)
        {
            if (!string.IsNullOrWhiteSpace(rawText))
            {
                string trimmed = rawText.Trim();
                if (int.TryParse(trimmed, out int parsed) && parsed != 0)
                {
                    return Mathf.Abs(parsed);
                }

                // Deterministic string hash for custom word seeds (e.g. "QUENE")
                unchecked
                {
                    int hash = 23;
                    for (int i = 0; i < trimmed.Length; i++)
                    {
                        hash = hash * 31 + trimmed[i];
                    }
                    int positive = Mathf.Abs(hash % 9999999);
                    return positive > 0 ? positive : 20261119;
                }
            }

            return fallbackSeed > 0 ? fallbackSeed : 20261119;
        }

        private void OnNewSurvivalClicked()
        {
            int fallbackSeed = SeededWorldTerrainManager.Instance != null ? SeededWorldTerrainManager.Instance.WorldSeed : 20261119;
            int chosenSeed = ParseOrGenerateSeed(_seedInputField != null ? _seedInputField.text : "", fallbackSeed);

            if (SeededWorldTerrainManager.Instance != null && SeededWorldTerrainManager.Instance.WorldSeed != chosenSeed)
            {
                SeededWorldTerrainManager.Instance.GenerateWorldWithSeed(chosenSeed);
            }

            if (GameDataManager.Instance != null && GameDataManager.Instance.CurrentData != null)
            {
                GameDataManager.Instance.CurrentData.world.hasCompletedIntroCutscene = false;
            }

            // Muck-Style Bare-Handed New Survival Reset (Slots 1-4 empty, fresh inventory, fresh beach forageables)
            PrepareBareHandedNewSurvival(chosenSeed);

            CloseMainMenu();

            // Hand off directly to the 3-part English Opening Cutscene & Southern Beach Spawn!
            var cutscene = IntroCutsceneController.Instance ?? Object.FindAnyObjectByType<IntroCutsceneController>(FindObjectsInactive.Include);
            if (cutscene != null)
            {
                cutscene.PlayIntroCutscene();
            }
            else
            {
                SetGameplayHudVisible(true);
                SetGameplayControlsEnabled(true);
                bool freeCursor = CameraLookController.IsFixedDioramaActive;
                Cursor.lockState = freeCursor ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = freeCursor;
            }
        }

        private void OnContinueClicked()
        {
            if (GameDataManager.Instance == null || !GameDataManager.Instance.HasSave())
            {
                if (_statusFooterText != null) _statusFooterText.text = "<color=#FFAA55>No saved journey found yet — start a New Survival!</color>";
                return;
            }

            CloseMainMenu();
            GameDataManager.Instance.LoadFromDisk();
            if (GameDataManager.Instance.CurrentData != null)
            {
                GameDataManager.Instance.CurrentData.world.hasCompletedIntroCutscene = true;
            }

            SetGameplayHudVisible(true);
            SetGameplayControlsEnabled(true);
            bool freeCursor = CameraLookController.IsFixedDioramaActive;
            Cursor.lockState = freeCursor ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = freeCursor;
        }

        private void OnRandomSeedClicked()
        {
            int rnd = UnityEngine.Random.Range(100000, 9999999);
            if (_seedInputField != null) _seedInputField.text = rnd.ToString();
        }

        public static void PrepareBareHandedNewSurvival(int worldSeed)
        {
            PlayerHotbarController hotbar = Object.FindAnyObjectByType<PlayerHotbarController>(FindObjectsInactive.Include);
            if (hotbar != null)
            {
                hotbar.ClearAllEquipmentSlotsForNewSurvival();
            }

            InventorySystem inv = hotbar != null
                ? hotbar.GetComponent<InventorySystem>()
                : Object.FindAnyObjectByType<InventorySystem>(FindObjectsInactive.Include);
            if (inv != null)
            {
                inv.ClearAndLoadSlots(null);
            }

            HealthSystem hp = hotbar != null
                ? hotbar.GetComponent<HealthSystem>()
                : Object.FindAnyObjectByType<HealthSystem>(FindObjectsInactive.Include);
            if (hp != null)
            {
                hp.SetMaxHealth(hp.MaxHealth, resetCurrentHealth: true);
            }

            if (DayNightCycleManager.Instance != null)
            {
                DayNightCycleManager.Instance.RestoreCycleState(1, 0.25f);
            }

            PlayerGoldWallet.EnsureInstance().ResetForNewSurvival();

            WorkbenchStation.ClearAllRuntimeWorkbenches();
            FurnaceStation.ClearAllRuntimeFurnaces();
            CampfireSanctuary.ClearAllRuntimeCampfires();
            GroundForageSpawner.EnsureBootstrapped();
            if (GroundForageSpawner.Instance != null)
            {
                GroundForageSpawner.Instance.RespawnForageables(worldSeed);
            }
            if (ObjectiveTrackerUI.Instance != null)
            {
                ObjectiveTrackerUI.Instance.ResetMilestonesForNewSurvival();
            }
        }

        private void OnToggleControlsClicked()
        {
            SettingsModalUI.OpenSettings();
        }

        private void OnQuitClicked()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void RefreshContinueAvailability()
        {
            bool hasSave = GameDataManager.Instance != null && GameDataManager.Instance.HasSave();
            if (_continueButton != null) _continueButton.interactable = hasSave;
            if (_continueButtonLabel != null)
            {
                _continueButtonLabel.text = hasSave ? "CONTINUE JOURNEY" : "CONTINUE  (NO SAVE)";
                _continueButtonLabel.color = hasSave ? Color.white : new Color(0.65f, 0.68f, 0.75f, 0.75f);
            }
            if (_statusFooterText != null)
            {
                _statusFooterText.text = "v1.0 Singleplayer Edition  |  Survive 20 Nights & Rekindle the Ancient Flames";
            }
        }

        public static void SetGameplayControlsEnabled(bool enabled)
        {
            var loco = Object.FindAnyObjectByType<PlayerLocomotion.PlayerLocomotion>();
            if (loco != null) loco.enabled = enabled;

            var combat = Object.FindAnyObjectByType<PlayerCombat>();
            if (combat != null) combat.enabled = enabled;

            var camLook = Object.FindAnyObjectByType<CameraLookController>();
            if (camLook != null) camLook.enabled = enabled;

            var hotbar = Object.FindAnyObjectByType<FindTheLover.Player.PlayerHotbarController>();
            if (hotbar != null) hotbar.enabled = enabled;
        }

        public static void SetGameplayHudVisible(bool visible)
        {
            GameObject hudCanvas = GameObject.Find("HUD_Canvas");
            if (hudCanvas == null) return;

            string[] hudChildren = { "SurvivalHUD_Panel", "Hotbar_Panel", "WoodCounter", "InventoryHUD" };
            for (int i = 0; i < hudCanvas.transform.childCount; i++)
            {
                Transform ch = hudCanvas.transform.GetChild(i);
                string n = ch.name;
                if (n == "MainMenu_Root" || n == "IntroCutscene_Root" || n == "SurvivalFlowUI_Root" ||
                    n == "CraftingModal_Root" || n == "AugmentSelectionModal_Root" || n == "InteractPrompt_Root" ||
                    n == "SettingsModal_Root" || n == "SmeltingModal_Root")
                {
                    continue;
                }
                ch.gameObject.SetActive(visible);
            }
        }

        private void BindButtons()
        {
            if (_newSurvivalButton != null) _newSurvivalButton.onClick.AddListener(OnNewSurvivalClicked);
            if (_continueButton != null) _continueButton.onClick.AddListener(OnContinueClicked);
            if (_randomSeedButton != null) _randomSeedButton.onClick.AddListener(OnRandomSeedClicked);
            if (_controlsButton != null) _controlsButton.onClick.AddListener(OnToggleControlsClicked);
            if (_closeControlsButton != null) _closeControlsButton.onClick.AddListener(OnToggleControlsClicked);
            if (_quitButton != null) _quitButton.onClick.AddListener(OnQuitClicked);
        }

        private void UnbindButtons()
        {
            if (_newSurvivalButton != null) _newSurvivalButton.onClick.RemoveListener(OnNewSurvivalClicked);
            if (_continueButton != null) _continueButton.onClick.RemoveListener(OnContinueClicked);
            if (_randomSeedButton != null) _randomSeedButton.onClick.RemoveListener(OnRandomSeedClicked);
            if (_controlsButton != null) _controlsButton.onClick.RemoveListener(OnToggleControlsClicked);
            if (_closeControlsButton != null) _closeControlsButton.onClick.RemoveListener(OnToggleControlsClicked);
            if (_quitButton != null) _quitButton.onClick.RemoveListener(OnQuitClicked);
        }
    }
}
