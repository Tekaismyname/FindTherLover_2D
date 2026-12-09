using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using FindTheLover.Crafting;
using FindTheLover.Enemies;
using FindTheLover.Environment;

namespace FindTheLover.UI
{
    /// <summary>
    /// Presentation Layer: Handcrafted Rustic Top-Right Minimap + Full-Screen Archipelago World Map ([M]).
    /// Bakes a zero-cost satellite height/biome map from both Island Terrains and renders live markers
    /// for Quene, Campfire, Placed Workbench/Furnace, East Bridge, Iron Ridge, Soul Flame Altar, Thorn Gate, and Enemies.
    /// </summary>
    public class IslandMapUI : MonoBehaviour
    {
        public static IslandMapUI Instance { get; private set; }

        // World bounds covering both Island 1 (-250..250) and Island 2 (250..650)
        private const float WorldMinX = -210f;
        private const float WorldMaxX = 630f;
        private const float WorldMinZ = -210f;
        private const float WorldMaxZ = 210f;
        private const float MiniViewHalfSpan = 78f;

        private GameObject _minimapRoot;
        private RawImage _miniMapRawImg;
        private RectTransform _miniPlayerDot;
        private RectTransform _miniCampfireDot;
        private RectTransform _miniWorkbenchDot;
        private RectTransform _miniFurnaceDot;
        private readonly List<RectTransform> _miniEnemyDots = new List<RectTransform>();

        private GameObject _worldMapBackdrop;
        private RawImage _worldMapRawImg;
        private RectTransform _worldPlayerDot;
        private RectTransform _worldCampfireDot;
        private RectTransform _worldWorkbenchDot;
        private RectTransform _worldFurnaceDot;
        private TextMeshProUGUI _worldCoordsText;

        private Texture2D _bakedArchipelagoTex;
        private Transform _playerTransform;
        private bool _isWorldMapOpen;
        private float _nextEnemyScanTime;
        private readonly List<Vector3> _cachedEnemyPositions = new List<Vector3>();

        public bool IsWorldMapOpen => _isWorldMapOpen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        public static void EnsureBootstrapped()
        {
            if (Instance != null) return;
            GameObject hud = GameObject.Find("HUD_Canvas");
            if (hud == null) return;

            GameObject host = new GameObject("IslandMapHUD_Root", typeof(RectTransform));
            host.transform.SetParent(hud.transform, false);
            Instance = host.AddComponent<IslandMapUI>();
            Instance.BuildUI(host.transform);
        }

        private void Start()
        {
            BakeTerrainMapTexture();
            if (_minimapRoot != null && (GameModalState.IsMainMenuOpen || GameModalState.IsCutscenePlaying))
            {
                _minimapRoot.SetActive(false);
            }
            if (SeededWorldTerrainManager.Instance != null)
            {
                SeededWorldTerrainManager.Instance.OnWorldSeedGenerated += HandleSeedRegenerated;
            }
        }

        private void OnDestroy()
        {
            if (SeededWorldTerrainManager.Instance != null)
            {
                SeededWorldTerrainManager.Instance.OnWorldSeedGenerated -= HandleSeedRegenerated;
            }
            if (_bakedArchipelagoTex != null) Destroy(_bakedArchipelagoTex);
            if (Instance == this) Instance = null;
        }

        private void HandleSeedRegenerated(int _)
        {
            BakeTerrainMapTexture();
        }

        private void Update()
        {
            if (Keyboard.current != null)
            {
                if (_isWorldMapOpen && (Keyboard.current.mKey.wasPressedThisFrame || Keyboard.current.escapeKey.wasPressedThisFrame))
                {
                    if (Keyboard.current.escapeKey.wasPressedThisFrame)
                    {
                        GameModalState.LastEscapeConsumedFrame = Time.frameCount;
                    }
                    ToggleWorldMap(false);
                    return;
                }
                if (!_isWorldMapOpen && !GameModalState.IsAnyModalBlockingGameplay && Keyboard.current.mKey.wasPressedThisFrame)
                {
                    ToggleWorldMap(true);
                    return;
                }
            }

            if (_playerTransform == null)
            {
                GameObject p = GameObject.Find("Quene_Player") ?? GameObject.FindGameObjectWithTag("Player");
                if (p != null) _playerTransform = p.transform;
                if (_playerTransform == null) return;
            }

            if (Time.unscaledTime >= _nextEnemyScanTime)
            {
                _nextEnemyScanTime = Time.unscaledTime + 0.35f;
                RefreshEnemyPositions();
            }

            UpdateMinimapMarkers();
            if (_isWorldMapOpen)
            {
                UpdateWorldMapMarkers();
            }
        }

        public void ToggleWorldMap(bool open)
        {
            if (_worldMapBackdrop == null) return;
            _isWorldMapOpen = open;
            _worldMapBackdrop.SetActive(open);
            if (open)
            {
                _worldMapBackdrop.transform.SetAsLastSibling();
                UpdateWorldMapMarkers();
            }
        }

        /// <summary>
        /// Pure normalized world-to-UV projection helper covering both Islands (testable in NUnit).
        /// </summary>
        public static Vector2 WorldToMapUV(Vector3 worldPos)
        {
            float u = Mathf.InverseLerp(WorldMinX, WorldMaxX, worldPos.x);
            float v = Mathf.InverseLerp(WorldMinZ, WorldMaxZ, worldPos.z);
            return new Vector2(Mathf.Clamp01(u), Mathf.Clamp01(v));
        }

        private void BakeTerrainMapTexture()
        {
            const int texW = 256;
            const int texH = 128;
            if (_bakedArchipelagoTex == null)
            {
                _bakedArchipelagoTex = new Texture2D(texW, texH, TextureFormat.RGBA32, false);
                _bakedArchipelagoTex.wrapMode = TextureWrapMode.Clamp;
                _bakedArchipelagoTex.filterMode = FilterMode.Bilinear;
            }

            Terrain[] terrains = Terrain.activeTerrains;
            Color32[] cols = new Color32[texW * texH];

            Color oceanDeep = new Color(0.08f, 0.24f, 0.38f, 1f);
            Color oceanShallow = new Color(0.16f, 0.48f, 0.56f, 1f);
            Color beachSand = new Color(0.84f, 0.74f, 0.50f, 1f);
            Color zone1Grass = new Color(0.32f, 0.56f, 0.26f, 1f);
            Color zone1Hill = new Color(0.46f, 0.44f, 0.36f, 1f);
            Color zone2Swamp = new Color(0.20f, 0.38f, 0.30f, 1f);
            Color zone2Ridge = new Color(0.28f, 0.26f, 0.34f, 1f);
            Color bridgeCol = new Color(0.68f, 0.50f, 0.30f, 1f);

            for (int py = 0; py < texH; py++)
            {
                float z = Mathf.Lerp(WorldMinZ, WorldMaxZ, py / (float)(texH - 1));
                for (int px = 0; px < texW; px++)
                {
                    float x = Mathf.Lerp(WorldMinX, WorldMaxX, px / (float)(texW - 1));
                    Color c = oceanDeep;

                    // Paint Ancient East Bridge explicitly
                    if (x >= 216f && x <= 286f && Mathf.Abs(z) <= 8f)
                    {
                        c = bridgeCol;
                    }
                    else if (TrySampleHeight(terrains, x, z, out float h))
                    {
                        bool isIsland2 = x > 248f;
                        if (h < 4.5f) c = oceanDeep;
                        else if (h < 5.35f) c = oceanShallow;
                        else if (h < 6.45f) c = beachSand;
                        else if (!isIsland2)
                        {
                            c = h > 13.5f ? zone1Hill : Color.Lerp(zone1Grass, zone1Hill, Mathf.InverseLerp(7f, 15f, h) * 0.45f);
                        }
                        else
                        {
                            c = h > 13.5f ? zone2Ridge : Color.Lerp(zone2Swamp, zone2Ridge, Mathf.InverseLerp(7f, 15f, h) * 0.45f);
                        }
                    }

                    cols[py * texW + px] = c;
                }
            }

            _bakedArchipelagoTex.SetPixels32(cols);
            _bakedArchipelagoTex.Apply();

            if (_miniMapRawImg != null) _miniMapRawImg.texture = _bakedArchipelagoTex;
            if (_worldMapRawImg != null) _worldMapRawImg.texture = _bakedArchipelagoTex;
        }

        private static bool TrySampleHeight(Terrain[] terrains, float x, float z, out float h)
        {
            h = 0f;
            if (terrains == null) return false;
            for (int i = 0; i < terrains.Length; i++)
            {
                Terrain t = terrains[i];
                if (t == null || t.terrainData == null) continue;
                Vector3 tp = t.transform.position;
                Vector3 ts = t.terrainData.size;
                if (x >= tp.x && x <= tp.x + ts.x && z >= tp.z && z <= tp.z + ts.z)
                {
                    h = t.SampleHeight(new Vector3(x, 0f, z)) + tp.y;
                    return true;
                }
            }
            return false;
        }

        private void RefreshEnemyPositions()
        {
            _cachedEnemyPositions.Clear();
            EnemyAI[] enemies = FindObjectsByType<EnemyAI>(FindObjectsInactive.Exclude);
            for (int i = 0; i < enemies.Length && _cachedEnemyPositions.Count < 12; i++)
            {
                if (enemies[i] != null && enemies[i].CurrentState != EnemyState.Dead)
                {
                    _cachedEnemyPositions.Add(enemies[i].transform.position);
                }
            }
        }

        private void UpdateMinimapMarkers()
        {
            if (_miniMapRawImg == null || _playerTransform == null) return;

            Vector3 p = _playerTransform.position;
            float spanX = WorldMaxX - WorldMinX;
            float spanZ = WorldMaxZ - WorldMinZ;
            float uvW = Mathf.Clamp01((MiniViewHalfSpan * 2f) / spanX);
            float uvH = Mathf.Clamp01((MiniViewHalfSpan * 2f) / spanZ);
            Vector2 centerUv = WorldToMapUV(p);
            float uvX = Mathf.Clamp(centerUv.x - uvW * 0.5f, 0f, 1f - uvW);
            float uvY = Mathf.Clamp(centerUv.y - uvH * 0.5f, 0f, 1f - uvH);
            _miniMapRawImg.uvRect = new Rect(uvX, uvY, uvW, uvH);

            PlaceOnMinimap(_miniPlayerDot, p, uvX, uvY, uvW, uvH, alwaysShow: true);

            bool hasCamp = CampfireSanctuary.TryGetActiveCampfirePosition(out Vector3 campPos);
            if (_miniCampfireDot != null)
            {
                _miniCampfireDot.gameObject.SetActive(hasCamp);
                if (hasCamp) PlaceOnMinimap(_miniCampfireDot, campPos, uvX, uvY, uvW, uvH, alwaysShow: false);
            }

            bool hasWb = WorkbenchStation.TryGetPrimaryWorkbenchPosition(out Vector3 wbPos);
            if (_miniWorkbenchDot != null)
            {
                _miniWorkbenchDot.gameObject.SetActive(hasWb);
                if (hasWb) PlaceOnMinimap(_miniWorkbenchDot, wbPos, uvX, uvY, uvW, uvH, alwaysShow: false);
            }

            bool hasFurn = FurnaceStation.TryGetPrimaryFurnacePosition(out Vector3 fPos);
            if (_miniFurnaceDot != null)
            {
                _miniFurnaceDot.gameObject.SetActive(hasFurn);
                if (hasFurn) PlaceOnMinimap(_miniFurnaceDot, fPos, uvX, uvY, uvW, uvH, alwaysShow: false);
            }

            for (int i = 0; i < _miniEnemyDots.Count; i++)
            {
                bool active = i < _cachedEnemyPositions.Count;
                _miniEnemyDots[i].gameObject.SetActive(active);
                if (active)
                {
                    PlaceOnMinimap(_miniEnemyDots[i], _cachedEnemyPositions[i], uvX, uvY, uvW, uvH, alwaysShow: false);
                }
            }
        }

        private void PlaceOnMinimap(RectTransform dot, Vector3 worldPos, float uvX, float uvY, float uvW, float uvH, bool alwaysShow)
        {
            if (dot == null) return;
            Vector2 uv = WorldToMapUV(worldPos);
            float rx = (uv.x - uvX) / Mathf.Max(0.0001f, uvW);
            float ry = (uv.y - uvY) / Mathf.Max(0.0001f, uvH);
            bool inside = rx >= 0.04f && rx <= 0.96f && ry >= 0.04f && ry <= 0.96f;
            dot.gameObject.SetActive(alwaysShow || inside);
            dot.anchoredPosition = new Vector2((Mathf.Clamp01(rx) - 0.5f) * 144f, (Mathf.Clamp01(ry) - 0.5f) * 144f);
        }

        private void UpdateWorldMapMarkers()
        {
            if (_playerTransform != null && _worldPlayerDot != null)
            {
                PlaceOnWorldMap(_worldPlayerDot, _playerTransform.position);
                if (_worldCoordsText != null)
                {
                    string zone = _playerTransform.position.x > 248f ? "ISLAND 2 — TOXIC SWAMP" : "ISLAND 1 — SUNLIT HAVEN";
                    _worldCoordsText.text = $"{zone}   ({Mathf.RoundToInt(_playerTransform.position.x)}, {Mathf.RoundToInt(_playerTransform.position.z)})";
                }
            }

            bool hasCamp = CampfireSanctuary.TryGetActiveCampfirePosition(out Vector3 campPos);
            if (_worldCampfireDot != null)
            {
                _worldCampfireDot.gameObject.SetActive(hasCamp);
                if (hasCamp) PlaceOnWorldMap(_worldCampfireDot, campPos);
            }

            bool hasWb = WorkbenchStation.TryGetPrimaryWorkbenchPosition(out Vector3 wbPos);
            if (_worldWorkbenchDot != null)
            {
                _worldWorkbenchDot.gameObject.SetActive(hasWb);
                if (hasWb) PlaceOnWorldMap(_worldWorkbenchDot, wbPos);
            }

            bool hasFurn = FurnaceStation.TryGetPrimaryFurnacePosition(out Vector3 fPos);
            if (_worldFurnaceDot != null)
            {
                _worldFurnaceDot.gameObject.SetActive(hasFurn);
                if (hasFurn) PlaceOnWorldMap(_worldFurnaceDot, fPos);
            }
        }

        private static void PlaceOnWorldMap(RectTransform dot, Vector3 worldPos)
        {
            Vector2 uv = WorldToMapUV(worldPos);
            dot.anchoredPosition = new Vector2((uv.x - 0.5f) * 860f, (uv.y - 0.5f) * 420f);
        }

        private void BuildUI(Transform root)
        {
            _minimapRoot = root.gameObject;
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            // === 1. TOP-RIGHT COMPACT RUSTIC MINIMAP ===
            GameObject miniFrame = new GameObject("Minimap_Frame", typeof(RectTransform));
            miniFrame.transform.SetParent(root, false);
            RectTransform mfrt = miniFrame.GetComponent<RectTransform>();
            mfrt.anchorMin = new Vector2(1f, 1f);
            mfrt.anchorMax = new Vector2(1f, 1f);
            mfrt.pivot = new Vector2(1f, 1f);
            mfrt.anchoredPosition = new Vector2(-18f, -16f);
            mfrt.sizeDelta = new Vector2(162f, 186f);
            IndieHUDTheme.ApplyWoodPanel(miniFrame.AddComponent<Image>());

            GameObject mapBox = new GameObject("MapSurface", typeof(RectTransform));
            mapBox.transform.SetParent(miniFrame.transform, false);
            RectTransform mbrt = mapBox.GetComponent<RectTransform>();
            mbrt.anchorMin = new Vector2(0.5f, 1f);
            mbrt.anchorMax = new Vector2(0.5f, 1f);
            mbrt.pivot = new Vector2(0.5f, 1f);
            mbrt.anchoredPosition = new Vector2(0f, -9f);
            mbrt.sizeDelta = new Vector2(144f, 144f);
            _miniMapRawImg = mapBox.AddComponent<RawImage>();
            Button mapClickBtn = mapBox.AddComponent<Button>();
            mapClickBtn.onClick.AddListener(() => ToggleWorldMap(!_isWorldMapOpen));

            _miniCampfireDot = CreateMapDot(mapBox.transform, "CampfireDot", new Color(1.0f, 0.58f, 0.14f, 1f), 9f);
            _miniWorkbenchDot = CreateMapDot(mapBox.transform, "WorkbenchDot", new Color(0.42f, 0.96f, 0.52f, 1f), 8f);
            _miniFurnaceDot = CreateMapDot(mapBox.transform, "FurnaceDot", new Color(1.0f, 0.36f, 0.12f, 1f), 8f);
            for (int i = 0; i < 12; i++)
            {
                var ed = CreateMapDot(mapBox.transform, $"EnemyDot_{i}", new Color(1.0f, 0.20f, 0.24f, 1f), 6f);
                ed.gameObject.SetActive(false);
                _miniEnemyDots.Add(ed);
            }
            _miniPlayerDot = CreateMapDot(mapBox.transform, "PlayerDot", new Color(1f, 0.96f, 0.42f, 1f), 10f);

            GameObject mapHintGo = new GameObject("MapHintBtn", typeof(RectTransform));
            mapHintGo.transform.SetParent(miniFrame.transform, false);
            RectTransform mhrt = mapHintGo.GetComponent<RectTransform>();
            mhrt.anchorMin = new Vector2(0.5f, 0f);
            mhrt.anchorMax = new Vector2(0.5f, 0f);
            mhrt.pivot = new Vector2(0.5f, 0f);
            mhrt.anchoredPosition = new Vector2(0f, 7f);
            mhrt.sizeDelta = new Vector2(142f, 22f);
            TextMeshProUGUI mhTxt = mapHintGo.AddComponent<TextMeshProUGUI>();
            mhTxt.text = "[M] ISLAND MAP";
            mhTxt.fontSize = 11.5f;
            mhTxt.fontStyle = FontStyles.Bold;
            mhTxt.color = new Color(1f, 0.90f, 0.56f, 1f);
            mhTxt.alignment = TextAlignmentOptions.Center;

            // === 2. FULL-SCREEN WORLD MAP MODAL ([M]) ===
            _worldMapBackdrop = new GameObject("WorldMap_Modal", typeof(RectTransform));
            _worldMapBackdrop.transform.SetParent(root, false);
            RectTransform wrt = _worldMapBackdrop.GetComponent<RectTransform>();
            wrt.anchorMin = Vector2.zero;
            wrt.anchorMax = Vector2.one;
            wrt.offsetMin = Vector2.zero;
            wrt.offsetMax = Vector2.zero;
            _worldMapBackdrop.AddComponent<Image>().color = new Color(0.03f, 0.04f, 0.06f, 0.78f);

            GameObject wCard = new GameObject("WorldMap_Card", typeof(RectTransform));
            wCard.transform.SetParent(_worldMapBackdrop.transform, false);
            wCard.GetComponent<RectTransform>().sizeDelta = new Vector2(920f, 520f);
            IndieHUDTheme.ApplyWoodPanel(wCard.AddComponent<Image>());

            CreateLabel(wCard.transform, "Title", "ARCHIPELAGO MAP  [M]", 20f, FontStyles.Bold, new Color(1f, 0.88f, 0.48f, 1f),
                new Vector2(-280f, 232f), new Vector2(300f, 28f), TextAlignmentOptions.MidlineLeft);

            _worldCoordsText = CreateLabel(wCard.transform, "Coords", "", 13f, FontStyles.Bold, new Color(0.92f, 0.90f, 0.80f, 1f),
                new Vector2(115f, 232f), new Vector2(390f, 24f), TextAlignmentOptions.MidlineRight);

            GameObject wClose = new GameObject("CloseMapBtn", typeof(RectTransform));
            wClose.transform.SetParent(wCard.transform, false);
            wClose.GetComponent<RectTransform>().anchoredPosition = new Vector2(422f, 232f);
            wClose.GetComponent<RectTransform>().sizeDelta = new Vector2(34f, 28f);
            IndieHUDTheme.ApplyOakButton(wClose.AddComponent<Image>(), new Color(1f, 0.68f, 0.62f, 1f));
            wClose.AddComponent<Button>().onClick.AddListener(() => ToggleWorldMap(false));
            CreateLabel(wClose.transform, "Lbl", "X", 13f, FontStyles.Bold, Color.white, Vector2.zero, new Vector2(30f, 24f), TextAlignmentOptions.Center);

            GameObject wMapArea = new GameObject("WorldMapTexture", typeof(RectTransform));
            wMapArea.transform.SetParent(wCard.transform, false);
            wMapArea.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -14f);
            wMapArea.GetComponent<RectTransform>().sizeDelta = new Vector2(860f, 420f);
            _worldMapRawImg = wMapArea.AddComponent<RawImage>();

            // Static Key Landmark Pins
            CreateWorldLandmarkPin(wMapArea.transform, new Vector3(0f, 0f, -90f), "BEACH", new Color(1f, 0.92f, 0.56f, 1f));
            CreateWorldLandmarkPin(wMapArea.transform, new Vector3(62f, 0f, 8f), "IRON RIDGE", new Color(0.82f, 0.88f, 0.96f, 1f));
            CreateWorldLandmarkPin(wMapArea.transform, new Vector3(252f, 0f, 0f), "BRIDGE", new Color(0.95f, 0.78f, 0.44f, 1f));
            CreateWorldLandmarkPin(wMapArea.transform, new Vector3(435f, 0f, -68f), "SOUL FLAME", new Color(0.28f, 0.96f, 1.0f, 1f));
            CreateWorldLandmarkPin(wMapArea.transform, new Vector3(535f, 0f, 0f), "THORN GATE", new Color(0.95f, 0.36f, 0.72f, 1f));

            _worldCampfireDot = CreateWorldLandmarkPin(wMapArea.transform, Vector3.zero, "CAMPFIRE", new Color(1f, 0.60f, 0.16f, 1f));
            _worldWorkbenchDot = CreateWorldLandmarkPin(wMapArea.transform, Vector3.zero, "BENCH", new Color(0.42f, 0.96f, 0.52f, 1f));
            _worldFurnaceDot = CreateWorldLandmarkPin(wMapArea.transform, Vector3.zero, "FURNACE", new Color(1.0f, 0.42f, 0.14f, 1f));
            _worldPlayerDot = CreateWorldLandmarkPin(wMapArea.transform, Vector3.zero, "YOU", new Color(1f, 0.96f, 0.35f, 1f));

            _worldMapBackdrop.SetActive(false);
        }

        private static RectTransform CreateMapDot(Transform parent, string name, Color col, float size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(size, size);
            Image img = go.AddComponent<Image>();
            img.color = col;
            img.raycastTarget = false;
            return rt;
        }

        private static RectTransform CreateWorldLandmarkPin(Transform parent, Vector3 worldPos, string label, Color col)
        {
            GameObject pin = new GameObject($"Pin_{label}", typeof(RectTransform));
            pin.transform.SetParent(parent, false);
            RectTransform rt = pin.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(12f, 12f);
            Image dot = pin.AddComponent<Image>();
            dot.color = col;
            dot.raycastTarget = false;

            CreateLabel(pin.transform, "PinText", label, 10.5f, FontStyles.Bold, col, new Vector2(0f, 14f), new Vector2(96f, 18f), TextAlignmentOptions.Center);
            PlaceOnWorldMap(rt, worldPos);
            return rt;
        }

        private static TextMeshProUGUI CreateLabel(Transform p, string n, string txt, float sz, FontStyles st, Color col, Vector2 pos, Vector2 dims, TextAlignmentOptions align)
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
            t.raycastTarget = false;
            return t;
        }
    }
}
