using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using FindTheLover.Core;
using FindTheLover.Crafting;
using FindTheLover.Items;

namespace FindTheLover.UI
{
    /// <summary>
    /// Presentation Layer: Compact Icon-First Rustic Wood-Brass Smelting Furnace Modal opened via [F] near a Furnace.
    /// Converts mined raw ores (Iron Ore, Obsidian Shard, Amber Crystal) + Wood fuel into refined Ingots.
    /// </summary>
    public class SmeltingModalUI : MonoBehaviour
    {
        public static SmeltingModalUI Instance { get; private set; }

        private GameObject _rootBackdrop;
        private FurnaceStation _activeFurnace;
        private InventorySystem _playerInventory;
        private Image _progressFillImg;
        private TextMeshProUGUI _progressText;
        private TextMeshProUGUI _fuelCountText;

        private readonly TextMeshProUGUI[] _oreCountTexts = new TextMeshProUGUI[3];
        private readonly Button[] _smeltButtons = new Button[3];
        private readonly Image[] _oreIcons = new Image[3];
        private readonly Image[] _ingotIcons = new Image[3];

        private bool _isOpen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        public static void OpenForFurnace(FurnaceStation furnace)
        {
            EnsureInstance();
            if (Instance != null && furnace != null)
            {
                Instance.Open(furnace);
            }
        }

        private static void EnsureInstance()
        {
            if (Instance != null) return;
            GameObject hud = GameObject.Find("HUD_Canvas");
            if (hud == null) return;

            GameObject host = new GameObject("SmeltingModal_Root", typeof(RectTransform));
            host.transform.SetParent(hud.transform, false);
            Instance = host.AddComponent<SmeltingModalUI>();
            Instance.BuildUI(host.transform);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_isOpen) GameModalState.IsCraftingOpen = false;
        }

        private void Update()
        {
            if (!_isOpen) return;

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                GameModalState.LastEscapeConsumedFrame = Time.frameCount;
                Close();
                return;
            }

            RefreshLiveState();
        }

        private void Open(FurnaceStation furnace)
        {
            if (_rootBackdrop == null) return;
            _activeFurnace = furnace;
            _playerInventory = FindAnyObjectByType<InventorySystem>();
            _isOpen = true;
            GameModalState.IsCraftingOpen = true;
            _rootBackdrop.SetActive(true);
            _rootBackdrop.transform.SetAsLastSibling();
            MainMenuModalUI.SetGameplayControlsEnabled(false);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            RefreshLiveState();
        }

        public void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            GameModalState.IsCraftingOpen = false;
            if (_rootBackdrop != null) _rootBackdrop.SetActive(false);
            if (!GameModalState.IsAnyModalBlockingGameplay)
            {
                MainMenuModalUI.SetGameplayControlsEnabled(true);
            }
        }

        private void RefreshLiveState()
        {
            if (_activeFurnace == null) { Close(); return; }

            var catalog = GameDataManager.Instance?.MasterCatalog;
            ItemDataSO wood = catalog?.GetItemById("wood");
            int woodCount = (_playerInventory != null && wood != null) ? _playerInventory.GetItemCount(wood) : 0;
            if (_fuelCountText != null) _fuelCountText.text = $"FUEL (WOOD): {woodCount}";

            if (_activeFurnace.IsSmelting)
            {
                float p = _activeFurnace.SmeltProgress01;
                if (_progressFillImg != null) _progressFillImg.fillAmount = p;
                if (_progressText != null) _progressText.text = $"SMELTING {_activeFurnace.ActiveJob.DisplayTitle.ToUpperInvariant()}... {Mathf.RoundToInt(p * 100f)}%";
            }
            else
            {
                if (_progressFillImg != null) _progressFillImg.fillAmount = 0f;
                if (_progressText != null) _progressText.text = "IDLE — SELECT ORE TO SMELT";
            }

            for (int i = 0; i < FurnaceStation.SmeltRecipes.Length && i < 3; i++)
            {
                var r = FurnaceStation.SmeltRecipes[i];
                ItemDataSO ore = catalog?.GetItemById(r.OreItemId);
                ItemDataSO ingot = catalog?.GetItemById(r.IngotItemId);
                int ownedOre = (_playerInventory != null && ore != null) ? _playerInventory.GetItemCount(ore) : 0;

                if (_oreIcons[i] != null && ore != null && ore.icon != null) _oreIcons[i].sprite = ore.icon;
                if (_ingotIcons[i] != null && ingot != null && ingot.icon != null) _ingotIcons[i].sprite = ingot.icon;

                bool canSmelt = _activeFurnace.CanStartSmelt(i, _playerInventory);
                string col = ownedOre >= 1 ? "#88FF9E" : "#FF8877";
                if (_oreCountTexts[i] != null)
                {
                    _oreCountTexts[i].text = $"<b>{r.DisplayTitle}</b>\n<size=11><color={col}>Ore: {ownedOre}/1</color>  •  Wood: {r.FuelWoodCost}</size>";
                }
                if (_smeltButtons[i] != null) _smeltButtons[i].interactable = canSmelt;
            }
        }

        private void BuildUI(Transform root)
        {
            _rootBackdrop = root.gameObject;
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            _rootBackdrop.AddComponent<Image>().color = new Color(0.04f, 0.03f, 0.02f, 0.65f);

            GameObject card = new GameObject("FurnaceCard", typeof(RectTransform));
            card.transform.SetParent(root, false);
            card.GetComponent<RectTransform>().sizeDelta = new Vector2(520f, 380f);
            IndieHUDTheme.ApplyWoodPanel(card.AddComponent<Image>());

            CreateText("Title", card.transform, "SMELTING FURNACE", 20f, FontStyles.Bold, new Color(1f, 0.78f, 0.36f, 1f),
                new Vector2(-95f, 158f), new Vector2(280f, 30f), TextAlignmentOptions.MidlineLeft);

            _fuelCountText = CreateText("FuelCount", card.transform, "FUEL: 0", 12.5f, FontStyles.Bold, new Color(0.95f, 0.86f, 0.62f, 1f),
                new Vector2(120f, 158f), new Vector2(150f, 26f), TextAlignmentOptions.MidlineRight);

            Button closeBtn = CreateBtn(card.transform, "CloseBtn", "X", new Vector2(226f, 158f), new Vector2(34f, 28f), new Color(1f, 0.66f, 0.62f, 1f));
            closeBtn.onClick.AddListener(Close);

            // Live Smelting Progress Bar
            GameObject barBg = new GameObject("ProgressBarBg", typeof(RectTransform));
            barBg.transform.SetParent(card.transform, false);
            barBg.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 114f);
            barBg.GetComponent<RectTransform>().sizeDelta = new Vector2(468f, 28f);
            IndieHUDTheme.ApplyBarFrame(barBg.AddComponent<Image>());

            GameObject fillGo = new GameObject("Fill", typeof(RectTransform));
            fillGo.transform.SetParent(barBg.transform, false);
            RectTransform frt = fillGo.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = Vector2.one;
            frt.offsetMin = new Vector2(4f, 4f);
            frt.offsetMax = new Vector2(-4f, -4f);
            _progressFillImg = fillGo.AddComponent<Image>();
            IndieHUDTheme.ApplyBarFill(_progressFillImg, new Color(0.98f, 0.56f, 0.14f, 1f));
            _progressFillImg.fillAmount = 0f;

            _progressText = CreateText("ProgressText", barBg.transform, "IDLE", 12f, FontStyles.Bold, Color.white,
                Vector2.zero, new Vector2(450f, 24f), TextAlignmentOptions.Center);

            // 3 Ore -> Ingot Rows
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                GameObject row = new GameObject($"SmeltRow_{i}", typeof(RectTransform));
                row.transform.SetParent(card.transform, false);
                row.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 42f - i * 82f);
                row.GetComponent<RectTransform>().sizeDelta = new Vector2(468f, 70f);
                IndieHUDTheme.ApplyParchmentPanel(row.AddComponent<Image>());

                GameObject oreGo = new GameObject("OreIcon", typeof(RectTransform));
                oreGo.transform.SetParent(row.transform, false);
                oreGo.GetComponent<RectTransform>().anchoredPosition = new Vector2(-196f, 0f);
                oreGo.GetComponent<RectTransform>().sizeDelta = new Vector2(42f, 42f);
                _oreIcons[i] = oreGo.AddComponent<Image>();
                _oreIcons[i].preserveAspect = true;

                CreateText("Arrow", row.transform, "->", 16f, FontStyles.Bold, new Color(1f, 0.80f, 0.34f, 1f),
                    new Vector2(-156f, 0f), new Vector2(26f, 26f), TextAlignmentOptions.Center);

                GameObject ingGo = new GameObject("IngotIcon", typeof(RectTransform));
                ingGo.transform.SetParent(row.transform, false);
                ingGo.GetComponent<RectTransform>().anchoredPosition = new Vector2(-116f, 0f);
                ingGo.GetComponent<RectTransform>().sizeDelta = new Vector2(42f, 42f);
                _ingotIcons[i] = ingGo.AddComponent<Image>();
                _ingotIcons[i].preserveAspect = true;

                _oreCountTexts[i] = CreateText("Info", row.transform, "", 13f, FontStyles.Normal, Color.white,
                    new Vector2(24f, 0f), new Vector2(210f, 50f), TextAlignmentOptions.MidlineLeft);

                Button btn = CreateBtn(row.transform, "SmeltBtn", "SMELT", new Vector2(180f, 0f), new Vector2(82f, 36f), new Color(1.0f, 0.78f, 0.44f, 1f));
                btn.onClick.AddListener(() =>
                {
                    if (_activeFurnace != null && _activeFurnace.TryStartSmelt(idx, _playerInventory))
                    {
                        RefreshLiveState();
                    }
                });
                _smeltButtons[i] = btn;
            }

            _rootBackdrop.SetActive(false);
        }

        private static TextMeshProUGUI CreateText(string n, Transform p, string txt, float sz, FontStyles st, Color col, Vector2 pos, Vector2 dims, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(n, typeof(RectTransform));
            go.transform.SetParent(p, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = dims;
            TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
            t.text = txt;
            t.fontSize = sz;
            t.fontStyle = st;
            t.color = col;
            t.alignment = align;
            return t;
        }

        private static Button CreateBtn(Transform p, string n, string lbl, Vector2 pos, Vector2 size, Color tint)
        {
            GameObject go = new GameObject(n, typeof(RectTransform));
            go.transform.SetParent(p, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            IndieHUDTheme.ApplyOakButton(go.AddComponent<Image>(), tint);
            Button b = go.AddComponent<Button>();
            CreateText("Label", go.transform, lbl, 12.5f, FontStyles.Bold, Color.white, Vector2.zero, size, TextAlignmentOptions.Center);
            return b;
        }
    }
}
