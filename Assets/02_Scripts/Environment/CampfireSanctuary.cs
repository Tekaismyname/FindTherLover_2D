using System;
using UnityEngine;
using FindTheLover.Combat;
using FindTheLover.UI;
using FindTheLover.UI.Data;

namespace FindTheLover.Environment
{
    /// <summary>
    /// Logic & Presentation Layer: Craftable Single-Use Campfire Sanctuary (Max 1 Active in World).
    /// Provides warm healing & nighttime monster shelter while lit, serves as Quene's Respawn Anchor,
    /// and automatically extinguishes & disappears after 1 revive so players must craft & place a new Campfire!
    /// </summary>
    [RequireComponent(typeof(SphereCollider))]
    public class CampfireSanctuary : MonoBehaviour
    {
        public static CampfireSanctuary Instance { get; private set; }
        public static bool HasActiveCampfire => Instance != null && Instance.gameObject.activeInHierarchy;
        public static event Action<CampfireSanctuary> OnCampfireStateChanged;

        [Header("Sanctuary Configuration")]
        [Tooltip("Safe perimeter radius in meters.")]
        [SerializeField] private float sanctuaryRadius = 5.5f;

        [Tooltip("Health points regenerated per second while the player rests inside.")]
        [SerializeField] private float healPerSecond = 4.0f;

        [Header("Atmosphere")]
        [Tooltip("Point Light simulating the flickering warm flame.")]
        [SerializeField] private Light fireLight;

        private HealthSystem _playerHealth;
        private SphereCollider _triggerCollider;

        public float SanctuaryRadius => sanctuaryRadius;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            OnCampfireStateChanged = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _triggerCollider = GetComponent<SphereCollider>();
            _triggerCollider.isTrigger = true;
            _triggerCollider.radius = sanctuaryRadius;
            OnCampfireStateChanged?.Invoke(this);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                OnCampfireStateChanged?.Invoke(null);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag("Player") || other.GetComponentInParent<PlayerLocomotion.PlayerLocomotion>() != null)
            {
                _playerHealth = other.GetComponentInChildren<HealthSystem>() ?? other.GetComponentInParent<HealthSystem>();
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.CompareTag("Player") || other.GetComponentInParent<PlayerLocomotion.PlayerLocomotion>() != null)
            {
                _playerHealth = null;
            }
        }

        private void Update()
        {
            if (_playerHealth != null && !_playerHealth.IsDead && _playerHealth.CurrentHealth < _playerHealth.MaxHealth)
            {
                _playerHealth.Heal(healPerSecond * Time.deltaTime);
            }

            if (fireLight != null)
            {
                fireLight.intensity = Mathf.PingPong(Time.time * 2.8f, 0.7f) + 2.8f;
            }
        }

        public bool IsPositionInSanctuary(Vector3 targetPosition)
        {
            return Vector3.Distance(transform.position, targetPosition) <= sanctuaryRadius;
        }

        public static bool TryGetActiveCampfirePosition(out Vector3 pos)
        {
            if (HasActiveCampfire)
            {
                pos = Instance.transform.position;
                return true;
            }
            pos = Vector3.zero;
            return false;
        }

        /// <summary>
        /// Spawns a single craftable 3D Campfire Sanctuary at <paramref name="worldPos"/>.
        /// Enforces the Max-1-Active-Campfire rule: returns null if a lit Campfire already exists.
        /// </summary>
        public static CampfireSanctuary SpawnCampfireAt(Vector3 worldPos)
        {
            if (HasActiveCampfire) return null;

            float groundY = SampleGroundHeight(worldPos);
            Vector3 groundedPos = new Vector3(worldPos.x, groundY, worldPos.z);

            GameObject root = new GameObject("Campfire_Sanctuary_Placed");
            root.transform.position = groundedPos;

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material stoneMat = new Material(urpLit) { color = new Color(0.42f, 0.40f, 0.38f, 1f) };
            Material logMat = new Material(urpLit) { color = new Color(0.32f, 0.19f, 0.10f, 1f) };
            Material flameMat = new Material(urpLit) { color = new Color(1.0f, 0.55f, 0.10f, 1f) };
            if (flameMat.HasProperty("_EmissionColor"))
            {
                flameMat.EnableKeyword("_EMISSION");
                flameMat.SetColor("_EmissionColor", new Color(3.2f, 1.25f, 0.20f, 1f));
            }

            // Ring of 8 Hearth Stones
            for (int i = 0; i < 8; i++)
            {
                float ang = i * (Mathf.PI * 2f / 8f);
                GameObject st = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                st.name = $"HearthStone_{i}";
                st.transform.SetParent(root.transform, false);
                st.transform.localPosition = new Vector3(Mathf.Cos(ang) * 0.72f, 0.14f, Mathf.Sin(ang) * 0.72f);
                st.transform.localScale = new Vector3(0.34f, 0.24f, 0.30f);
                Destroy(st.GetComponent<Collider>());
                st.GetComponent<Renderer>().sharedMaterial = stoneMat;
            }

            // Crossed Campfire Logs
            for (int i = 0; i < 3; i++)
            {
                GameObject log = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                log.name = $"Log_{i}";
                log.transform.SetParent(root.transform, false);
                log.transform.localPosition = new Vector3(0f, 0.18f, 0f);
                log.transform.localRotation = Quaternion.Euler(78f, i * 60f, 0f);
                log.transform.localScale = new Vector3(0.16f, 0.52f, 0.16f);
                Destroy(log.GetComponent<Collider>());
                log.GetComponent<Renderer>().sharedMaterial = logMat;
            }

            // Glowing Flame Core
            GameObject flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flame.name = "FlameCore";
            flame.transform.SetParent(root.transform, false);
            flame.transform.localPosition = new Vector3(0f, 0.42f, 0f);
            flame.transform.localScale = new Vector3(0.46f, 0.72f, 0.46f);
            Destroy(flame.GetComponent<Collider>());
            flame.GetComponent<Renderer>().sharedMaterial = flameMat;

            // Warm Flickering Point Light
            GameObject lightGo = new GameObject("CampfireLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            Light lt = lightGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(1.0f, 0.62f, 0.22f, 1f);
            lt.range = 12f;
            lt.intensity = 3.2f;

            CampfireSanctuary campfire = root.AddComponent<CampfireSanctuary>();
            campfire.fireLight = lt;
            return campfire;
        }

        /// <summary>
        /// Single-Use Revive rule: extinguishes and removes the active Campfire immediately after reviving Quene!
        /// </summary>
        public static bool ConsumeActiveCampfireOnRevive()
        {
            if (!HasActiveCampfire) return false;

            Vector3 pos = Instance.transform.position;
            GameObject toRemove = Instance.gameObject;
            Instance = null;
            OnCampfireStateChanged?.Invoke(null);

            if (Application.isPlaying) Destroy(toRemove);
            else DestroyImmediate(toRemove);

            DamageNumberSpawner.Instance?.SpawnText(
                "CAMPFIRE EXTINGUISHED — CRAFT A NEW ONE!",
                pos + Vector3.up * 2.1f,
                DamagePopupStyle.Blocked);
            return true;
        }

        public static void ClearAllRuntimeCampfires()
        {
            CampfireSanctuary[] all = FindObjectsByType<CampfireSanctuary>(FindObjectsInactive.Include);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null)
                {
                    if (Application.isPlaying) Destroy(all[i].gameObject);
                    else DestroyImmediate(all[i].gameObject);
                }
            }
            Instance = null;
            OnCampfireStateChanged?.Invoke(null);
        }

        private static float SampleGroundHeight(Vector3 pos)
        {
            Terrain[] terrains = Terrain.activeTerrains;
            for (int i = 0; i < terrains.Length; i++)
            {
                Terrain t = terrains[i];
                if (t == null || t.terrainData == null) continue;
                Vector3 tp = t.transform.position;
                Vector3 ts = t.terrainData.size;
                if (pos.x >= tp.x && pos.x <= tp.x + ts.x && pos.z >= tp.z && pos.z <= tp.z + ts.z)
                {
                    return t.SampleHeight(pos) + tp.y;
                }
            }
            return pos.y;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.35f);
            Gizmos.DrawWireSphere(transform.position, sanctuaryRadius);
        }
    }
}
