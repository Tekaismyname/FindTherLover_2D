using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using FindTheLover.Combat;
using FindTheLover.Core;
using FindTheLover.Crafting;
using FindTheLover.Crafting.Data;
using FindTheLover.Environment;
using FindTheLover.Environment.Puzzles;
using FindTheLover.Equipment.Data;
using FindTheLover.Items;
using FindTheLover.Player;
using FindTherLover.Player;

namespace FindTheLover.UI
{
    /// <summary>
    /// Presentation & Guidance Layer: Polished Top-Left Survival Objectives HUD linked dynamically
    /// to nearby world objects (Branches, Fiber, Oak Trees, Rocks, Workbenches, Puzzles) via InteractPromptUI.
    /// Zero-GC Event-Driven checklist + low-frequency (5Hz) contextual world guidance.
    /// </summary>
    public class ObjectiveTrackerUI : MonoBehaviour
    {
        public static ObjectiveTrackerUI Instance { get; private set; }

        private GameObject _panelRoot;
        private TextMeshProUGUI _activeHintBannerText;
        private TextMeshProUGUI _objectivesText;
        private GameObject _workbenchBadge;
        private TextMeshProUGUI _workbenchBadgeText;

        private Transform _playerTransform;
        private InventorySystem _inventory;
        private PlayerHotbarController _hotbar;
        private PlayerEquipment _equipment;
        private PlayerTorchController _torch;

        private bool _hasForagedStarter;
        private bool _hasCraftedRopeAndTool;
        private bool _hasBuiltWorkbench;
        private bool _hasUpgradedGear;
        private bool _hasSoulFlame;
        private bool _hasBurnedThornGate;
        private bool _lastNearWorkbench;
        private bool _showingWorldHint;
        private bool _isCollapsed;
        private float _nextScanTime;

        private static readonly Collider[] NearbyBuffer = new Collider[24];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap() => EnsureBootstrapped();

        public static void EnsureBootstrapped()
        {
            if (Instance != null) return;
            GameObject hudCanvas = GameObject.Find("HUD_Canvas");
            if (hudCanvas == null) return;

            GameObject host = new GameObject("ObjectiveTracker_Root", typeof(RectTransform));
            host.transform.SetParent(hudCanvas.transform, false);
            Instance = host.AddComponent<ObjectiveTrackerUI>();
            Instance.BuildUI(host.transform);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Start()
        {
            LocateAndSubscribe();
            EvaluateProgressFromCurrentState();
            RefreshDisplay();

            if (_panelRoot != null && (GameModalState.IsMainMenuOpen || GameModalState.IsCutscenePlaying))
            {
                _panelRoot.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (_inventory != null) _inventory.OnInventoryChanged -= HandleStateChanged;
            if (_hotbar != null) _hotbar.OnHotbarChanged -= HandleHotbarChanged;
            if (_torch != null) _torch.OnFlameTypeChanged -= HandleFlameChanged;
            if (CraftingForge.Instance != null)
            {
                CraftingForge.Instance.OnItemCrafted -= HandleItemCrafted;
                CraftingForge.Instance.OnWorkbenchBuilt -= HandleWorkbenchBuilt;
            }
            GameSettingsManager.OnSettingsChanged -= RefreshDisplay;
            InteractPromptUI.HidePrompt(this);
        }

        private void Update()
        {
            if (_panelRoot == null || !_panelRoot.activeInHierarchy)
            {
                ClearWorldGuidancePrompt();
                return;
            }

            if (GameModalState.IsAnyModalBlockingGameplay)
            {
                ClearWorldGuidancePrompt();
                return;
            }

            // Optional [H] toggle to fold/unfold the Quest Scroll for an uncluttered cinematic screen
            if (Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame)
            {
                _isCollapsed = !_isCollapsed;
                if (_objectivesText != null) _objectivesText.gameObject.SetActive(!_isCollapsed);
                RectTransform prt = _panelRoot.GetComponent<RectTransform>();
                if (prt != null) prt.sizeDelta = new Vector2(326f, _isCollapsed ? 48f : 196f);
            }

            if (Time.unscaledTime < _nextScanTime) return;
            _nextScanTime = Time.unscaledTime + 0.20f;

            // 1. Check Thorn Gate completion
            if (!_hasBurnedThornGate)
            {
                var gates = FindObjectsByType<ThornBarrierGate>(FindObjectsInactive.Include);
                for (int i = 0; i < gates.Length; i++)
                {
                    if (gates[i] != null && gates[i].IsBurned)
                    {
                        _hasBurnedThornGate = true;
                        RefreshDisplay();
                        break;
                    }
                }
            }

            // 2. Workbench Proximity Badge
            bool nearWb = CraftingForge.Instance != null && CraftingForge.Instance.IsPlayerNearWorkbench();
            if (nearWb != _lastNearWorkbench)
            {
                _lastNearWorkbench = nearWb;
                if (_workbenchBadge != null) _workbenchBadge.SetActive(nearWb);
                if (_workbenchBadgeText != null)
                {
                    _workbenchBadgeText.text = $"WORKBENCH READY  —  PRESS [{GameSettingsManager.GetCraftKeyLabel()}]";
                }
            }

            // 3. Contextual World Guidance when walking near Trees / Rocks matching current Objective
            UpdateContextualResourceGuidance();
        }

        private void UpdateContextualResourceGuidance()
        {
            if (_playerTransform == null)
            {
                GameObject p = GameObject.Find("Quene_Player") ?? GameObject.FindGameObjectWithTag("Player");
                if (p != null) _playerTransform = p.transform;
                if (_playerTransform == null) return;
            }

            int hitCount = Physics.OverlapSphereNonAlloc(_playerTransform.position, 4.2f, NearbyBuffer);
            ResourceNode nearestNode = null;
            float bestDist = float.MaxValue;

            for (int i = 0; i < hitCount; i++)
            {
                Collider c = NearbyBuffer[i];
                if (c == null) continue;
                ResourceNode node = c.GetComponentInParent<ResourceNode>();
                if (node == null || node.IsDead) continue;

                float d = Vector3.Distance(_playerTransform.position, node.transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    nearestNode = node;
                }
            }

            if (nearestNode == null || nearestNode.ResourceData == null)
            {
                ClearWorldGuidancePrompt();
                return;
            }

            string cKey = GameSettingsManager.GetCraftKeyLabel();
            HarvestToolType reqTool = nearestNode.ResourceData.requiredTool;
            string nodeName = nearestNode.ResourceData.resourceName.ToUpperInvariant();

            EquipmentItemDataSO held = _equipment != null ? _equipment.CurrentEquippedData : null;
            bool hasAxeInHotbar = _hotbar != null && _hotbar.GetEquipmentInSlot(1) != null;
            bool hasPickInHotbar = _hotbar != null && _hotbar.GetEquipmentInSlot(2) != null;

            string msg = null;
            Color accent = new Color(1.0f, 0.85f, 0.32f, 0.98f);

            if (reqTool == HarvestToolType.Axe)
            {
                if (held != null && held.equipmentType == EquipmentType.Axe)
                {
                    msg = $"[LMB] CHOP {nodeName} FOR WOOD LOGS";
                    accent = new Color(0.55f, 0.95f, 0.48f, 0.98f);
                }
                else if (hasAxeInHotbar)
                {
                    msg = $"PRESS [2] TO EQUIP AXE & CHOP {nodeName}";
                }
                else
                {
                    msg = $"CRAFT WOOD AXE FIRST [{cKey}]  (3 Branch + 2 Stone + 1 Rope)";
                    accent = new Color(1.0f, 0.68f, 0.28f, 0.98f);
                }
            }
            else if (reqTool == HarvestToolType.Pickaxe)
            {
                if (held != null && held.equipmentType == EquipmentType.Pickaxe)
                {
                    msg = $"[LMB] MINE {nodeName}";
                    accent = new Color(0.55f, 0.95f, 0.48f, 0.98f);
                }
                else if (hasPickInHotbar)
                {
                    msg = $"PRESS [3] TO EQUIP PICKAXE & MINE {nodeName}";
                }
                else
                {
                    msg = $"CRAFT PICKAXE FIRST [{cKey}] TO MINE {nodeName}";
                    accent = new Color(1.0f, 0.68f, 0.28f, 0.98f);
                }
            }

            if (!string.IsNullOrEmpty(msg))
            {
                _showingWorldHint = true;
                InteractPromptUI.ShowPrompt(this, msg, accent);
            }
            else
            {
                ClearWorldGuidancePrompt();
            }
        }

        private void ClearWorldGuidancePrompt()
        {
            if (_showingWorldHint)
            {
                _showingWorldHint = false;
                InteractPromptUI.HidePrompt(this);
            }
        }

        /// <summary>
        /// Builds a contextual hint suffix for ground forageables (used by ForageableGroundPickup).
        /// </summary>
        public string GetObjectiveSuffixForPickup(ItemDataSO item)
        {
            if (item == null || _inventory == null) return string.Empty;
            string id = (item.itemId ?? string.Empty).ToLowerInvariant();
            string nm = (item.itemName ?? string.Empty).ToLowerInvariant();

            if (!_hasCraftedRopeAndTool)
            {
                if (id.Contains("fiber") || nm.Contains("fiber"))
                {
                    int cur = CountByKeyword("fiber");
                    return $"  (Objective: {cur}/2 for Rope)";
                }
                if (id.Contains("branch") || nm.Contains("branch"))
                {
                    int cur = CountByKeyword("branch");
                    return $"  (Objective: {cur}/3 for Wood Axe)";
                }
                if (id.Contains("stone") || nm.Contains("stone"))
                {
                    int cur = CountByKeyword("stone");
                    return $"  (Objective: {cur}/2 for Wood Axe)";
                }
            }
            if (id.Contains("berr") || id.Contains("mushroom") || id.Contains("apple"))
            {
                return "  (Foraged Food -> Eat [5])";
            }
            return string.Empty;
        }

        public void ResetMilestonesForNewSurvival()
        {
            _hasForagedStarter = false;
            _hasCraftedRopeAndTool = false;
            _hasBuiltWorkbench = false;
            _hasUpgradedGear = false;
            _hasSoulFlame = false;
            _hasBurnedThornGate = false;
            _lastNearWorkbench = false;
            ClearWorldGuidancePrompt();
            if (_workbenchBadge != null) _workbenchBadge.SetActive(false);
            RefreshDisplay();
        }

        private void LocateAndSubscribe()
        {
            _hotbar = FindAnyObjectByType<PlayerHotbarController>();
            _inventory = _hotbar != null ? _hotbar.GetComponent<InventorySystem>() : FindAnyObjectByType<InventorySystem>();
            _equipment = _hotbar != null ? _hotbar.GetComponent<PlayerEquipment>() : FindAnyObjectByType<PlayerEquipment>();
            _torch = _hotbar != null ? _hotbar.GetComponent<PlayerTorchController>() : FindAnyObjectByType<PlayerTorchController>();
            if (_hotbar != null) _playerTransform = _hotbar.transform;

            if (_inventory != null) _inventory.OnInventoryChanged += HandleStateChanged;
            if (_hotbar != null) _hotbar.OnHotbarChanged += HandleHotbarChanged;
            if (_torch != null) _torch.OnFlameTypeChanged += HandleFlameChanged;
            if (CraftingForge.Instance != null)
            {
                CraftingForge.Instance.OnItemCrafted += HandleItemCrafted;
                CraftingForge.Instance.OnWorkbenchBuilt += HandleWorkbenchBuilt;
            }
            GameSettingsManager.OnSettingsChanged += RefreshDisplay;
        }

        private void HandleStateChanged()
        {
            EvaluateProgressFromCurrentState();
            RefreshDisplay();
        }

        private void HandleHotbarChanged(int _) => HandleStateChanged();

        private void HandleFlameChanged(TorchFlameType flame)
        {
            if (flame == TorchFlameType.SoulFlame) _hasSoulFlame = true;
            RefreshDisplay();
        }

        private void HandleItemCrafted(CraftingRecipeSO recipe)
        {
            if (recipe == null) return;
            if (recipe.resultEquipment != null)
            {
                if (recipe.resultEquipment.materialTier == WeaponMaterialTier.Wood) _hasCraftedRopeAndTool = true;
                if ((int)recipe.resultEquipment.materialTier >= (int)WeaponMaterialTier.Stone) _hasUpgradedGear = true;
            }
            if (recipe.spawnsWorkbenchOnCraft) _hasBuiltWorkbench = true;
            RefreshDisplay();
        }

        private void HandleWorkbenchBuilt(WorkbenchStation _)
        {
            _hasBuiltWorkbench = true;
            RefreshDisplay();
        }

        private void EvaluateProgressFromCurrentState()
        {
            if (_inventory != null)
            {
                int br = CountByKeyword("branch");
                int fb = CountByKeyword("fiber");
                int st = CountByKeyword("stone");
                int rp = CountByKeyword("rope");
                if ((br >= 3 && st >= 2 && (fb >= 2 || rp >= 1)) || CountByKeyword("wood") >= 4)
                {
                    _hasForagedStarter = true;
                }
            }

            if (_hotbar != null)
            {
                for (int i = 0; i < 3; i++)
                {
                    EquipmentItemDataSO eq = _hotbar.GetEquipmentInSlot(i);
                    if (eq == null) continue;
                    _hasForagedStarter = true;
                    _hasCraftedRopeAndTool = true;
                    if ((int)eq.materialTier >= (int)WeaponMaterialTier.Stone) _hasUpgradedGear = true;
                }
            }

            if (WorkbenchStation.ActiveCount > 0)
            {
                _hasForagedStarter = true;
                _hasCraftedRopeAndTool = true;
                _hasBuiltWorkbench = true;
            }
            if (_torch != null && _torch.CurrentFlameType == TorchFlameType.SoulFlame) _hasSoulFlame = true;
        }

        public void RefreshDisplay()
        {
            if (_objectivesText == null) return;

            string iKey = GameSettingsManager.GetInteractKeyLabel();
            string cKey = GameSettingsManager.GetCraftKeyLabel();

            int br = CountByKeyword("branch");
            int fb = CountByKeyword("fiber");
            int rp = CountByKeyword("rope");
            int st = CountByKeyword("stone");
            int wd = CountByKeyword("wood");

            // Spotlight Active Next-Action Banner
            if (_activeHintBannerText != null)
            {
                if (!_hasForagedStarter)
                    _activeHintBannerText.text = $"NEXT: Forage [{iKey}]  Fiber {fb}/2 • Branch {br}/3 • Stone {st}/2";
                else if (!_hasCraftedRopeAndTool)
                    _activeHintBannerText.text = $"NEXT: Press [{cKey}] -> Craft Rope & Wood Axe!";
                else if (!_hasBuiltWorkbench)
                    _activeHintBannerText.text = $"NEXT: Chop Oak Trees (Wood {wd}/4, Stone {st}/3, Rope {rp}/2) -> Build Bench";
                else if (!_hasUpgradedGear)
                    _activeHintBannerText.text = $"NEXT: Stand near Workbench [{cKey}] -> Forge Stone / Iron Gear";
                else if (!_hasSoulFlame)
                    _activeHintBannerText.text = $"NEXT: Cross East Bridge -> Claim Cyan Soul Flame [{iKey}]";
                else if (!_hasBurnedThornGate)
                    _activeHintBannerText.text = $"NEXT: Burn the Thorn Barrier Gate in Toxic Swamp [{iKey}]";
                else
                    _activeHintBannerText.text = "ALL ISLAND MILESTONES COMPLETE!";
            }

            StringBuilder sb = new StringBuilder(380);
            AppendStep(sb, _hasForagedStarter, !_hasForagedStarter, $"Forage Fiber, Branches & Stones [{iKey}]");
            AppendStep(sb, _hasCraftedRopeAndTool, _hasForagedStarter && !_hasCraftedRopeAndTool, $"Craft Hemp Rope & Wood Axe [{cKey}]");
            AppendStep(sb, _hasBuiltWorkbench, _hasCraftedRopeAndTool && !_hasBuiltWorkbench, $"Chop Oak Trees & Build Workbench [{cKey}]");
            AppendStep(sb, _hasUpgradedGear, _hasBuiltWorkbench && !_hasUpgradedGear, $"Forge Stone / Iron Tools at Workbench");
            AppendStep(sb, _hasSoulFlame, _hasUpgradedGear && !_hasSoulFlame, $"Cross East Bridge & Claim Soul Flame");
            AppendStep(sb, _hasBurnedThornGate, _hasSoulFlame && !_hasBurnedThornGate, $"Burn Thorn Barrier Gate [{iKey}]");
            _objectivesText.text = sb.ToString();
        }

        private static void AppendStep(StringBuilder sb, bool done, bool isCurrent, string text)
        {
            if (done)
            {
                sb.Append("<color=#66EE99>[v] <s>").Append(text).AppendLine("</s></color>");
            }
            else if (isCurrent)
            {
                sb.Append("<b><color=#FFE074>> ").Append(text).AppendLine("</color></b>");
            }
            else
            {
                sb.Append("<color=#9DB0C6>[ ] ").Append(text).AppendLine("</color>");
            }
        }

        private int CountByKeyword(string keyword)
        {
            if (_inventory == null) return 0;
            int total = 0;
            var slots = _inventory.Slots;
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                if (s == null || s.itemData == null) continue;
                string id = (s.itemData.itemId ?? string.Empty).ToLowerInvariant();
                string nm = (s.itemData.itemName ?? string.Empty).ToLowerInvariant();
                if (id.Contains(keyword) || nm.Contains(keyword)) total += s.quantity;
            }
            return total;
        }

        private void BuildUI(Transform root)
        {
            _panelRoot = root.gameObject;
            var cat = IndieHUDTheme.Catalog;

            RectTransform rt = root.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(18f, -102f); // Sits cleanly below PlayerVitalHUDView (y=-16, h=78)
            rt.sizeDelta = new Vector2(326f, 196f);

            Image bg = _panelRoot.AddComponent<Image>();
            IndieHUDTheme.ApplyParchmentPanel(bg);

            // Header Spotlight Bar (Warm Carved Dark-Oak Band + [H] Hide hint)
            GameObject hdr = new GameObject("ObjectiveSpotlight", typeof(RectTransform));
            hdr.transform.SetParent(root, false);
            RectTransform hrt = hdr.GetComponent<RectTransform>();
            hrt.anchorMin = new Vector2(0f, 1f);
            hrt.anchorMax = new Vector2(1f, 1f);
            hrt.pivot = new Vector2(0.5f, 1f);
            hrt.anchoredPosition = new Vector2(0f, -6f);
            hrt.sizeDelta = new Vector2(-14f, 38f);
            hdr.AddComponent<Image>().color = new Color(0.14f, 0.09f, 0.06f, 0.72f);

            GameObject hTxt = new GameObject("SpotlightText", typeof(RectTransform));
            hTxt.transform.SetParent(hdr.transform, false);
            RectTransform htrt = hTxt.GetComponent<RectTransform>();
            htrt.anchorMin = Vector2.zero;
            htrt.anchorMax = Vector2.one;
            htrt.offsetMin = new Vector2(8f, 2f);
            htrt.offsetMax = new Vector2(-8f, -2f);
            _activeHintBannerText = hTxt.AddComponent<TextMeshProUGUI>();
            _activeHintBannerText.fontSize = 12f;
            _activeHintBannerText.fontStyle = FontStyles.Bold;
            _activeHintBannerText.color = cat != null ? cat.warmGoldText : new Color(1.0f, 0.88f, 0.48f, 1f);
            _activeHintBannerText.alignment = TextAlignmentOptions.MidlineLeft;

            // Objectives Checklist
            GameObject objTxtGo = new GameObject("ObjectivesText", typeof(RectTransform));
            objTxtGo.transform.SetParent(root, false);
            RectTransform otr = objTxtGo.GetComponent<RectTransform>();
            otr.anchorMin = new Vector2(0f, 0f);
            otr.anchorMax = new Vector2(1f, 1f);
            otr.offsetMin = new Vector2(14f, 10f);
            otr.offsetMax = new Vector2(-12f, -48f);
            _objectivesText = objTxtGo.AddComponent<TextMeshProUGUI>();
            _objectivesText.fontSize = 12.5f;
            _objectivesText.lineSpacing = 4.0f;
            _objectivesText.color = cat != null ? cat.parchmentText : new Color(0.95f, 0.90f, 0.80f, 1f);
            _objectivesText.alignment = TextAlignmentOptions.TopLeft;

            // Workbench Ready Badge below scroll
            _workbenchBadge = new GameObject("WorkbenchBadge", typeof(RectTransform));
            _workbenchBadge.transform.SetParent(root, false);
            RectTransform wbr = _workbenchBadge.GetComponent<RectTransform>();
            wbr.anchorMin = new Vector2(0f, 0f);
            wbr.anchorMax = new Vector2(1f, 0f);
            wbr.pivot = new Vector2(0.5f, 1f);
            wbr.anchoredPosition = new Vector2(0f, -6f);
            wbr.sizeDelta = new Vector2(0f, 30f);
            IndieHUDTheme.ApplyOakButton(_workbenchBadge.AddComponent<Image>(), new Color(0.75f, 1.0f, 0.78f, 1f));

            GameObject wbTxtGo = new GameObject("Label", typeof(RectTransform));
            wbTxtGo.transform.SetParent(_workbenchBadge.transform, false);
            RectTransform wbtr = wbTxtGo.GetComponent<RectTransform>();
            wbtr.anchorMin = Vector2.zero;
            wbtr.anchorMax = Vector2.one;
            wbtr.offsetMin = Vector2.zero;
            wbtr.offsetMax = Vector2.zero;
            _workbenchBadgeText = wbTxtGo.AddComponent<TextMeshProUGUI>();
            _workbenchBadgeText.fontSize = 12f;
            _workbenchBadgeText.fontStyle = FontStyles.Bold;
            _workbenchBadgeText.color = Color.white;
            _workbenchBadgeText.alignment = TextAlignmentOptions.Center;
            _workbenchBadge.SetActive(false);
        }
    }
}
