using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using FindTheLover.Core;
using FindTheLover.UI;

namespace FindTheLover.Crafting
{
    /// <summary>
    /// Logic & Presentation Layer: Placeable Muck-style Wooden Crafting Workbench station.
    /// Unlocks Tier 2+ recipes (Stone, Iron, Obsidian, Adamantite, Hearty Stew) whenever the player
    /// stands within interaction range, and displays a contextual [E] prompt via InteractPromptUI.
    /// </summary>
    public class WorkbenchStation : MonoBehaviour
    {
        public static readonly HashSet<WorkbenchStation> ActiveStations = new HashSet<WorkbenchStation>();
        public static event Action<WorkbenchStation> OnAnyWorkbenchSpawned;

        [Header("Station Proximity Settings")]
        [Tooltip("Distance (meters) within which the player can open Workbench recipes and see the [E] prompt.")]
        [SerializeField] private float _interactRadius = 5.5f;

        private Transform _playerTransform;
        private bool _isPlayerInRange;

        public float InteractRadius => _interactRadius;
        public static int ActiveCount => ActiveStations.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ActiveStations.Clear();
            OnAnyWorkbenchSpawned = null;
        }

        private void OnEnable()
        {
            ActiveStations.Add(this);
        }

        private void OnDisable()
        {
            ActiveStations.Remove(this);
            InteractPromptUI.HidePrompt(this);
            _isPlayerInRange = false;
        }

        private void Update()
        {
            if (GameModalState.IsAnyModalBlockingGameplay)
            {
                if (_isPlayerInRange)
                {
                    InteractPromptUI.HidePrompt(this);
                    _isPlayerInRange = false;
                }
                return;
            }

            if (_playerTransform == null)
            {
                GameObject p = GameObject.Find("Quene_Player") ?? GameObject.FindGameObjectWithTag("Player");
                if (p != null) _playerTransform = p.transform;
                if (_playerTransform == null) return;
            }

            Vector3 a = transform.position;
            Vector3 b = _playerTransform.position;
            float flatDist = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
            bool inRange = flatDist <= _interactRadius;

            if (inRange)
            {
                _isPlayerInRange = true;
                string keyLabel = GameSettingsManager.GetInteractKeyLabel();
                InteractPromptUI.ShowPrompt(this, $"[{keyLabel}] USE CRAFTING WORKBENCH", new Color(0.35f, 0.92f, 0.55f, 0.98f));

                if (GameSettingsManager.WasInteractPressedThisFrame())
                {
                    CraftingModalUI modal = FindAnyObjectByType<CraftingModalUI>(FindObjectsInactive.Include);
                    if (modal != null && GameModalState.CanOpenCraftingModal())
                    {
                        modal.OpenModal();
                    }
                }
            }
            else if (_isPlayerInRange)
            {
                _isPlayerInRange = false;
                InteractPromptUI.HidePrompt(this);
            }
        }

        /// <summary>
        /// Pure spatial query returning true if the given world position is within crafting radius of any placed Workbench.
        /// </summary>
        public static bool IsPositionNearAnyWorkbench(Vector3 worldPos, float overrideRadius = -1f)
        {
            foreach (WorkbenchStation station in ActiveStations)
            {
                if (station == null || !station.gameObject.activeInHierarchy) continue;
                float r = overrideRadius > 0f ? overrideRadius : station._interactRadius;
                Vector3 sp = station.transform.position;
                float flatDist = Vector2.Distance(new Vector2(sp.x, sp.z), new Vector2(worldPos.x, worldPos.z));
                if (flatDist <= r) return true;
            }
            return false;
        }

        /// <summary>
        /// Returns the position of the first active Workbench station (for Save/Load persistence).
        /// </summary>
        public static bool TryGetPrimaryWorkbenchPosition(out Vector3 position)
        {
            foreach (WorkbenchStation station in ActiveStations)
            {
                if (station != null && station.gameObject.activeInHierarchy)
                {
                    position = station.transform.position;
                    return true;
                }
            }
            position = Vector3.zero;
            return false;
        }

        /// <summary>
        /// Destroys all runtime-placed workbenches (called when starting a fresh New Survival).
        /// </summary>
        public static void ClearAllRuntimeWorkbenches()
        {
            var snapshot = new List<WorkbenchStation>(ActiveStations);
            for (int i = 0; i < snapshot.Count; i++)
            {
                if (snapshot[i] != null)
                {
                    Destroy(snapshot[i].gameObject);
                }
            }
            ActiveStations.Clear();
        }

        /// <summary>
        /// Spawns a stylized 3D wooden Crafting Workbench with a floating billboard icon snapped cleanly to Terrain height.
        /// </summary>
        public static WorkbenchStation SpawnWorkbenchAt(Vector3 desiredWorldPos, Sprite iconSprite = null)
        {
            Vector3 groundPos = SnapToTerrain(desiredWorldPos);

            GameObject root = new GameObject("Crafting_Workbench_Station");
            root.transform.position = groundPos;

            // Sturdy wooden table visual built from lightweight primitives (zero external mesh dependency)
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material woodMat = new Material(lit);
            woodMat.color = new Color(0.46f, 0.29f, 0.16f, 1f);
            Material topMat = new Material(lit);
            topMat.color = new Color(0.58f, 0.38f, 0.22f, 1f);

            CreateBoxPart("TableTop", root.transform, new Vector3(0f, 0.92f, 0f), new Vector3(1.55f, 0.14f, 0.95f), topMat);
            CreateBoxPart("Leg_FL", root.transform, new Vector3(-0.62f, 0.44f, 0.34f), new Vector3(0.14f, 0.88f, 0.14f), woodMat);
            CreateBoxPart("Leg_FR", root.transform, new Vector3(0.62f, 0.44f, 0.34f), new Vector3(0.14f, 0.88f, 0.14f), woodMat);
            CreateBoxPart("Leg_BL", root.transform, new Vector3(-0.62f, 0.44f, -0.34f), new Vector3(0.14f, 0.88f, 0.14f), woodMat);
            CreateBoxPart("Leg_BR", root.transform, new Vector3(0.62f, 0.44f, -0.34f), new Vector3(0.14f, 0.88f, 0.14f), woodMat);
            CreateBoxPart("LowerShelf", root.transform, new Vector3(0f, 0.26f, 0f), new Vector3(1.24f, 0.08f, 0.72f), woodMat);

            // Soft warm lantern point light above the bench so it stands out cleanly at dusk
            GameObject lightObj = new GameObject("Workbench_Glow");
            lightObj.transform.SetParent(root.transform, false);
            lightObj.transform.localPosition = new Vector3(0f, 1.45f, 0f);
            Light lamp = lightObj.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = new Color(1.0f, 0.78f, 0.42f, 1f);
            lamp.intensity = 2.2f;
            lamp.range = 6.5f;

            // Optional crisp 2.5D floating icon badge above the table
            if (iconSprite != null)
            {
                GameObject iconObj = new GameObject("Workbench_IconBadge");
                iconObj.transform.SetParent(root.transform, false);
                iconObj.transform.localPosition = new Vector3(0f, 1.55f, 0f);
                iconObj.transform.localScale = Vector3.one * 0.65f;
                SpriteRenderer sr = iconObj.AddComponent<SpriteRenderer>();
                sr.sprite = iconSprite;
                sr.sortingOrder = 5;
                iconObj.AddComponent<WorkbenchBadgeBillboard>();
            }

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.5f, 0f);
            col.size = new Vector3(1.55f, 1.0f, 0.95f);

            WorkbenchStation station = root.AddComponent<WorkbenchStation>();
            OnAnyWorkbenchSpawned?.Invoke(station);
            return station;
        }

        private static void CreateBoxPart(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localScale = scale;
            Collider c = part.GetComponent<Collider>();
            if (c != null) Destroy(c);
            Renderer r = part.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = mat;
        }

        private static Vector3 SnapToTerrain(Vector3 worldPos)
        {
            Terrain[] terrains = Terrain.activeTerrains;
            for (int i = 0; i < terrains.Length; i++)
            {
                Terrain t = terrains[i];
                if (t == null || t.terrainData == null) continue;
                Vector3 tp = t.transform.position;
                Vector3 ts = t.terrainData.size;
                if (worldPos.x >= tp.x && worldPos.x <= tp.x + ts.x && worldPos.z >= tp.z && worldPos.z <= tp.z + ts.z)
                {
                    worldPos.y = t.SampleHeight(worldPos) + tp.y;
                    return worldPos;
                }
            }
            if (Terrain.activeTerrain != null)
            {
                worldPos.y = Terrain.activeTerrain.SampleHeight(worldPos) + Terrain.activeTerrain.transform.position.y;
            }
            return worldPos;
        }
    }

    /// <summary>
    /// Lightweight billboard + gentle bobbing visual for the Workbench floating badge.
    /// </summary>
    public class WorkbenchBadgeBillboard : MonoBehaviour
    {
        private Vector3 _baseLocalPos;

        private void Awake()
        {
            _baseLocalPos = transform.localPosition;
        }

        private void LateUpdate()
        {
            if (Camera.main != null)
            {
                transform.rotation = Camera.main.transform.rotation;
            }
            transform.localPosition = _baseLocalPos + Vector3.up * (Mathf.Sin(Time.time * 2.4f) * 0.08f);
        }
    }
}
