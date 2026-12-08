using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using FindTheLover.Augments;
using FindTheLover.Combat;
using FindTheLover.Core;
using FindTheLover.Environment;
using FindTheLover.Player;

namespace FindTheLover.UI
{
    /// <summary>
    /// Presentation Layer: Singleplayer v1.0 Survival Flow Controller managing:
    /// 1. Pause Menu toggled via ESC (Resume, Save JSON, Load JSON, Quit to Desktop).
    /// 2. Game Over / Campfire Respawn modal triggered upon player death (if Immortal Bond did not revive).
    /// 100% Standalone Windows 64-bit (.exe) compatible.
    /// </summary>
    public class SurvivalFlowModalUI : MonoBehaviour
    {
        [Header("Pause Menu References")]
        [SerializeField] private GameObject _pauseBackdrop;
        [SerializeField] private TextMeshProUGUI _pauseStatsText;
        [SerializeField] private TextMeshProUGUI _pauseFeedbackText;
        [SerializeField] private Button _resumeButton;
        [SerializeField] private Button _saveGameButton;
        [SerializeField] private Button _loadGameButton;
        [SerializeField] private Button _pauseQuitButton;

        [Header("Game Over / Respawn References")]
        [SerializeField] private GameObject _gameOverBackdrop;
        [SerializeField] private TextMeshProUGUI _gameOverStatsText;
        [SerializeField] private Button _respawnCampfireButton;
        [SerializeField] private Button _gameOverLoadButton;
        [SerializeField] private Button _gameOverQuitButton;

        private HealthSystem _playerHealth;
        private PlayerRespawnController _respawnController;
        private Button _pauseSettingsButton;

        private bool _isPaused;
        private bool _isGameOverOpen;
        private CursorLockMode _prevCursorLock;
        private bool _prevCursorVisible;

        public bool IsPaused => _isPaused;
        public bool IsGameOverOpen => _isGameOverOpen;

        private void Start()
        {
            if (_pauseBackdrop != null) _pauseBackdrop.SetActive(false);
            if (_gameOverBackdrop != null) _gameOverBackdrop.SetActive(false);
            if (_pauseFeedbackText != null) _pauseFeedbackText.text = string.Empty;

            BindButtons();
            EnsurePauseSettingsButton();
            LocatePlayerSystems();
        }

        private void EnsurePauseSettingsButton()
        {
            if (_pauseSettingsButton != null || _pauseQuitButton == null) return;

            Transform parent = _pauseQuitButton.transform.parent;
            if (parent == null) return;

            // Clone Quit button styling so Settings matches the Pause Menu aesthetic cleanly
            GameObject clone = Instantiate(_pauseQuitButton.gameObject, parent);
            clone.name = "Pause_Settings_Button";
            clone.transform.SetSiblingIndex(_pauseQuitButton.transform.GetSiblingIndex());

            // Offset cleanly if Pause card uses anchored positioning instead of a LayoutGroup
            if (parent.GetComponent<VerticalLayoutGroup>() == null)
            {
                RectTransform quitRt = _pauseQuitButton.GetComponent<RectTransform>();
                RectTransform setRt = clone.GetComponent<RectTransform>();
                if (quitRt != null && setRt != null)
                {
                    setRt.anchoredPosition = quitRt.anchoredPosition;
                    quitRt.anchoredPosition = quitRt.anchoredPosition + new Vector2(0f, -52f);
                }
            }

            Image img = clone.GetComponent<Image>();
            if (img != null) img.color = new Color(0.20f, 0.42f, 0.68f, 1f);

            TextMeshProUGUI lbl = clone.GetComponentInChildren<TextMeshProUGUI>();
            if (lbl != null) lbl.text = "SETTINGS  (AUDIO & CONTROLS)";

            _pauseSettingsButton = clone.GetComponent<Button>();
            if (_pauseSettingsButton != null)
            {
                _pauseSettingsButton.onClick.RemoveAllListeners();
                _pauseSettingsButton.onClick.AddListener(OnPauseSettingsClicked);
            }
        }

        private void OnPauseSettingsClicked()
        {
            SettingsModalUI.OpenSettings();
        }

        private void OnDestroy()
        {
            UnbindButtons();
            if (_pauseSettingsButton != null) _pauseSettingsButton.onClick.RemoveListener(OnPauseSettingsClicked);
            if (_playerHealth != null) _playerHealth.OnDeath -= HandlePlayerDeath;
            if (_isPaused || _isGameOverOpen) Time.timeScale = 1f;
            GameModalState.IsPauseMenuOpen = false;
            GameModalState.IsGameOverOpen = false;
        }

        private void Update()
        {
            if (_isGameOverOpen) return;
            if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
            if (GameModalState.LastEscapeConsumedFrame == Time.frameCount) return;

            // Do not open Pause Menu on top of Main Menu, Intro Cutscene, Crafting Forge, or TFT Augment Selection
            if (!GameModalState.CanOpenPauseMenu()) return;

            if (_isPaused) ResumeGame();
            else OpenPauseMenu();
        }

        public void OpenPauseMenu()
        {
            if (_pauseBackdrop == null || _isGameOverOpen || !GameModalState.CanOpenPauseMenu()) return;

            _isPaused = true;
            GameModalState.IsPauseMenuOpen = true;
            _pauseBackdrop.SetActive(true);
            RefreshSummaryText(_pauseStatsText);
            if (_pauseFeedbackText != null) _pauseFeedbackText.text = string.Empty;

            _prevCursorLock = Cursor.lockState;
            _prevCursorVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Time.timeScale = 0f;
        }

        public void ResumeGame()
        {
            _isPaused = false;
            GameModalState.IsPauseMenuOpen = false;
            if (_pauseBackdrop != null) _pauseBackdrop.SetActive(false);

            Time.timeScale = 1f;
            Cursor.lockState = _prevCursorLock;
            Cursor.visible = _prevCursorVisible;
        }

        public void OpenGameOverScreen()
        {
            if (_gameOverBackdrop == null) return;

            _isPaused = false;
            GameModalState.IsPauseMenuOpen = false;
            if (_pauseBackdrop != null) _pauseBackdrop.SetActive(false);

            _isGameOverOpen = true;
            GameModalState.IsGameOverOpen = true;
            _gameOverBackdrop.SetActive(true);
            RefreshSummaryText(_gameOverStatsText);

            _prevCursorLock = Cursor.lockState;
            _prevCursorVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Time.timeScale = 0f;
        }

        public void CloseGameOverScreen()
        {
            _isGameOverOpen = false;
            GameModalState.IsGameOverOpen = false;
            if (_gameOverBackdrop != null) _gameOverBackdrop.SetActive(false);
            Time.timeScale = 1f;
            Cursor.lockState = _prevCursorLock;
            Cursor.visible = _prevCursorVisible;
        }

        private void HandlePlayerDeath()
        {
            StartCoroutine(DelayedGameOverCheckRoutine());
        }

        private IEnumerator DelayedGameOverCheckRoutine()
        {
            // Wait 0.70s real-time so Quene's 6-frame Death collapse animation plays visibly
            // and Immortal Lover Bond augment has time to intercept & revive if owned
            yield return new WaitForSecondsRealtime(0.70f);
            if (_playerHealth != null && !_playerHealth.IsDead)
            {
                yield break;
            }
            OpenGameOverScreen();
        }

        private void OnSaveClicked()
        {
            if (GameDataManager.Instance != null)
            {
                bool ok = GameDataManager.Instance.SaveToDisk();
                if (_pauseFeedbackText != null)
                {
                    _pauseFeedbackText.text = ok
                        ? "<color=#55FF99>GAME SAVED TO DISK!</color>"
                        : "<color=#FF6666>SAVE FAILED!</color>";
                }
            }
        }

        private void OnLoadClicked()
        {
            if (GameDataManager.Instance != null)
            {
                // Verify save exists before unpausing so failed load NEVER unfreezes TimeScale behind Pause Menu
                bool ok = GameDataManager.Instance.LoadFromDisk();
                if (ok)
                {
                    Time.timeScale = 1f;
                    CloseGameOverScreen();
                    ResumeGame();
                }
                else
                {
                    if (_isPaused || _isGameOverOpen) Time.timeScale = 0f;
                    if (_pauseFeedbackText != null)
                    {
                        _pauseFeedbackText.text = "<color=#FFAA44>NO SAVE FILE FOUND YET.</color>";
                    }
                }
            }
        }

        private void OnRespawnCampfireClicked()
        {
            LocatePlayerSystems();
            CloseGameOverScreen();
            if (_respawnController != null)
            {
                _respawnController.RespawnNowAtCampfire();
            }
            else if (_playerHealth != null)
            {
                _playerHealth.SetMaxHealth(_playerHealth.MaxHealth, resetCurrentHealth: true);
            }
        }

        private void OnQuitClicked()
        {
            Time.timeScale = 1f;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void RefreshSummaryText(TextMeshProUGUI targetText)
        {
            if (targetText == null) return;

            int day = DayNightCycleManager.Instance != null ? DayNightCycleManager.Instance.CurrentDay : 1;
            int seed = SeededWorldTerrainManager.Instance != null ? SeededWorldTerrainManager.Instance.WorldSeed : 20261119;
            int augCount = AugmentManager.Instance != null ? AugmentManager.Instance.TotalActiveAugmentCount : 0;

            targetText.text = $"DAY {day} / 20   |   WORLD SEED: {seed}   |   AUGMENTS: {augCount}";
        }

        private void LocatePlayerSystems()
        {
            if (_playerHealth == null)
            {
                GameObject player = GameObject.Find("Quene_Player") ?? GameObject.FindGameObjectWithTag("Player");
                if (player != null)
                {
                    _playerHealth = player.GetComponentInChildren<HealthSystem>() ?? player.GetComponent<HealthSystem>();
                    _respawnController = player.GetComponentInChildren<PlayerRespawnController>() ?? player.GetComponent<PlayerRespawnController>();
                    if (_playerHealth != null)
                    {
                        _playerHealth.OnDeath -= HandlePlayerDeath;
                        _playerHealth.OnDeath += HandlePlayerDeath;
                    }
                }
            }
        }

        private void BindButtons()
        {
            if (_resumeButton != null) _resumeButton.onClick.AddListener(ResumeGame);
            if (_saveGameButton != null) _saveGameButton.onClick.AddListener(OnSaveClicked);
            if (_loadGameButton != null) _loadGameButton.onClick.AddListener(OnLoadClicked);
            if (_pauseQuitButton != null) _pauseQuitButton.onClick.AddListener(OnQuitClicked);
            if (_respawnCampfireButton != null) _respawnCampfireButton.onClick.AddListener(OnRespawnCampfireClicked);
            if (_gameOverLoadButton != null) _gameOverLoadButton.onClick.AddListener(OnLoadClicked);
            if (_gameOverQuitButton != null) _gameOverQuitButton.onClick.AddListener(OnQuitClicked);
        }

        private void UnbindButtons()
        {
            if (_resumeButton != null) _resumeButton.onClick.RemoveListener(ResumeGame);
            if (_saveGameButton != null) _saveGameButton.onClick.RemoveListener(OnSaveClicked);
            if (_loadGameButton != null) _loadGameButton.onClick.RemoveListener(OnLoadClicked);
            if (_pauseQuitButton != null) _pauseQuitButton.onClick.RemoveListener(OnQuitClicked);
            if (_respawnCampfireButton != null) _respawnCampfireButton.onClick.RemoveListener(OnRespawnCampfireClicked);
            if (_gameOverLoadButton != null) _gameOverLoadButton.onClick.RemoveListener(OnLoadClicked);
            if (_gameOverQuitButton != null) _gameOverQuitButton.onClick.RemoveListener(OnQuitClicked);
        }
    }
}
