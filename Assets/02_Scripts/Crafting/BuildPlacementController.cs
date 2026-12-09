using System;
using UnityEngine;
using UnityEngine.InputSystem;
using FindTheLover.Audio;
using FindTheLover.Audio.Data;
using FindTheLover.Core;
using FindTheLover.Crafting.Data;
using FindTheLover.Items;
using FindTheLover.UI;
using FindTheLover.UI.Data;

namespace FindTheLover.Crafting
{
    public enum BuildStationKind
    {
        Workbench = 0,
        Furnace = 1,
        Campfire = 2
    }

    /// <summary>
    /// Logic & Presentation Layer: Valheim/Muck-style Interactive Ghost Build Placement Controller.
    /// When the player crafts a Workbench or Stone Furnace, displays a translucent Green/Red ghost preview
    /// following the mouse cursor on the terrain: [LMB] builds at the chosen spot; [RMB / ESC] cancels & refunds materials!
    /// </summary>
    public class BuildPlacementController : MonoBehaviour
    {
        public static BuildPlacementController Instance { get; private set; }
        public static bool IsPlacingActive => Instance != null && Instance._isPlacing;

        private const float MaxBuildDistance = 14f;
        private const float MinDryLandY = 5.65f;

        private bool _isPlacing;
        private BuildStationKind _activeKind;
        private Sprite _activeIcon;
        private CraftingRecipeSO _sourceRecipe;
        private InventorySystem _ownerInventory;
        private Action<WorkbenchStation> _onWorkbenchPlaced;

        private GameObject _ghostRoot;
        private Renderer[] _ghostRenderers;
        private Material _ghostMat;
        private Vector3 _candidatePosition;
        private bool _isValidSpot;
        private Transform _playerTransform;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        public static void EnsureBootstrapped()
        {
            if (Instance != null) return;
            GameObject host = new GameObject("BuildPlacement_Controller");
            Instance = host.AddComponent<BuildPlacementController>();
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

        private void OnDestroy()
        {
            DestroyGhost();
            InteractPromptUI.HidePrompt(this);
            if (Instance == this) Instance = null;
        }

        public void BeginPlacement(
            BuildStationKind kind,
            Sprite icon,
            CraftingRecipeSO sourceRecipe,
            InventorySystem ownerInventory,
            Action<WorkbenchStation> onWorkbenchPlaced = null)
        {
            if (_isPlacing) CancelPlacement(refundMaterials: true);

            _isPlacing = true;
            _activeKind = kind;
            _activeIcon = icon;
            _sourceRecipe = sourceRecipe;
            _ownerInventory = ownerInventory;
            _onWorkbenchPlaced = onWorkbenchPlaced;

            GameObject p = GameObject.Find("Quene_Player") ?? GameObject.FindGameObjectWithTag("Player");
            if (p != null) _playerTransform = p.transform;

            CreateGhostVisual(kind);

            // Close Inventory modal so player has full view of the terrain to place their building
            CraftingModalUI craftUi = FindAnyObjectByType<CraftingModalUI>(FindObjectsInactive.Include);
            if (craftUi != null && craftUi.IsOpen)
            {
                craftUi.CloseModal();
            }
        }

        private void Update()
        {
            if (!_isPlacing) return;

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                GameModalState.LastEscapeConsumedFrame = Time.frameCount;
                CancelPlacement(refundMaterials: true);
                return;
            }

            if (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame)
            {
                CancelPlacement(refundMaterials: true);
                return;
            }

            UpdateGhostPositionAndValidity();

            string kindName = _activeKind == BuildStationKind.Furnace
                ? "SMELTING FURNACE"
                : (_activeKind == BuildStationKind.Campfire ? "CAMPFIRE (1-USE REVIVE)" : "WORKBENCH");
            string hint = _isValidSpot
                ? $"[LEFT CLICK] PLACE {kindName}   |   [RIGHT CLICK / ESC] CANCEL"
                : $"CANNOT PLACE {kindName} HERE (TOO FAR / WATER / BLOCKED)   |   [ESC] CANCEL";
            InteractPromptUI.ShowPrompt(this, hint, _isValidSpot ? new Color(0.45f, 1.0f, 0.58f, 1f) : new Color(1.0f, 0.45f, 0.40f, 1f));

            if (_isValidSpot && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                ConfirmPlacement();
            }
        }

        /// <summary>
        /// Pure deterministic spot validity check used by placement and automated unit tests.
        /// </summary>
        public static bool EvaluatePlacementSpot(Vector3 playerPos, Vector3 targetPos, float terrainHeight, float minDryY, bool hasBlockingObstacle)
        {
            if (hasBlockingObstacle) return false;
            if (terrainHeight < minDryY) return false;
            float flatDist = Vector2.Distance(new Vector2(playerPos.x, playerPos.z), new Vector2(targetPos.x, targetPos.z));
            return flatDist >= 1.2f && flatDist <= MaxBuildDistance;
        }

        private void UpdateGhostPositionAndValidity()
        {
            Camera cam = Camera.main;
            if (cam == null || Mouse.current == null || _ghostRoot == null) return;

            Vector2 screenPos = Mouse.current.position.ReadValue();
            Ray ray = cam.ScreenPointToRay(screenPos);
            bool hitTerrain = false;

            if (Physics.Raycast(ray, out RaycastHit hit, 120f, ~0, QueryTriggerInteraction.Ignore))
            {
                _candidatePosition = hit.point;
                hitTerrain = true;
            }
            else if (_playerTransform != null)
            {
                _candidatePosition = _playerTransform.position + new Vector3(0f, 0f, 3.0f);
                hitTerrain = true;
            }

            if (!hitTerrain)
            {
                _isValidSpot = false;
                return;
            }

            float sampledY = SampleTerrainHeight(_candidatePosition, out bool onTerrain);
            _candidatePosition.y = onTerrain ? sampledY : _candidatePosition.y;
            _ghostRoot.transform.position = _candidatePosition;

            // Check for nearby trees/rocks overlapping the build footprint
            bool blocked = false;
            Collider[] overlaps = Physics.OverlapSphere(_candidatePosition + Vector3.up * 0.8f, 0.95f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < overlaps.Length; i++)
            {
                Collider c = overlaps[i];
                if (c == null || c is TerrainCollider) continue;
                if (_playerTransform != null && c.transform.root == _playerTransform.root) continue;
                if (c.GetComponentInParent<FindTheLover.Environment.ResourceNode>() != null ||
                    c.GetComponentInParent<WorkbenchStation>() != null ||
                    c.GetComponentInParent<FurnaceStation>() != null)
                {
                    blocked = true;
                    break;
                }
            }

            Vector3 pPos = _playerTransform != null ? _playerTransform.position : _candidatePosition + Vector3.back * 2f;
            _isValidSpot = onTerrain && EvaluatePlacementSpot(pPos, _candidatePosition, sampledY, MinDryLandY, blocked);

            if (_ghostMat != null)
            {
                Color c = _isValidSpot ? new Color(0.25f, 1.0f, 0.45f, 0.48f) : new Color(1.0f, 0.25f, 0.22f, 0.50f);
                if (_ghostMat.HasProperty("_BaseColor")) _ghostMat.SetColor("_BaseColor", c);
                if (_ghostMat.HasProperty("_Color")) _ghostMat.SetColor("_Color", c);
            }
        }

        private void ConfirmPlacement()
        {
            Vector3 buildPos = _candidatePosition;
            BuildStationKind kind = _activeKind;
            Sprite icon = _activeIcon;
            var wbCallback = _onWorkbenchPlaced;

            _isPlacing = false;
            DestroyGhost();
            InteractPromptUI.HidePrompt(this);

            if (kind == BuildStationKind.Workbench)
            {
                WorkbenchStation station = WorkbenchStation.SpawnWorkbenchAt(buildPos, icon);
                DamageNumberSpawner.Instance?.SpawnText("WORKBENCH BUILT!", buildPos + Vector3.up * 1.8f, DamagePopupStyle.Heal);
                wbCallback?.Invoke(station);
            }
            else if (kind == BuildStationKind.Furnace)
            {
                FurnaceStation.SpawnFurnaceAt(buildPos);
                DamageNumberSpawner.Instance?.SpawnText("FURNACE BUILT! SMELT ORES [F]", buildPos + Vector3.up * 2.1f, DamagePopupStyle.Harvest);
            }
            else
            {
                FindTheLover.Environment.CampfireSanctuary.SpawnCampfireAt(buildPos);
                DamageNumberSpawner.Instance?.SpawnText("CAMPFIRE LIT! (1-USE REVIVE ANCHOR)", buildPos + Vector3.up * 2.0f, DamagePopupStyle.Heal);
            }

            AudioManager.Instance?.PlaySfx(SoundEffectId.WorkbenchBuild);
            GameDataManager.Instance?.CaptureSnapshotFromWorld();
        }

        public void CancelPlacement(bool refundMaterials)
        {
            if (!_isPlacing) return;

            if (refundMaterials && _sourceRecipe != null && _ownerInventory != null && _sourceRecipe.ingredients != null)
            {
                for (int i = 0; i < _sourceRecipe.ingredients.Count; i++)
                {
                    var ing = _sourceRecipe.ingredients[i];
                    if (ing.item != null && ing.requiredAmount > 0)
                    {
                        _ownerInventory.AddItem(ing.item, ing.requiredAmount);
                    }
                }
            }

            _isPlacing = false;
            _sourceRecipe = null;
            DestroyGhost();
            InteractPromptUI.HidePrompt(this);
        }

        private void CreateGhostVisual(BuildStationKind kind)
        {
            DestroyGhost();
            _ghostRoot = new GameObject("BuildPlacement_GhostPreview");

            Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            _ghostMat = new Material(sh);
            if (_ghostMat.HasProperty("_Surface")) _ghostMat.SetFloat("_Surface", 1f);
            if (_ghostMat.HasProperty("_SrcBlend")) _ghostMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (_ghostMat.HasProperty("_DstBlend")) _ghostMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (_ghostMat.HasProperty("_ZWrite")) _ghostMat.SetInt("_ZWrite", 0);
            _ghostMat.renderQueue = 3100;

            GameObject body = GameObject.CreatePrimitive(kind == BuildStationKind.Campfire ? PrimitiveType.Cylinder : PrimitiveType.Cube);
            body.transform.SetParent(_ghostRoot.transform, false);
            body.transform.localPosition = kind == BuildStationKind.Furnace
                ? new Vector3(0f, 0.7f, 0f)
                : (kind == BuildStationKind.Campfire ? new Vector3(0f, 0.25f, 0f) : new Vector3(0f, 0.55f, 0f));
            body.transform.localScale = kind == BuildStationKind.Furnace
                ? new Vector3(1.55f, 1.4f, 1.45f)
                : (kind == BuildStationKind.Campfire ? new Vector3(1.6f, 0.25f, 1.6f) : new Vector3(1.8f, 1.0f, 1.1f));
            Destroy(body.GetComponent<Collider>());
            body.GetComponent<Renderer>().sharedMaterial = _ghostMat;

            _ghostRenderers = _ghostRoot.GetComponentsInChildren<Renderer>();
        }

        private void DestroyGhost()
        {
            if (_ghostRoot != null) Destroy(_ghostRoot);
            if (_ghostMat != null) Destroy(_ghostMat);
            _ghostRoot = null;
            _ghostMat = null;
            _ghostRenderers = null;
        }

        private static float SampleTerrainHeight(Vector3 pos, out bool found)
        {
            Terrain[] terrains = Terrain.activeTerrains;
            for (int i = 0; i < terrains.Length; i++)
            {
                Terrain t = terrains[i];
                if (t == null || t.terrainData == null) continue;
                Vector3 tp = t.transform.position;
                Vector3 ts = t.terrainData.size;
                if (pos.x >= tp.x + 1f && pos.x <= tp.x + ts.x - 1f && pos.z >= tp.z + 1f && pos.z <= tp.z + ts.z - 1f)
                {
                    found = true;
                    return t.SampleHeight(pos) + tp.y;
                }
            }
            found = false;
            return pos.y;
        }
    }
}
