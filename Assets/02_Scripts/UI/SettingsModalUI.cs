using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using FindTheLover.Audio;
using FindTheLover.Audio.Data;
using FindTheLover.Core;

namespace FindTheLover.UI
{
    /// <summary>
    /// Presentation Layer: Self-mounting 2-Tab Settings Modal (Audio + Keyboard/Mouse/Display)
    /// accessible from BOTH the Main Menu and Pause Menu [ESC]. Persists changes live via GameSettingsManager.
    /// </summary>
    public class SettingsModalUI : MonoBehaviour
    {
        public static SettingsModalUI Instance { get; private set; }

        private GameObject _rootBackdrop;
        private GameObject _audioTabContent;
        private GameObject _controlsTabContent;
        private Image _audioTabBg;
        private Image _controlsTabBg;

        private Slider _masterSlider;
        private TextMeshProUGUI _masterValText;
        private Slider _bgmSlider;
        private TextMeshProUGUI _bgmValText;
        private Slider _sfxSlider;
        private TextMeshProUGUI _sfxValText;

        private TextMeshProUGUI _movePresetBtnText;
        private readonly TextMeshProUGUI[] _moveKeyBtnTexts = new TextMeshProUGUI[5]; // 0=Up,1=Down,2=Left,3=Right,4=Sprint
        private readonly Image[] _moveKeyBtnBgs = new Image[5];
        private int _rebindingSlotIndex = -1;

        private TextMeshProUGUI _interactKeyBtnText;
        private TextMeshProUGUI _craftKeyBtnText;
        private TextMeshProUGUI _fullscreenBtnText;
        private TextMeshProUGUI _vsyncBtnText;
        private TextMeshProUGUI _controlsRefText;

        private bool _isOpen;
        private Action _onClosedCallback;

        public bool IsOpen => _isOpen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        /// <summary>
        /// Opens the Settings modal (auto-creating its UI under HUD_Canvas on first open).
        /// </summary>
        public static void OpenSettings(Action onClosed = null)
        {
            EnsureInstance();
            if (Instance != null)
            {
                Instance.Open(onClosed);
            }
        }

        public static void EnsureInstance()
        {
            if (Instance != null) return;

            GameObject hudCanvas = GameObject.Find("HUD_Canvas");
            if (hudCanvas == null)
            {
                Canvas anyCanvas = FindAnyObjectByType<Canvas>();
                if (anyCanvas != null) hudCanvas = anyCanvas.gameObject;
            }
            if (hudCanvas == null) return;

            GameObject host = new GameObject("SettingsModal_Root", typeof(RectTransform));
            host.transform.SetParent(hudCanvas.transform, false);
            Instance = host.AddComponent<SettingsModalUI>();
            Instance.BuildUI(host.transform);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                GameModalState.IsSettingsOpen = false;
            }
        }

        private void Update()
        {
            if (!_isOpen || Keyboard.current == null) return;

            // Interactive key rebinding capture for Move Up/Down/Left/Right & Sprint
            if (_rebindingSlotIndex >= 0)
            {
                if (Keyboard.current.escapeKey.wasPressedThisFrame)
                {
                    GameModalState.LastEscapeConsumedFrame = Time.frameCount;
                    _rebindingSlotIndex = -1;
                    SyncControlsFromSettings();
                    return;
                }

                foreach (var keyCtrl in Keyboard.current.allKeys)
                {
                    if (keyCtrl != null && keyCtrl.wasPressedThisFrame && keyCtrl.keyCode != Key.None && keyCtrl.keyCode != Key.Escape)
                    {
                        GameSettingsManager.SetSingleMovementKey(_rebindingSlotIndex, keyCtrl.keyCode);
                        _rebindingSlotIndex = -1;
                        SyncControlsFromSettings();
                        return;
                    }
                }
                return;
            }

            if (Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                GameModalState.LastEscapeConsumedFrame = Time.frameCount;
                Close();
            }
        }

        public void Open(Action onClosed = null)
        {
            if (_rootBackdrop == null) return;
            GameSettingsManager.EnsureInitialized();

            _onClosedCallback = onClosed;
            _isOpen = true;
            GameModalState.IsSettingsOpen = true;
            _rootBackdrop.SetActive(true);
            _rootBackdrop.transform.SetAsLastSibling();

            SyncControlsFromSettings();
            ShowAudioTab();

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void Close()
        {
            if (!_isOpen) return;
            _rebindingSlotIndex = -1;
            _isOpen = false;
            GameModalState.IsSettingsOpen = false;
            if (_rootBackdrop != null) _rootBackdrop.SetActive(false);

            GameSettingsManager.SaveToPrefs();
            Action cb = _onClosedCallback;
            _onClosedCallback = null;
            cb?.Invoke();
        }

        private void ShowAudioTab()
        {
            if (_audioTabContent != null) _audioTabContent.SetActive(true);
            if (_controlsTabContent != null) _controlsTabContent.SetActive(false);
            if (_audioTabBg != null) _audioTabBg.color = new Color(1.0f, 0.92f, 0.72f, 1f);
            if (_controlsTabBg != null) _controlsTabBg.color = new Color(0.72f, 0.65f, 0.58f, 0.85f);
        }

        private void ShowControlsTab()
        {
            if (_audioTabContent != null) _audioTabContent.SetActive(false);
            if (_controlsTabContent != null) _controlsTabContent.SetActive(true);
            if (_audioTabBg != null) _audioTabBg.color = new Color(0.72f, 0.65f, 0.58f, 0.85f);
            if (_controlsTabBg != null) _controlsTabBg.color = new Color(1.0f, 0.92f, 0.72f, 1f);
        }

        private void SyncControlsFromSettings()
        {
            if (_masterSlider != null) _masterSlider.SetValueWithoutNotify(GameSettingsManager.MasterVolume);
            if (_bgmSlider != null) _bgmSlider.SetValueWithoutNotify(GameSettingsManager.BgmVolume);
            if (_sfxSlider != null) _sfxSlider.SetValueWithoutNotify(GameSettingsManager.SfxVolume);

            if (_masterValText != null) _masterValText.text = $"{Mathf.RoundToInt(GameSettingsManager.MasterVolume * 100f)}%";
            if (_bgmValText != null) _bgmValText.text = $"{Mathf.RoundToInt(GameSettingsManager.BgmVolume * 100f)}%";
            if (_sfxValText != null) _sfxValText.text = $"{Mathf.RoundToInt(GameSettingsManager.SfxVolume * 100f)}%";

            bool isWasd = GameSettingsManager.MoveUpKey == Key.W && GameSettingsManager.MoveDownKey == Key.S &&
                          GameSettingsManager.MoveLeftKey == Key.A && GameSettingsManager.MoveRightKey == Key.D;
            bool isArrows = GameSettingsManager.MoveUpKey == Key.UpArrow && GameSettingsManager.MoveDownKey == Key.DownArrow &&
                            GameSettingsManager.MoveLeftKey == Key.LeftArrow && GameSettingsManager.MoveRightKey == Key.RightArrow;
            if (_movePresetBtnText != null)
            {
                _movePresetBtnText.text = isWasd ? "WASD" : (isArrows ? "ARROWS" : "CUSTOM");
            }

            Key[] keys =
            {
                GameSettingsManager.MoveUpKey,
                GameSettingsManager.MoveDownKey,
                GameSettingsManager.MoveLeftKey,
                GameSettingsManager.MoveRightKey,
                GameSettingsManager.SprintKey
            };
            string[] prefixes = { "UP:", "DN:", "LT:", "RT:", "" };
            for (int i = 0; i < 5; i++)
            {
                bool waiting = _rebindingSlotIndex == i;
                if (_moveKeyBtnTexts[i] != null)
                {
                    _moveKeyBtnTexts[i].text = waiting
                        ? "<color=#FFE066>PRESS KEY...</color>"
                        : (string.IsNullOrEmpty(prefixes[i])
                            ? $"[{GameSettingsManager.FormatKeyShort(keys[i])}]"
                            : $"{prefixes[i]} [{GameSettingsManager.FormatKeyShort(keys[i])}]");
                }
                if (_moveKeyBtnBgs[i] != null)
                {
                    _moveKeyBtnBgs[i].color = waiting
                        ? new Color(0.95f, 0.78f, 0.30f, 1f)
                        : new Color(0.24f, 0.36f, 0.52f, 1f);
                }
            }

            if (_interactKeyBtnText != null) _interactKeyBtnText.text = $"[{GameSettingsManager.GetInteractKeyLabel()}]";
            if (_craftKeyBtnText != null) _craftKeyBtnText.text = $"[{GameSettingsManager.GetCraftKeyLabel()}]";
            if (_fullscreenBtnText != null) _fullscreenBtnText.text = GameSettingsManager.Fullscreen ? "FULLSCREEN" : "WINDOWED";
            if (_vsyncBtnText != null) _vsyncBtnText.text = GameSettingsManager.VSyncEnabled ? "VSYNC: ON" : "VSYNC: OFF";

            if (_controlsRefText != null)
            {
                string u = GameSettingsManager.FormatKeyShort(GameSettingsManager.MoveUpKey);
                string l = GameSettingsManager.FormatKeyShort(GameSettingsManager.MoveLeftKey);
                string d = GameSettingsManager.FormatKeyShort(GameSettingsManager.MoveDownKey);
                string r = GameSettingsManager.FormatKeyShort(GameSettingsManager.MoveRightKey);
                string sp = GameSettingsManager.FormatKeyShort(GameSettingsManager.SprintKey);
                string iKey = GameSettingsManager.GetInteractKeyLabel();
                string cKey = GameSettingsManager.GetCraftKeyLabel();
                _controlsRefText.text =
                    $"<b>MOVE:</b> [{u}/{l}/{d}/{r}]  |  <b>SPRINT:</b> [{sp}]  |  <b>ZOOM:</b> [SCROLL]\n" +
                    $"<b>ATTACK:</b> [LMB]  |  <b>HOTBAR:</b> [1-4] Gear, [5] Eat  |  <b>INTERACT:</b> [{iKey}]  |  <b>BAG:</b> [{cKey}]";
            }
        }

        private void BuildUI(Transform root)
        {
            _rootBackdrop = root.gameObject;
            RectTransform rootRect = root.GetComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;

            Image dim = _rootBackdrop.AddComponent<Image>();
            dim.color = new Color(0.03f, 0.05f, 0.09f, 0.84f);

            // Center Modal Card (640 x 510) — Handcrafted Rustic Oak & Brass Theme
            GameObject card = CreatePanel("SettingsCard", root, new Vector2(640f, 510f), Color.white);
            IndieHUDTheme.ApplyWoodPanel(card.GetComponent<Image>());

            // Header Title
            CreateLabel("Title", card.transform, "GAME SETTINGS", 26f, FontStyles.Bold, new Color(1.0f, 0.88f, 0.48f, 1f),
                new Vector2(0f, 215f), new Vector2(560f, 40f), TextAlignmentOptions.Center);

            // Tab Buttons Row
            Button audioTabBtn = CreateButton("AudioTabBtn", card.transform, "AUDIO", new Vector2(-135f, 162f), new Vector2(250f, 38f),
                Color.white, out _);
            _audioTabBg = audioTabBtn.GetComponent<Image>();
            IndieHUDTheme.ApplyOakButton(_audioTabBg);
            audioTabBtn.onClick.AddListener(ShowAudioTab);

            Button controlsTabBtn = CreateButton("ControlsTabBtn", card.transform, "KEYBOARD & DISPLAY", new Vector2(135f, 162f), new Vector2(250f, 38f),
                Color.white, out _);
            _controlsTabBg = controlsTabBtn.GetComponent<Image>();
            IndieHUDTheme.ApplyOakButton(_controlsTabBg);
            controlsTabBtn.onClick.AddListener(ShowControlsTab);

            // === TAB 1: AUDIO ===
            _audioTabContent = CreatePanel("AudioTabContent", card.transform, new Vector2(580f, 290f), Color.white);
            IndieHUDTheme.ApplyParchmentPanel(_audioTabContent.GetComponent<Image>());
            _audioTabContent.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -12f);

            _masterSlider = CreateSliderRow(_audioTabContent.transform, "Master Volume", 85f, 0f, 1f, out _masterValText, val =>
            {
                GameSettingsManager.SetMasterVolume(val);
                if (_masterValText != null) _masterValText.text = $"{Mathf.RoundToInt(val * 100f)}%";
            });
            _bgmSlider = CreateSliderRow(_audioTabContent.transform, "Music (BGM) Volume", 20f, 0f, 1f, out _bgmValText, val =>
            {
                GameSettingsManager.SetBgmVolume(val);
                if (_bgmValText != null) _bgmValText.text = $"{Mathf.RoundToInt(val * 100f)}%";
            });
            _sfxSlider = CreateSliderRow(_audioTabContent.transform, "Sound Effects (SFX)", -45f, 0f, 1f, out _sfxValText, val =>
            {
                GameSettingsManager.SetSfxVolume(val);
                if (_sfxValText != null) _sfxValText.text = $"{Mathf.RoundToInt(val * 100f)}%";
            });

            Button testSfxBtn = CreateButton("TestSfxBtn", _audioTabContent.transform, "TEST SFX SOUND", new Vector2(0f, -94f), new Vector2(210f, 34f),
                new Color(0.24f, 0.52f, 0.78f, 1f), out _);
            testSfxBtn.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlaySfx(SoundEffectId.GoldCoin);
            });

            CreateLabel("AudioNote", _audioTabContent.transform,
                "All volume levels are saved automatically and applied immediately to BGM & SFX.",
                12.5f, FontStyles.Italic, new Color(0.72f, 0.78f, 0.88f, 0.9f),
                new Vector2(0f, -128f), new Vector2(540f, 26f), TextAlignmentOptions.Center);

            // === TAB 2: CONTROLS & DISPLAY ===
            _controlsTabContent = CreatePanel("ControlsTabContent", card.transform, new Vector2(580f, 290f), Color.white);
            IndieHUDTheme.ApplyParchmentPanel(_controlsTabContent.GetComponent<Image>());
            _controlsTabContent.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -12f);

            // Row 1: Quick Movement Preset (WASD <-> ARROWS)
            CreateToggleRow(_controlsTabContent.transform, "Movement Preset", 112f, out _movePresetBtnText, () =>
            {
                _rebindingSlotIndex = -1;
                GameSettingsManager.ToggleMovementPreset();
                SyncControlsFromSettings();
            });

            // Row 2: 4 Click-to-Rebind Movement Keycaps (UP / DN / LT / RT)
            for (int i = 0; i < 4; i++)
            {
                int slotIdx = i;
                float xPos = -202f + i * 135f;
                Button kbBtn = CreateButton($"MoveKey_{i}", _controlsTabContent.transform, "KEY",
                    new Vector2(xPos, 68f), new Vector2(126f, 32f), new Color(0.24f, 0.36f, 0.52f, 1f), out _moveKeyBtnTexts[i]);
                _moveKeyBtnBgs[i] = kbBtn.GetComponent<Image>();
                kbBtn.onClick.AddListener(() =>
                {
                    _rebindingSlotIndex = (_rebindingSlotIndex == slotIdx) ? -1 : slotIdx;
                    SyncControlsFromSettings();
                });
            }

            // Row 3: Sprint Key (Click to Rebind)
            CreateLabel("Sprint_Label", _controlsTabContent.transform, "Sprint Key (Click to Rebind)", 14.5f, FontStyles.Bold, Color.white,
                new Vector2(-110f, 26f), new Vector2(325f, 28f), TextAlignmentOptions.MidlineLeft);
            Button sprintBtn = CreateButton("SprintKey_Rebind", _controlsTabContent.transform, "[L-SHIFT]",
                new Vector2(178f, 26f), new Vector2(150f, 30f), new Color(0.24f, 0.36f, 0.52f, 1f), out _moveKeyBtnTexts[4]);
            _moveKeyBtnBgs[4] = sprintBtn.GetComponent<Image>();
            sprintBtn.onClick.AddListener(() =>
            {
                _rebindingSlotIndex = (_rebindingSlotIndex == 4) ? -1 : 4;
                SyncControlsFromSettings();
            });

            // Row 4: Interact & Inventory Keys side by side (clean & spacious)
            CreateLabel("Interact_Label", _controlsTabContent.transform, "Interact / Pick Up", 14f, FontStyles.Bold, Color.white,
                new Vector2(-195f, -16f), new Vector2(160f, 28f), TextAlignmentOptions.MidlineLeft);
            Button interactBtn = CreateButton("Interact_Toggle", _controlsTabContent.transform, "[F]",
                new Vector2(-62f, -16f), new Vector2(88f, 30f), new Color(0.20f, 0.36f, 0.56f, 1f), out _interactKeyBtnText);
            interactBtn.onClick.AddListener(() =>
            {
                _rebindingSlotIndex = -1;
                GameSettingsManager.SetInteractKeyIndex(1 - GameSettingsManager.InteractKeyIndex);
                SyncControlsFromSettings();
            });

            CreateLabel("Craft_Label", _controlsTabContent.transform, "Inventory & Craft", 14f, FontStyles.Bold, Color.white,
                new Vector2(92f, -16f), new Vector2(152f, 28f), TextAlignmentOptions.MidlineLeft);
            Button craftBtn = CreateButton("Craft_Toggle", _controlsTabContent.transform, "[E]",
                new Vector2(212f, -16f), new Vector2(88f, 30f), new Color(0.20f, 0.36f, 0.56f, 1f), out _craftKeyBtnText);
            craftBtn.onClick.AddListener(() =>
            {
                _rebindingSlotIndex = -1;
                GameSettingsManager.SetCraftKeyIndex((GameSettingsManager.CraftKeyIndex + 1) % 3);
                SyncControlsFromSettings();
            });

            // Row 5: Compact Display Row: Fullscreen & VSync side by side
            Button fsBtn = CreateButton("FullscreenBtn", _controlsTabContent.transform, "FULLSCREEN", new Vector2(-130f, -64f), new Vector2(230f, 32f),
                new Color(0.18f, 0.24f, 0.34f, 1f), out _fullscreenBtnText);
            fsBtn.onClick.AddListener(() =>
            {
                GameSettingsManager.SetFullscreen(!GameSettingsManager.Fullscreen);
                SyncControlsFromSettings();
            });

            Button vsBtn = CreateButton("VSyncBtn", _controlsTabContent.transform, "VSYNC: ON", new Vector2(130f, -64f), new Vector2(230f, 32f),
                new Color(0.18f, 0.24f, 0.34f, 1f), out _vsyncBtnText);
            vsBtn.onClick.AddListener(() =>
            {
                GameSettingsManager.SetVSync(!GameSettingsManager.VSyncEnabled);
                SyncControlsFromSettings();
            });

            _controlsRefText = CreateLabel("ControlsRef", _controlsTabContent.transform, string.Empty, 12f, FontStyles.Normal,
                new Color(0.88f, 0.92f, 0.96f, 0.92f), new Vector2(0f, -114f), new Vector2(545f, 44f), TextAlignmentOptions.Center);

            // Bottom Footer Buttons
            Button resetBtn = CreateButton("ResetBtn", card.transform, "RESET DEFAULTS", new Vector2(-135f, -206f), new Vector2(230f, 44f),
                new Color(0.45f, 0.24f, 0.22f, 1f), out _);
            resetBtn.onClick.AddListener(() =>
            {
                GameSettingsManager.ResetToDefaults();
                SyncControlsFromSettings();
            });

            Button closeBtn = CreateButton("CloseBtn", card.transform, "SAVE & CLOSE", new Vector2(135f, -206f), new Vector2(230f, 44f),
                new Color(0.18f, 0.62f, 0.36f, 1f), out _);
            closeBtn.onClick.AddListener(Close);

            _rootBackdrop.SetActive(false);
        }

        private static GameObject CreatePanel(string name, Transform parent, Vector2 size, Color bgColor)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            Image img = go.AddComponent<Image>();
            img.color = bgColor;
            return go;
        }

        private static TextMeshProUGUI CreateLabel(string name, Transform parent, string text, float size, FontStyles style, Color color, Vector2 pos, Vector2 dims, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = dims;
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            return tmp;
        }

        private static Button CreateButton(string name, Transform parent, string label, Vector2 pos, Vector2 size, Color bgColor, out TextMeshProUGUI labelText)
        {
            GameObject go = CreatePanel(name, parent, size, bgColor);
            go.GetComponent<RectTransform>().anchoredPosition = pos;
            IndieHUDTheme.ApplyOakButton(go.GetComponent<Image>(), bgColor);
            Button btn = go.AddComponent<Button>();
            labelText = CreateLabel("Text", go.transform, label, 14.5f, FontStyles.Bold, new Color(1f, 0.96f, 0.88f, 1f), Vector2.zero, size, TextAlignmentOptions.Center);
            return btn;
        }

        private static Slider CreateSliderRow(Transform parent, string label, float yPos, float minVal, float maxVal, out TextMeshProUGUI valueLabel, Action<float> onChanged)
        {
            CreateLabel(label + "_Label", parent, label, 15f, FontStyles.Bold, Color.white,
                new Vector2(-175f, yPos), new Vector2(195f, 30f), TextAlignmentOptions.MidlineLeft);

            valueLabel = CreateLabel(label + "_Value", parent, "0", 15f, FontStyles.Bold, new Color(0.55f, 0.95f, 0.72f, 1f),
                new Vector2(235f, yPos), new Vector2(75f, 30f), TextAlignmentOptions.MidlineRight);

            GameObject sliderGo = new GameObject(label + "_Slider", typeof(RectTransform));
            sliderGo.transform.SetParent(parent, false);
            RectTransform srt = sliderGo.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0.5f, 0.5f);
            srt.anchorMax = new Vector2(0.5f, 0.5f);
            srt.anchoredPosition = new Vector2(58f, yPos);
            srt.sizeDelta = new Vector2(250f, 24f);

            // Background bar
            GameObject bg = new GameObject("Background", typeof(RectTransform));
            bg.transform.SetParent(sliderGo.transform, false);
            RectTransform bgrt = bg.GetComponent<RectTransform>();
            bgrt.anchorMin = new Vector2(0f, 0.35f);
            bgrt.anchorMax = new Vector2(1f, 0.65f);
            bgrt.offsetMin = Vector2.zero;
            bgrt.offsetMax = Vector2.zero;
            bg.AddComponent<Image>().color = new Color(0.20f, 0.25f, 0.34f, 1f);

            // Fill area
            GameObject fillArea = new GameObject("FillArea", typeof(RectTransform));
            fillArea.transform.SetParent(sliderGo.transform, false);
            RectTransform fart = fillArea.GetComponent<RectTransform>();
            fart.anchorMin = new Vector2(0f, 0.35f);
            fart.anchorMax = new Vector2(1f, 0.65f);
            fart.offsetMin = Vector2.zero;
            fart.offsetMax = Vector2.zero;

            GameObject fill = new GameObject("Fill", typeof(RectTransform));
            fill.transform.SetParent(fillArea.transform, false);
            RectTransform flrt = fill.GetComponent<RectTransform>();
            flrt.anchorMin = Vector2.zero;
            flrt.anchorMax = Vector2.one;
            flrt.offsetMin = Vector2.zero;
            flrt.offsetMax = Vector2.zero;
            fill.AddComponent<Image>().color = new Color(0.26f, 0.78f, 0.96f, 1f);

            // Handle area
            GameObject handleArea = new GameObject("HandleArea", typeof(RectTransform));
            handleArea.transform.SetParent(sliderGo.transform, false);
            RectTransform hart = handleArea.GetComponent<RectTransform>();
            hart.anchorMin = Vector2.zero;
            hart.anchorMax = Vector2.one;
            hart.offsetMin = Vector2.zero;
            hart.offsetMax = Vector2.zero;

            GameObject handle = new GameObject("Handle", typeof(RectTransform));
            handle.transform.SetParent(handleArea.transform, false);
            RectTransform hrt = handle.GetComponent<RectTransform>();
            hrt.sizeDelta = new Vector2(18f, 22f);
            Image handleImg = handle.AddComponent<Image>();
            handleImg.color = Color.white;

            Slider slider = sliderGo.AddComponent<Slider>();
            slider.minValue = minVal;
            slider.maxValue = maxVal;
            slider.fillRect = flrt;
            slider.handleRect = hrt;
            slider.targetGraphic = handleImg;
            slider.onValueChanged.AddListener(v => onChanged?.Invoke(v));
            return slider;
        }

        private static void CreateToggleRow(Transform parent, string label, float yPos, out TextMeshProUGUI buttonText, Action onClick)
        {
            CreateLabel(label + "_Label", parent, label, 15f, FontStyles.Bold, Color.white,
                new Vector2(-110f, yPos), new Vector2(325f, 30f), TextAlignmentOptions.MidlineLeft);

            Button btn = CreateButton(label + "_Toggle", parent, "OFF", new Vector2(178f, yPos), new Vector2(150f, 32f),
                new Color(0.20f, 0.36f, 0.56f, 1f), out buttonText);
            btn.onClick.AddListener(() => onClick?.Invoke());
        }
    }
}
