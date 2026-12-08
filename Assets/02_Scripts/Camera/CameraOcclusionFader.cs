using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using FindTheLover.Enemies;
using FindTheLover.Environment;

namespace FindTheLover.CameraSystem
{
    /// <summary>
    /// Presentation Layer: Single-Object Camera Occlusion See-Through Fader for 2.5D URP worlds.
    /// Fades ONLY the specific foreground tree or rock sitting strictly between Main Camera and Quene
    /// (never touching parent container groups!) to a smooth ~32% translucent silhouette, then restores
    /// the original sharedMaterial cleanly once clear.
    /// </summary>
    public class CameraOcclusionFader : MonoBehaviour
    {
        public static CameraOcclusionFader Instance { get; private set; }

        [Header("See-Through Occlusion Settings")]
        [Tooltip("Target alpha opacity applied ONLY to the single tree/prop obstructing Quene.")]
        [Range(0.20f, 0.65f)][SerializeField] private float _fadedAlpha = 0.34f;

        [Tooltip("Smooth alpha transition speed (units/sec).")]
        [SerializeField] private float _fadeSpeed = 8.5f;

        [Tooltip("Tight cylinder radius around the Camera -> Player sightline catching blocking canopies.")]
        [SerializeField] private float _sightlineRadius = 1.45f;

        [Tooltip("Radius of the Physics SphereCast along the Camera -> Player ray.")]
        [SerializeField] private float _physicsCastRadius = 0.65f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorId = Shader.PropertyToID("_Color");
        private static readonly int SurfaceId = Shader.PropertyToID("_Surface");
        private static readonly int BlendId = Shader.PropertyToID("_Blend");
        private static readonly int AlphaClipId = Shader.PropertyToID("_AlphaClip");
        private static readonly int CutoffId = Shader.PropertyToID("_Cutoff");
        private static readonly int CullId = Shader.PropertyToID("_Cull");
        private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
        private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");

        private class TrackedMeshState
        {
            public Material OriginalSharedMat;
            public Material FadeInstanceMat;
            public Color OriginalColor;
            public float CurrentAlpha;
        }

        private Transform _playerTransform;
        private readonly HashSet<Renderer> _currentlyOccluding = new HashSet<Renderer>();
        private readonly Dictionary<SpriteRenderer, float> _trackedSprites = new Dictionary<SpriteRenderer, float>();
        private readonly Dictionary<MeshRenderer, TrackedMeshState> _trackedMeshes = new Dictionary<MeshRenderer, TrackedMeshState>();
        private readonly List<Renderer> _cachedEnvironmentRenderers = new List<Renderer>();
        private readonly List<SpriteRenderer> _spriteCleanupScratch = new List<SpriteRenderer>();
        private readonly List<MeshRenderer> _meshCleanupScratch = new List<MeshRenderer>();
        private float _nextCatalogRefreshTime;

        private static readonly RaycastHit[] CastHits = new RaycastHit[16];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (Instance != null) return;
            Camera mainCam = Camera.main;
            if (mainCam == null) return;
            Instance = mainCam.GetComponent<CameraOcclusionFader>() ?? mainCam.gameObject.AddComponent<CameraOcclusionFader>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            LocatePlayer();
            RefreshEnvironmentCache();
        }

        private void OnDestroy()
        {
            foreach (var kv in _trackedSprites)
            {
                if (kv.Key != null)
                {
                    Color c = kv.Key.color;
                    c.a = kv.Value;
                    kv.Key.color = c;
                }
            }
            _trackedSprites.Clear();

            foreach (var kv in _trackedMeshes)
            {
                if (kv.Key != null && kv.Value.OriginalSharedMat != null)
                {
                    kv.Key.sharedMaterial = kv.Value.OriginalSharedMat;
                }
                if (kv.Value.FadeInstanceMat != null)
                {
                    Destroy(kv.Value.FadeInstanceMat);
                }
            }
            _trackedMeshes.Clear();

            if (Instance == this) Instance = null;
        }

        private void LateUpdate()
        {
            if (_playerTransform == null)
            {
                LocatePlayer();
                if (_playerTransform == null) return;
            }

            if (Time.unscaledTime >= _nextCatalogRefreshTime)
            {
                _nextCatalogRefreshTime = Time.unscaledTime + 2.5f;
                RefreshEnvironmentCache();
            }

            Vector3 camPos = transform.position;
            Vector3 playerTarget = _playerTransform.position + Vector3.up * 0.45f;
            Vector3 toPlayer = playerTarget - camPos;
            float distToPlayer = toPlayer.magnitude;
            if (distToPlayer <= 1.2f) return;

            _currentlyOccluding.Clear();

            // 1. Physics SphereCast along Camera -> Player sightline (ONLY fades the single hit prop, NEVER its container root!)
            int hitCount = Physics.SphereCastNonAlloc(
                camPos,
                _physicsCastRadius,
                toPlayer / distToPlayer,
                CastHits,
                Mathf.Max(0.2f, distToPlayer - 1.0f),
                ~0,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < hitCount; i++)
            {
                Collider col = CastHits[i].collider;
                if (col == null || IsExcludedTransform(col.transform)) continue;

                // CRITICAL FIX: Resolve ONLY the individual tree/rock GameObject (never col.transform.root container!)
                Transform singleProp = ResolveSinglePropTransform(col.transform);
                if (singleProp == null) continue;

                Renderer[] propRenderers = singleProp.GetComponentsInChildren<Renderer>();
                // Guard against accidentally grabbing a multi-object world container
                if (propRenderers.Length > 6) continue;

                for (int j = 0; j < propRenderers.Length; j++)
                {
                    if (propRenderers[j] != null && !IsExcludedTransform(propRenderers[j].transform))
                    {
                        RegisterOccluder(propRenderers[j]);
                    }
                }
            }

            // 2. Geometric canopy check against individual cached tall trees/props
            for (int i = 0; i < _cachedEnvironmentRenderers.Count; i++)
            {
                Renderer r = _cachedEnvironmentRenderers[i];
                if (r == null || !r.gameObject.activeInHierarchy) continue;

                Bounds b = r.bounds;
                float canopyRadius = Mathf.Max(_sightlineRadius, Mathf.Min(2.9f, Mathf.Max(b.extents.x, b.extents.z) * 0.72f));
                if (IsPointBlockingCameraRay(camPos, playerTarget, b.center, canopyRadius))
                {
                    RegisterOccluder(r);
                }
            }

            float step = _fadeSpeed * Time.unscaledDeltaTime;
            UpdateTrackedSprites(step);
            UpdateTrackedMeshes(step);
        }

        /// <summary>
        /// Resolves the individual prop Transform (e.g. single Tree_01_Quad or Rock node)
        /// without ever walking up into a parent container holding hundreds of trees/rocks.
        /// </summary>
        public static Transform ResolveSinglePropTransform(Transform hitTransform)
        {
            if (hitTransform == null) return null;

            ResourceNode node = hitTransform.GetComponentInParent<ResourceNode>();
            if (node != null) return node.transform;

            if (hitTransform.GetComponent<Renderer>() != null) return hitTransform;
            if (hitTransform.parent != null && hitTransform.parent.childCount <= 5) return hitTransform.parent;
            return hitTransform;
        }

        private void UpdateTrackedSprites(float step)
        {
            _spriteCleanupScratch.Clear();
            foreach (var kv in _trackedSprites)
            {
                SpriteRenderer sr = kv.Key;
                if (sr == null)
                {
                    _spriteCleanupScratch.Add(sr);
                    continue;
                }

                bool occluded = _currentlyOccluding.Contains(sr);
                float targetAlpha = occluded ? _fadedAlpha : kv.Value;
                Color c = sr.color;
                c.a = Mathf.MoveTowards(c.a, targetAlpha, step);
                sr.color = c;

                if (!occluded && Mathf.Abs(c.a - kv.Value) < 0.005f)
                {
                    c.a = kv.Value;
                    sr.color = c;
                    _spriteCleanupScratch.Add(sr);
                }
            }

            for (int i = 0; i < _spriteCleanupScratch.Count; i++)
            {
                _trackedSprites.Remove(_spriteCleanupScratch[i]);
            }
        }

        private void UpdateTrackedMeshes(float step)
        {
            _meshCleanupScratch.Clear();
            foreach (var kv in _trackedMeshes)
            {
                MeshRenderer mr = kv.Key;
                TrackedMeshState st = kv.Value;
                if (mr == null)
                {
                    if (st.FadeInstanceMat != null) Destroy(st.FadeInstanceMat);
                    _meshCleanupScratch.Add(mr);
                    continue;
                }

                bool occluded = _currentlyOccluding.Contains(mr);
                float targetAlpha = occluded ? _fadedAlpha : st.OriginalColor.a;
                st.CurrentAlpha = Mathf.MoveTowards(st.CurrentAlpha, targetAlpha, step);

                if (st.FadeInstanceMat != null)
                {
                    Color c = st.OriginalColor;
                    c.a = st.CurrentAlpha;
                    if (st.FadeInstanceMat.HasProperty(BaseColorId)) st.FadeInstanceMat.SetColor(BaseColorId, c);
                    if (st.FadeInstanceMat.HasProperty(LegacyColorId)) st.FadeInstanceMat.SetColor(LegacyColorId, c);
                }

                if (!occluded && Mathf.Abs(st.CurrentAlpha - st.OriginalColor.a) < 0.01f)
                {
                    mr.sharedMaterial = st.OriginalSharedMat;
                    if (st.FadeInstanceMat != null) Destroy(st.FadeInstanceMat);
                    _meshCleanupScratch.Add(mr);
                }
            }

            for (int i = 0; i < _meshCleanupScratch.Count; i++)
            {
                _trackedMeshes.Remove(_meshCleanupScratch[i]);
            }
        }

        /// <summary>
        /// Pure deterministic geometric test returning true when an environmental prop/canopy sphere
        /// sits strictly between the camera and the player along the viewing ray.
        /// </summary>
        public static bool IsPointBlockingCameraRay(Vector3 camPos, Vector3 playerPos, Vector3 occluderCenter, float occluderRadius)
        {
            Vector3 seg = playerPos - camPos;
            float segLen = seg.magnitude;
            if (segLen < 0.5f) return false;

            Vector3 dir = seg / segLen;
            Vector3 toObj = occluderCenter - camPos;
            float proj = Vector3.Dot(toObj, dir);

            if (proj <= 0.35f || proj >= segLen - 0.65f) return false;

            Vector3 closestPointOnRay = camPos + dir * proj;
            float perpDist = Vector3.Distance(closestPointOnRay, occluderCenter);
            return perpDist <= occluderRadius;
        }

        private void RegisterOccluder(Renderer r)
        {
            if (r == null) return;
            _currentlyOccluding.Add(r);

            if (r is SpriteRenderer sr)
            {
                if (!_trackedSprites.ContainsKey(sr))
                {
                    _trackedSprites[sr] = sr.color.a;
                }
                return;
            }

            if (r is MeshRenderer mr && !_trackedMeshes.ContainsKey(mr))
            {
                Material orig = mr.sharedMaterial;
                if (orig == null) return;

                Material fadeMat = CreateTransparentClone(orig);
                Color origCol = fadeMat.HasProperty(BaseColorId)
                    ? fadeMat.GetColor(BaseColorId)
                    : (fadeMat.HasProperty(LegacyColorId) ? fadeMat.GetColor(LegacyColorId) : Color.white);

                mr.sharedMaterial = fadeMat;
                _trackedMeshes[mr] = new TrackedMeshState
                {
                    OriginalSharedMat = orig,
                    FadeInstanceMat = fadeMat,
                    OriginalColor = origCol,
                    CurrentAlpha = origCol.a
                };
            }
        }

        private static Material CreateTransparentClone(Material source)
        {
            Material m = new Material(source);
            // Explicitly configure URP Lit/Unlit Transparent Two-Sided blend so alpha 0.34 renders as crisp translucent silhouette
            if (m.HasProperty(SurfaceId)) m.SetFloat(SurfaceId, 1f);
            if (m.HasProperty(BlendId)) m.SetFloat(BlendId, 0f);
            if (m.HasProperty(AlphaClipId)) m.SetFloat(AlphaClipId, 0f);
            if (m.HasProperty(CutoffId)) m.SetFloat(CutoffId, 0.01f);
            if (m.HasProperty(CullId)) m.SetFloat(CullId, 0f); // Keep Two-Sided!
            if (m.HasProperty(SrcBlendId)) m.SetInt(SrcBlendId, (int)BlendMode.SrcAlpha);
            if (m.HasProperty(DstBlendId)) m.SetInt(DstBlendId, (int)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty(ZWriteId)) m.SetInt(ZWriteId, 0);
            m.DisableKeyword("_ALPHATEST_ON");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            return m;
        }

        private void LocatePlayer()
        {
            GameObject p = GameObject.Find("Quene_Player") ?? GameObject.FindGameObjectWithTag("Player");
            if (p != null) _playerTransform = p.transform;
        }

        private void RefreshEnvironmentCache()
        {
            _cachedEnvironmentRenderers.Clear();
            Renderer[] all = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude);
            for (int i = 0; i < all.Length; i++)
            {
                Renderer r = all[i];
                if (r == null || IsExcludedTransform(r.transform)) continue;
                if (!(r is MeshRenderer) && !(r is SpriteRenderer)) continue;

                // Track ONLY tall individual foreground props (trees, large rocks, arches: height >= 2.2m, width <= 16m)
                Bounds b = r.bounds;
                if (b.size.y >= 2.2f && b.size.x <= 16f && b.size.z <= 16f)
                {
                    _cachedEnvironmentRenderers.Add(r);
                }
            }
        }

        private bool IsExcludedTransform(Transform t)
        {
            if (t == null) return true;
            if (_playerTransform != null && (t == _playerTransform || t.IsChildOf(_playerTransform) || t.root == _playerTransform.root))
            {
                return true;
            }
            if (t.CompareTag("Player") || t.root.CompareTag("Player")) return true;
            if (t.GetComponentInParent<EnemyAI>() != null) return true;
            if (t.GetComponent<Terrain>() != null) return true;
            string n = t.name.ToLowerInvariant();
            if (n.Contains("water") || n.Contains("ocean") || n.Contains("terrain") ||
                n.Contains("forage") || n.Contains("loot") || n.Contains("ground") || n.Contains("bridge"))
            {
                return true;
            }
            return false;
        }
    }
}
