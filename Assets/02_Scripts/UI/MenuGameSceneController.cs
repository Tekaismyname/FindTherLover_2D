using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using FindTheLover.Core;

namespace FindTheLover.UI
{
    /// <summary>
    /// Presentation Layer: Dedicated MenuGame.unity Scene Controller driven by real Edit-Mode baked UI GameObjects.
    /// Zero runtime UI instantiation overhead: designers can inspect, move, resize, and restyle every button
    /// and artwork directly inside the Unity Scene View & Inspector!
    /// </summary>
    public class MenuGameSceneController : MonoBehaviour
    {
        [Header("Scene Transition")]
        [SerializeField] private string _gameplaySceneName = "Game";
        [SerializeField] private int _defaultWorldSeed = 20261119;

        [Header("Edit-Mode UI References (MenuGame_Canvas)")]
        [SerializeField] private RectTransform _backgroundRect;
        [SerializeField] private TMP_InputField _seedInput;
        [SerializeField] private Button _randomSeedButton;
        [SerializeField] private Button _newSurvivalButton;
        [SerializeField] private Button _continueButton;
        [SerializeField] private TextMeshProUGUI _continueLabel;
        [SerializeField] private Button _settingsButton;
        [SerializeField] private Button _quitButton;
        [SerializeField] private TextMeshProUGUI _statusText;

        [Header("Ken Burns Ambient Motion")]
        [SerializeField] private bool _enableAmbientMotion = true;
        [SerializeField] private float _ambientSpeed = 0.16f;

        private float _kenBurnsTime;

        private void Start()
        {
            Time.timeScale = 1f;
            GameModalState.ResetAll();
            GameModalState.IsMainMenuOpen = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            GameSettingsManager.EnsureInitialized();

            if (_seedInput != null && string.IsNullOrWhiteSpace(_seedInput.text))
            {
                _seedInput.text = _defaultWorldSeed.ToString();
            }

            BindButtons();
            RefreshContinueButton();
        }

        private void OnDestroy()
        {
            UnbindButtons();
            GameModalState.IsMainMenuOpen = false;
        }

        private void Update()
        {
            if (!_enableAmbientMotion || _backgroundRect == null) return;

            _kenBurnsTime += Time.unscaledDeltaTime * _ambientSpeed;
            float scale = 1.035f + Mathf.Sin(_kenBurnsTime) * 0.022f;
            _backgroundRect.localScale = new Vector3(scale, scale, 1f);
            _backgroundRect.anchoredPosition = new Vector2(
                Mathf.Cos(_kenBurnsTime * 0.7f) * 9f,
                Mathf.Sin(_kenBurnsTime * 0.5f) * 5f);
        }

        private void BindButtons()
        {
            if (_randomSeedButton != null) _randomSeedButton.onClick.AddListener(OnRandomSeedClicked);
            if (_newSurvivalButton != null) _newSurvivalButton.onClick.AddListener(OnNewSurvivalClicked);
            if (_continueButton != null) _continueButton.onClick.AddListener(OnContinueClicked);
            if (_settingsButton != null) _settingsButton.onClick.AddListener(OnSettingsClicked);
            if (_quitButton != null) _quitButton.onClick.AddListener(OnQuitClicked);
        }

        private void UnbindButtons()
        {
            if (_randomSeedButton != null) _randomSeedButton.onClick.RemoveListener(OnRandomSeedClicked);
            if (_newSurvivalButton != null) _newSurvivalButton.onClick.RemoveListener(OnNewSurvivalClicked);
            if (_continueButton != null) _continueButton.onClick.RemoveListener(OnContinueClicked);
            if (_settingsButton != null) _settingsButton.onClick.RemoveListener(OnSettingsClicked);
            if (_quitButton != null) _quitButton.onClick.RemoveListener(OnQuitClicked);
        }

        private void OnNewSurvivalClicked()
        {
            int seed = MainMenuModalUI.ParseOrGenerateSeed(_seedInput != null ? _seedInput.text : string.Empty, _defaultWorldSeed);
            GameLaunchBridge.RequestNewSurvival(seed);
            GameModalState.IsMainMenuOpen = false;
            SceneManager.LoadScene(_gameplaySceneName);
        }

        private void OnContinueClicked()
        {
            if (!DoesSaveFileExist())
            {
                if (_statusText != null) _statusText.text = "<color=#FFAA66>No saved journey found yet.</color>";
                return;
            }
            GameLaunchBridge.RequestContinueSave();
            GameModalState.IsMainMenuOpen = false;
            SceneManager.LoadScene(_gameplaySceneName);
        }

        private void OnRandomSeedClicked()
        {
            if (_seedInput != null)
            {
                _seedInput.text = Random.Range(100000, 9999999).ToString();
            }
        }

        private void OnSettingsClicked()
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

        private static bool DoesSaveFileExist()
        {
            return File.Exists(GameDataManager.GetSaveFilePath("survival_save_01"));
        }

        private void RefreshContinueButton()
        {
            bool hasSave = DoesSaveFileExist();
            if (_continueButton != null) _continueButton.interactable = hasSave;
            if (_continueLabel != null)
            {
                _continueLabel.text = hasSave ? "CONTINUE" : "CONTINUE  (NO SAVE)";
                _continueLabel.color = hasSave ? Color.white : new Color(0.75f, 0.72f, 0.68f, 0.72f);
            }
        }
    }
}
