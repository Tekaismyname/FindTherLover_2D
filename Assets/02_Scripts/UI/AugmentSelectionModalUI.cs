using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using FindTheLover.Audio;
using FindTheLover.Audio.Data;
using FindTheLover.Augments;
using FindTheLover.Augments.Data;
using FindTheLover.Core;

namespace FindTheLover.UI
{
    /// <summary>
    /// Presentation Layer: Modal controller managing the 3-card Paid TFT Augment selection screen.
    /// Enforces Bronze (25G) / Silver (55G) / Gold (100G) Gold pricing for both mouse clicks and [1]/[2]/[3] hotkeys,
    /// displays Quene's live Gold Wallet balance, and provides a mandatory "SKIP / LEAVE (SAVE GOLD) [ESC]" exit
    /// so the player is never soft-locked when low on Gold.
    /// </summary>
    public class AugmentSelectionModalUI : MonoBehaviour
    {
        [Header("Modal References")]
        [Tooltip("Root panel toggled visible when an augment selection offer is active.")]
        [SerializeField] private GameObject _modalRootPanel;

        [Tooltip("Container transform animated smoothly when the modal opens.")]
        [SerializeField] private RectTransform _cardsContainer;

        [Tooltip("Exactly 3 AugmentCardUI slots for Pick-1-of-3 TFT selection.")]
        [SerializeField] private AugmentCardUI[] _cardSlots;

        [Header("Co-op & Cursor Behavior")]
        [Tooltip("Optional singleplayer time slowdown while picking cards (keep 1.0 in online co-op).")]
        [Range(0f, 1f)] [SerializeField] private float _selectionTimeScale = 0.25f;

        [SerializeField] private float _popInSpeed = 9f;

        private bool _isOpen;
        private float _popProgress;
        private CursorLockMode _previousCursorLockMode;
        private bool _previousCursorVisible;

        private TextMeshProUGUI _goldHeaderText;
        private TextMeshProUGUI _feedbackText;
        private Button _skipButton;

        public bool IsOpen => _isOpen;

        private void Start()
        {
            if (_modalRootPanel != null)
            {
                EnsureEconomyControls();
                _modalRootPanel.SetActive(false);
            }

            if (AugmentManager.Instance != null)
            {
                AugmentManager.Instance.OnAugmentChoiceOffered += HandleChoicesOffered;
                AugmentManager.Instance.OnAugmentSelected += HandleAugmentSelected;
                AugmentManager.Instance.OnAugmentOfferSkipped += CloseModal;
            }
        }

        private void OnDestroy()
        {
            if (_skipButton != null)
            {
                _skipButton.onClick.RemoveListener(OnSkipButtonClicked);
            }

            if (AugmentManager.Instance != null)
            {
                AugmentManager.Instance.OnAugmentChoiceOffered -= HandleChoicesOffered;
                AugmentManager.Instance.OnAugmentSelected -= HandleAugmentSelected;
                AugmentManager.Instance.OnAugmentOfferSkipped -= CloseModal;
            }

            if (_isOpen)
            {
                GameModalState.IsAugmentModalOpen = false;
                Time.timeScale = 1f;
            }
        }

        private void Update()
        {
            if (!_isOpen) return;

            // Smooth unscaled pop-in animation so UI stays snappy even when timeScale is slowed
            if (_cardsContainer != null && _popProgress < 1f)
            {
                _popProgress = Mathf.Min(1f, _popProgress + Time.unscaledDeltaTime * _popInSpeed);
                float easedScale = Mathf.SmoothStep(0.82f, 1f, _popProgress);
                _cardsContainer.localScale = Vector3.one * easedScale;
            }

            if (Keyboard.current == null) return;

            // ESC cleanly declines/skips the offer without triggering Pause Menu on the same frame
            if (Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                GameModalState.LastEscapeConsumedFrame = Time.frameCount;
                OnSkipButtonClicked();
                return;
            }

            // Quick keyboard purchase hotkeys [1], [2], [3] routed strictly through Gold verification!
            if (AugmentManager.Instance != null)
            {
                if (Keyboard.current.digit1Key.wasPressedThisFrame)
                {
                    TryPurchaseAndSelectAugment(AugmentManager.Instance.GetOfferedChoice(0));
                }
                else if (Keyboard.current.digit2Key.wasPressedThisFrame)
                {
                    TryPurchaseAndSelectAugment(AugmentManager.Instance.GetOfferedChoice(1));
                }
                else if (Keyboard.current.digit3Key.wasPressedThisFrame)
                {
                    TryPurchaseAndSelectAugment(AugmentManager.Instance.GetOfferedChoice(2));
                }
            }
        }

        private void HandleChoicesOffered(AugmentDataSO[] choices)
        {
            if (_modalRootPanel == null || _cardSlots == null) return;

            EnsureEconomyControls();

            _isOpen = true;
            GameModalState.IsAugmentModalOpen = true;
            _popProgress = 0f;
            _modalRootPanel.SetActive(true);
            MainMenuModalUI.SetGameplayControlsEnabled(false);

            if (_cardsContainer != null)
            {
                _cardsContainer.localScale = Vector3.one * 0.82f;
            }

            PlayerGoldWallet wallet = PlayerGoldWallet.EnsureInstance();
            int currentGold = wallet.CurrentGold;
            bool anyAffordable = false;

            for (int i = 0; i < _cardSlots.Length; i++)
            {
                if (_cardSlots[i] == null) continue;
                AugmentDataSO data = (choices != null && i < choices.Length) ? choices[i] : null;
                int ownedLevel = (data != null && AugmentManager.Instance != null)
                    ? AugmentManager.Instance.GetStackCount(data.augmentId)
                    : 0;
                int cost = data != null ? PlayerGoldWallet.GetAugmentCost(data.tier) : 0;
                bool canAfford = data != null && wallet.CanAfford(cost);
                if (canAfford) anyAffordable = true;

                _cardSlots[i].Bind(data, i, OnCardClicked, ownedLevel, cost, canAfford);
            }

            RefreshEconomyBanner(currentGold, anyAffordable);

            _previousCursorLockMode = Cursor.lockState;
            _previousCursorVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (_selectionTimeScale < 1f)
            {
                Time.timeScale = _selectionTimeScale;
            }
        }

        private void OnCardClicked(AugmentDataSO chosen)
        {
            TryPurchaseAndSelectAugment(chosen);
        }

        private void TryPurchaseAndSelectAugment(AugmentDataSO chosen)
        {
            if (chosen == null || AugmentManager.Instance == null) return;

            PlayerGoldWallet wallet = PlayerGoldWallet.EnsureInstance();
            int cost = PlayerGoldWallet.GetAugmentCost(chosen.tier);

            if (!wallet.TrySpendGold(cost))
            {
                AudioManager.Instance?.PlaySfx(SoundEffectId.ToolBlocked);
                if (_feedbackText != null)
                {
                    _feedbackText.text = $"<color=#FF7766>NEED {cost}G FOR {chosen.displayName.ToUpper()}  (YOU HAVE {wallet.CurrentGold}G)  —  PRESS [ESC] TO SKIP</color>";
                }
                return;
            }

            AudioManager.Instance?.PlaySfx(SoundEffectId.GoldCoin);
            AugmentManager.Instance.SelectAugment(chosen);
        }

        private void OnSkipButtonClicked()
        {
            if (AugmentManager.Instance != null && AugmentManager.Instance.IsSelectionPending)
            {
                AugmentManager.Instance.SkipCurrentOffer();
            }
            else
            {
                CloseModal();
            }
        }

        private void HandleAugmentSelected(AugmentDataSO chosen, int newStack)
        {
            CloseModal();
        }

        private void CloseModal()
        {
            _isOpen = false;
            GameModalState.IsAugmentModalOpen = false;
            if (_modalRootPanel != null)
            {
                _modalRootPanel.SetActive(false);
            }

            if (!GameModalState.IsAnyModalBlockingGameplay)
            {
                MainMenuModalUI.SetGameplayControlsEnabled(true);
            }

            Time.timeScale = 1f;
            Cursor.lockState = _previousCursorLockMode;
            Cursor.visible = _previousCursorVisible;
        }

        private void RefreshEconomyBanner(int currentGold, bool anyAffordable)
        {
            if (_goldHeaderText != null)
            {
                _goldHeaderText.text =
                    $"YOUR GOLD: <color=#FFE066>{currentGold}G</color>   |   " +
                    $"<color=#D99B66>BRONZE {PlayerGoldWallet.BronzeAugmentCost}G</color>  •  " +
                    $"<color=#D8E8F8>SILVER {PlayerGoldWallet.SilverAugmentCost}G</color>  •  " +
                    $"<color=#FFE066>GOLD {PlayerGoldWallet.GoldAugmentCost}G</color>";
            }

            if (_feedbackText != null)
            {
                _feedbackText.text = anyAffordable
                    ? "Spend Gold to claim 1 Augment, or Skip to save Gold for Campfire Revives."
                    : "<color=#FF9966>Not enough Gold for any card right now — click SKIP / LEAVE to continue safely!</color>";
            }
        }

        private void EnsureEconomyControls()
        {
            if (_modalRootPanel == null || _skipButton != null) return;

            Transform root = _modalRootPanel.transform;

            // 1. Top Wood-Brass Gold Wallet Banner
            GameObject headerBar = new GameObject("Augment_GoldWalletBanner", typeof(RectTransform));
            headerBar.transform.SetParent(root, false);
            RectTransform hrt = headerBar.GetComponent<RectTransform>();
            hrt.anchorMin = new Vector2(0.5f, 1f);
            hrt.anchorMax = new Vector2(0.5f, 1f);
            hrt.pivot = new Vector2(0.5f, 1f);
            hrt.anchoredPosition = new Vector2(0f, -24f);
            hrt.sizeDelta = new Vector2(680f, 44f);
            IndieHUDTheme.ApplyWoodPanel(headerBar.AddComponent<Image>());

            GameObject goldTxtGo = new GameObject("GoldWalletText", typeof(RectTransform));
            goldTxtGo.transform.SetParent(headerBar.transform, false);
            RectTransform gtrt = goldTxtGo.GetComponent<RectTransform>();
            gtrt.anchorMin = Vector2.zero;
            gtrt.anchorMax = Vector2.one;
            gtrt.offsetMin = new Vector2(14f, 4f);
            gtrt.offsetMax = new Vector2(-14f, -4f);
            _goldHeaderText = goldTxtGo.AddComponent<TextMeshProUGUI>();
            _goldHeaderText.fontSize = 16f;
            _goldHeaderText.fontStyle = FontStyles.Bold;
            _goldHeaderText.color = Color.white;
            _goldHeaderText.alignment = TextAlignmentOptions.Center;

            // 2. Bottom Feedback Hint + Prominent "SKIP / LEAVE (SAVE GOLD) [ESC]" Oak Button
            GameObject fbGo = new GameObject("Augment_EconomyFeedback", typeof(RectTransform));
            fbGo.transform.SetParent(root, false);
            RectTransform fbrt = fbGo.GetComponent<RectTransform>();
            fbrt.anchorMin = new Vector2(0.5f, 0f);
            fbrt.anchorMax = new Vector2(0.5f, 0f);
            fbrt.pivot = new Vector2(0.5f, 0f);
            fbrt.anchoredPosition = new Vector2(0f, 84f);
            fbrt.sizeDelta = new Vector2(780f, 28f);
            _feedbackText = fbGo.AddComponent<TextMeshProUGUI>();
            _feedbackText.fontSize = 14f;
            _feedbackText.fontStyle = FontStyles.Bold;
            _feedbackText.color = new Color(0.95f, 0.90f, 0.78f, 1f);
            _feedbackText.alignment = TextAlignmentOptions.Center;

            GameObject skipGo = new GameObject("Augment_SkipLeaveButton", typeof(RectTransform));
            skipGo.transform.SetParent(root, false);
            RectTransform srt = skipGo.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0.5f, 0f);
            srt.anchorMax = new Vector2(0.5f, 0f);
            srt.pivot = new Vector2(0.5f, 0f);
            srt.anchoredPosition = new Vector2(0f, 26f);
            srt.sizeDelta = new Vector2(340f, 46f);
            IndieHUDTheme.ApplyOakButton(skipGo.AddComponent<Image>(), new Color(0.92f, 0.86f, 0.78f, 1f));
            _skipButton = skipGo.AddComponent<Button>();
            _skipButton.onClick.AddListener(OnSkipButtonClicked);

            GameObject skipLblGo = new GameObject("Label", typeof(RectTransform));
            skipLblGo.transform.SetParent(skipGo.transform, false);
            RectTransform slrt = skipLblGo.GetComponent<RectTransform>();
            slrt.anchorMin = Vector2.zero;
            slrt.anchorMax = Vector2.one;
            slrt.offsetMin = new Vector2(10f, 4f);
            slrt.offsetMax = new Vector2(-10f, -4f);
            TextMeshProUGUI skipLbl = skipLblGo.AddComponent<TextMeshProUGUI>();
            skipLbl.text = "SKIP / LEAVE  (SAVE GOLD)  [ESC]";
            skipLbl.fontSize = 15f;
            skipLbl.fontStyle = FontStyles.Bold;
            skipLbl.color = Color.white;
            skipLbl.alignment = TextAlignmentOptions.Center;
        }
    }
}
