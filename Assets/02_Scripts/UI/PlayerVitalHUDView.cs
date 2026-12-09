using TMPro;
using UnityEngine;
using UnityEngine.UI;
using FindTheLover.Combat;
using FindTheLover.Core;

namespace FindTheLover.UI
{
    /// <summary>
    /// Presentation Layer: Handcrafted Rustic Indie RPG Player Status Plaque at Top-Left.
    /// Displays Quene's pixel portrait, beveled Crimson HP Bar (+ Cyan Shield overlay),
    /// Heart emblem, and a clickable "[E] BAG" oak-brass button to open Inventory & Equipped Gear.
    /// Replaces the cluttered overhead red bar and legacy resource strip.
    /// </summary>
    public class PlayerVitalHUDView : MonoBehaviour
    {
        public static PlayerVitalHUDView Instance { get; private set; }

        private GameObject _panelRoot;
        private Image _hpFillImg;
        private Image _shieldFillImg;
        private TextMeshProUGUI _hpText;
        private TextMeshProUGUI _bagBtnText;
        private Image _goldCoinIconImg;
        private TextMeshProUGUI _goldAmountText;

        private HealthSystem _playerHealth;
        private PlayerGoldWallet _goldWallet;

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
            GameObject hudCanvas = GameObject.Find("HUD_Canvas");
            if (hudCanvas == null) return;

            GameObject host = new GameObject("PlayerVitalHUD_Root", typeof(RectTransform));
            host.transform.SetParent(hudCanvas.transform, false);
            Instance = host.AddComponent<PlayerVitalHUDView>();
            Instance.BuildUI(host.transform);
        }

        private void Start()
        {
            LocateAndSubscribe();
            RefreshBagHotkeyLabel();
            RefreshGoldBadgeIcon();
            GameSettingsManager.OnSettingsChanged += RefreshBagHotkeyLabel;

            if (_panelRoot != null && (GameModalState.IsMainMenuOpen || GameModalState.IsCutscenePlaying))
            {
                _panelRoot.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (_playerHealth != null) _playerHealth.OnHealthChanged -= HandleHealthChanged;
            if (_goldWallet != null) _goldWallet.OnGoldChanged -= HandleGoldChanged;
            GameSettingsManager.OnSettingsChanged -= RefreshBagHotkeyLabel;
            if (Instance == this) Instance = null;
        }

        private void LocateAndSubscribe()
        {
            GameObject player = GameObject.Find("Quene_Player") ?? GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                _playerHealth = player.GetComponentInChildren<HealthSystem>() ?? player.GetComponent<HealthSystem>();
            }
            if (_playerHealth != null)
            {
                _playerHealth.OnHealthChanged += HandleHealthChanged;
                HandleHealthChanged(_playerHealth.CurrentHealth, _playerHealth.MaxHealth);
            }

            _goldWallet = PlayerGoldWallet.EnsureInstance();
            if (_goldWallet != null)
            {
                _goldWallet.OnGoldChanged -= HandleGoldChanged;
                _goldWallet.OnGoldChanged += HandleGoldChanged;
                HandleGoldChanged(_goldWallet.CurrentGold, 0);
            }
        }

        private void HandleGoldChanged(int newBalance, int delta)
        {
            if (_goldAmountText != null)
            {
                _goldAmountText.text = $"{newBalance} G";
            }
            if (_goldCoinIconImg != null && _goldCoinIconImg.sprite == null)
            {
                RefreshGoldBadgeIcon();
            }
        }

        private void RefreshGoldBadgeIcon()
        {
            if (_goldCoinIconImg == null) return;
            if (GameDataManager.Instance != null && GameDataManager.Instance.MasterCatalog != null)
            {
                var coinData = GameDataManager.Instance.MasterCatalog.GetItemById("gold_coin");
                if (coinData != null && coinData.icon != null)
                {
                    _goldCoinIconImg.sprite = coinData.icon;
                    _goldCoinIconImg.color = Color.white;
                    return;
                }
            }
            _goldCoinIconImg.color = new Color(1.00f, 0.84f, 0.22f, 1f);
        }

        private void HandleHealthChanged(float current, float max)
        {
            float safeMax = Mathf.Max(1f, max);
            if (_hpFillImg != null)
            {
                _hpFillImg.fillAmount = Mathf.Clamp01(current / safeMax);
            }
            float shield = _playerHealth != null ? _playerHealth.ShieldPoints : 0f;
            if (_shieldFillImg != null)
            {
                _shieldFillImg.fillAmount = Mathf.Clamp01(shield / safeMax);
                _shieldFillImg.enabled = shield > 0.5f;
            }
            if (_hpText != null)
            {
                int curI = Mathf.CeilToInt(Mathf.Max(0f, current));
                int maxI = Mathf.CeilToInt(safeMax);
                _hpText.text = shield > 0.5f ? $"{curI}/{maxI}  +{Mathf.CeilToInt(shield)}" : $"{curI} / {maxI}";
            }
        }

        private void RefreshBagHotkeyLabel()
        {
            if (_bagBtnText != null)
            {
                _bagBtnText.text = $"[{GameSettingsManager.GetCraftKeyLabel()}] BAG";
            }
        }

        private void OnBagButtonClicked()
        {
            CraftingModalUI modal = FindAnyObjectByType<CraftingModalUI>(FindObjectsInactive.Include);
            if (modal != null)
            {
                if (modal.IsOpen) modal.CloseModal();
                else if (GameModalState.CanOpenCraftingModal()) modal.OpenModal();
            }
        }

        private void BuildUI(Transform root)
        {
            _panelRoot = root.gameObject;
            var cat = IndieHUDTheme.Catalog;

            RectTransform rt = root.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(18f, -16f);
            rt.sizeDelta = new Vector2(326f, 78f);

            Image frameImg = _panelRoot.AddComponent<Image>();
            IndieHUDTheme.ApplyWoodPanel(frameImg);

            // 1. Portrait Frame (Left)
            GameObject portFrame = new GameObject("PortraitFrame", typeof(RectTransform));
            portFrame.transform.SetParent(root, false);
            RectTransform pfrt = portFrame.GetComponent<RectTransform>();
            pfrt.anchorMin = new Vector2(0f, 0.5f);
            pfrt.anchorMax = new Vector2(0f, 0.5f);
            pfrt.pivot = new Vector2(0f, 0.5f);
            pfrt.anchoredPosition = new Vector2(10f, 0f);
            pfrt.sizeDelta = new Vector2(58f, 58f);
            IndieHUDTheme.ApplySlotStyle(portFrame.AddComponent<Image>(), isSelected: true);

            GameObject portImgObj = new GameObject("PortraitSprite", typeof(RectTransform));
            portImgObj.transform.SetParent(portFrame.transform, false);
            RectTransform pirt = portImgObj.GetComponent<RectTransform>();
            pirt.anchorMin = Vector2.zero;
            pirt.anchorMax = Vector2.one;
            pirt.offsetMin = new Vector2(5f, 5f);
            pirt.offsetMax = new Vector2(-5f, -5f);
            Image portImg = portImgObj.AddComponent<Image>();
            portImg.preserveAspect = true;
            if (cat != null && cat.portraitQuene != null) portImg.sprite = cat.portraitQuene;

            // 2. Name + Heart Badge (Top-Right)
            GameObject heartObj = new GameObject("HeartBadge", typeof(RectTransform));
            heartObj.transform.SetParent(root, false);
            RectTransform hrt = heartObj.GetComponent<RectTransform>();
            hrt.anchorMin = new Vector2(0f, 1f);
            hrt.anchorMax = new Vector2(0f, 1f);
            hrt.pivot = new Vector2(0f, 1f);
            hrt.anchoredPosition = new Vector2(78f, -12f);
            hrt.sizeDelta = new Vector2(20f, 20f);
            Image heartImg = heartObj.AddComponent<Image>();
            heartImg.preserveAspect = true;
            if (cat != null && cat.badgeHeart != null) heartImg.sprite = cat.badgeHeart;

            GameObject nameObj = new GameObject("PlayerName", typeof(RectTransform));
            nameObj.transform.SetParent(root, false);
            RectTransform nrt = nameObj.GetComponent<RectTransform>();
            nrt.anchorMin = new Vector2(0f, 1f);
            nrt.anchorMax = new Vector2(0f, 1f);
            nrt.pivot = new Vector2(0f, 1f);
            nrt.anchoredPosition = new Vector2(102f, -11f);
            nrt.sizeDelta = new Vector2(110f, 22f);
            TextMeshProUGUI nameTmp = nameObj.AddComponent<TextMeshProUGUI>();
            nameTmp.text = "QUENE";
            nameTmp.fontSize = 15f;
            nameTmp.fontStyle = FontStyles.Bold;
            nameTmp.color = cat != null ? cat.warmGoldText : new Color(1f, 0.88f, 0.48f, 1f);
            nameTmp.alignment = TextAlignmentOptions.MidlineLeft;

            // 3. Clickable [E] BAG Button (Top-Right Corner)
            GameObject bagBtnGo = new GameObject("QuickBagButton", typeof(RectTransform));
            bagBtnGo.transform.SetParent(root, false);
            RectTransform bbrt = bagBtnGo.GetComponent<RectTransform>();
            bbrt.anchorMin = new Vector2(1f, 1f);
            bbrt.anchorMax = new Vector2(1f, 1f);
            bbrt.pivot = new Vector2(1f, 1f);
            bbrt.anchoredPosition = new Vector2(-10f, -9f);
            bbrt.sizeDelta = new Vector2(88f, 26f);
            IndieHUDTheme.ApplyOakButton(bagBtnGo.AddComponent<Image>());
            Button bagBtn = bagBtnGo.AddComponent<Button>();
            bagBtn.onClick.AddListener(OnBagButtonClicked);

            GameObject bagIcGo = new GameObject("BagIcon", typeof(RectTransform));
            bagIcGo.transform.SetParent(bagBtnGo.transform, false);
            RectTransform birt = bagIcGo.GetComponent<RectTransform>();
            birt.anchorMin = new Vector2(0f, 0.5f);
            birt.anchorMax = new Vector2(0f, 0.5f);
            birt.pivot = new Vector2(0f, 0.5f);
            birt.anchoredPosition = new Vector2(6f, 0f);
            birt.sizeDelta = new Vector2(18f, 18f);
            Image bagIc = bagIcGo.AddComponent<Image>();
            bagIc.preserveAspect = true;
            if (cat != null && cat.badgeBag != null) bagIc.sprite = cat.badgeBag;

            GameObject bagTxtGo = new GameObject("BagLabel", typeof(RectTransform));
            bagTxtGo.transform.SetParent(bagBtnGo.transform, false);
            RectTransform btrt = bagTxtGo.GetComponent<RectTransform>();
            btrt.anchorMin = Vector2.zero;
            btrt.anchorMax = Vector2.one;
            btrt.offsetMin = new Vector2(24f, 0f);
            btrt.offsetMax = new Vector2(-4f, 0f);
            _bagBtnText = bagTxtGo.AddComponent<TextMeshProUGUI>();
            _bagBtnText.fontSize = 12f;
            _bagBtnText.fontStyle = FontStyles.Bold;
            _bagBtnText.color = Color.white;
            _bagBtnText.alignment = TextAlignmentOptions.Center;

            // 4. Beveled Crimson HP Bar + Shield Overlay (Bottom-Right)
            GameObject barFrameGo = new GameObject("HP_BarFrame", typeof(RectTransform));
            barFrameGo.transform.SetParent(root, false);
            RectTransform bfrt = barFrameGo.GetComponent<RectTransform>();
            bfrt.anchorMin = new Vector2(0f, 0f);
            bfrt.anchorMax = new Vector2(1f, 0f);
            bfrt.pivot = new Vector2(0.5f, 0f);
            bfrt.anchoredPosition = new Vector2(34f, 12f);
            bfrt.sizeDelta = new Vector2(-88f, 24f);
            IndieHUDTheme.ApplyBarFrame(barFrameGo.AddComponent<Image>());

            GameObject hpFillGo = new GameObject("HP_Fill", typeof(RectTransform));
            hpFillGo.transform.SetParent(barFrameGo.transform, false);
            RectTransform hfrt = hpFillGo.GetComponent<RectTransform>();
            hfrt.anchorMin = Vector2.zero;
            hfrt.anchorMax = Vector2.one;
            hfrt.offsetMin = new Vector2(4f, 4f);
            hfrt.offsetMax = new Vector2(-4f, -4f);
            _hpFillImg = hpFillGo.AddComponent<Image>();
            IndieHUDTheme.ApplyBarFill(_hpFillImg, cat != null ? cat.crimsonHpFill : new Color(0.84f, 0.18f, 0.24f, 1f));

            GameObject shFillGo = new GameObject("Shield_Fill", typeof(RectTransform));
            shFillGo.transform.SetParent(barFrameGo.transform, false);
            RectTransform sfrt = shFillGo.GetComponent<RectTransform>();
            sfrt.anchorMin = new Vector2(0f, 0f);
            sfrt.anchorMax = new Vector2(1f, 0.35f);
            sfrt.offsetMin = new Vector2(4f, 2f);
            sfrt.offsetMax = new Vector2(-4f, 0f);
            _shieldFillImg = shFillGo.AddComponent<Image>();
            IndieHUDTheme.ApplyBarFill(_shieldFillImg, cat != null ? cat.cyanShieldFill : new Color(0.24f, 0.84f, 0.96f, 1f));
            _shieldFillImg.enabled = false;

            GameObject hpTxtGo = new GameObject("HP_Text", typeof(RectTransform));
            hpTxtGo.transform.SetParent(barFrameGo.transform, false);
            RectTransform htrt = hpTxtGo.GetComponent<RectTransform>();
            htrt.anchorMin = Vector2.zero;
            htrt.anchorMax = Vector2.one;
            htrt.offsetMin = Vector2.zero;
            htrt.offsetMax = Vector2.zero;
            _hpText = hpTxtGo.AddComponent<TextMeshProUGUI>();
            _hpText.text = "100 / 100";
            _hpText.fontSize = 12.5f;
            _hpText.fontStyle = FontStyles.Bold;
            _hpText.color = Color.white;
            _hpText.alignment = TextAlignmentOptions.Center;

            // 5. Handcrafted Wood-Brass Gold Wallet Pill docked cleanly to the right of Quene's Vital Plaque
            GameObject goldPillGo = new GameObject("GoldWallet_Pill", typeof(RectTransform));
            goldPillGo.transform.SetParent(root, false);
            RectTransform gprt = goldPillGo.GetComponent<RectTransform>();
            gprt.anchorMin = new Vector2(1f, 0.5f);
            gprt.anchorMax = new Vector2(1f, 0.5f);
            gprt.pivot = new Vector2(0f, 0.5f);
            gprt.anchoredPosition = new Vector2(10f, 0f);
            gprt.sizeDelta = new Vector2(114f, 40f);
            IndieHUDTheme.ApplyWoodPanel(goldPillGo.AddComponent<Image>());

            GameObject coinIconGo = new GameObject("GoldCoinIcon", typeof(RectTransform));
            coinIconGo.transform.SetParent(goldPillGo.transform, false);
            RectTransform cirt = coinIconGo.GetComponent<RectTransform>();
            cirt.anchorMin = new Vector2(0f, 0.5f);
            cirt.anchorMax = new Vector2(0f, 0.5f);
            cirt.pivot = new Vector2(0f, 0.5f);
            cirt.anchoredPosition = new Vector2(9f, 0f);
            cirt.sizeDelta = new Vector2(24f, 24f);
            _goldCoinIconImg = coinIconGo.AddComponent<Image>();
            _goldCoinIconImg.preserveAspect = true;
            RefreshGoldBadgeIcon();

            GameObject goldValGo = new GameObject("GoldAmountText", typeof(RectTransform));
            goldValGo.transform.SetParent(goldPillGo.transform, false);
            RectTransform gvrt = goldValGo.GetComponent<RectTransform>();
            gvrt.anchorMin = Vector2.zero;
            gvrt.anchorMax = Vector2.one;
            gvrt.offsetMin = new Vector2(36f, 2f);
            gvrt.offsetMax = new Vector2(-8f, -2f);
            _goldAmountText = goldValGo.AddComponent<TextMeshProUGUI>();
            _goldAmountText.text = "0 G";
            _goldAmountText.fontSize = 15f;
            _goldAmountText.fontStyle = FontStyles.Bold;
            _goldAmountText.color = cat != null ? cat.warmGoldText : new Color(1f, 0.88f, 0.42f, 1f);
            _goldAmountText.alignment = TextAlignmentOptions.MidlineLeft;
        }
    }
}
