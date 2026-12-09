using UnityEngine;
using FindTheLover.Combat;
using System.Collections;

namespace FindTheLover.Player
{
    /// <summary>
    /// Logic Layer: Listens to player death event, handles respawn flow,
    /// and safely teleports the character back to the campfire sanctuary.
    /// </summary>
    public class PlayerRespawnController : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Player HealthSystem reference.")]
        [SerializeField] private HealthSystem healthSystem;

        [Tooltip("Spawn point anchor located beside the Campfire.")]
        [SerializeField] private Transform campfireSpawnPoint;

        [Header("Singleplayer Modal Integration")]
        [Tooltip("When false and SurvivalFlowModalUI exists in scene, waits for the player to click Respawn on the Game Over screen.")]
        [SerializeField] private bool autoRespawnWithoutModal = false;

        private CharacterController _characterController;

        private void Awake()
        {
            if (healthSystem == null) healthSystem = GetComponent<HealthSystem>();
            _characterController = GetComponent<CharacterController>();
        }

        private void OnEnable()
        {
            if (healthSystem != null) healthSystem.OnDeath += HandlePlayerDeath;
        }

        private void OnDisable()
        {
            if (healthSystem != null) healthSystem.OnDeath -= HandlePlayerDeath;
        }

        private void HandlePlayerDeath()
        {
            bool hasGameOverModal = Object.FindAnyObjectByType<FindTheLover.UI.SurvivalFlowModalUI>(FindObjectsInactive.Include) != null;
            if (!autoRespawnWithoutModal && hasGameOverModal)
            {
                Debug.Log("[PlayerRespawnController] Player perished! Handing off to SurvivalFlowModalUI Game Over screen.");
                return;
            }

            Debug.Log("[PlayerRespawnController] Player perished! Teleporting to Campfire in 1.5s...");
            StartCoroutine(RespawnRoutine(1.5f));
        }

        /// <summary>
        /// Immediately revives the player at full health beside the Campfire Sanctuary,
        /// aligned accurately with Quene's standardized -2.32m sprite feet baseline.
        /// Invoked by SurvivalFlowModalUI when clicking "RESPAWN AT CAMPFIRE".
        /// </summary>
        public void RespawnNowAtCampfire()
        {
            if (_characterController != null) _characterController.enabled = false;

            Vector3 targetPos;
            if (FindTheLover.Environment.CampfireSanctuary.TryGetActiveCampfirePosition(out Vector3 activeCampfirePos))
            {
                // Spawn just beside the lit Campfire (1.5m south) so Quene doesn't stand inside the flames
                targetPos = activeCampfirePos + new Vector3(0f, 0f, -1.5f);
            }
            else if (campfireSpawnPoint != null)
            {
                targetPos = campfireSpawnPoint.position;
            }
            else
            {
                targetPos = new Vector3(0f, 10.2f, 0f);
            }

            Terrain owner = FindTerrainCovering(targetPos);
            if (owner != null)
            {
                float groundY = owner.SampleHeight(targetPos) + owner.transform.position.y;
                targetPos.y = groundY + 2.38f;
            }

            transform.position = targetPos;

            if (_characterController != null) _characterController.enabled = true;

            if (healthSystem != null)
            {
                healthSystem.SetMaxHealth(healthSystem.MaxHealth, resetCurrentHealth: true);
            }

            // Single-use Campfire rule: extinguish & consume the Campfire immediately upon reviving!
            FindTheLover.Environment.CampfireSanctuary.ConsumeActiveCampfireOnRevive();

            Debug.Log($"[PlayerRespawnController] Player safely revived at Campfire Sanctuary ({targetPos})! Campfire consumed.");
        }

        private static Terrain FindTerrainCovering(Vector3 worldPos)
        {
            Terrain[] all = Terrain.activeTerrains;
            for (int i = 0; i < all.Length; i++)
            {
                Terrain t = all[i];
                if (t == null || t.terrainData == null) continue;
                Vector3 tp = t.transform.position;
                Vector3 ts = t.terrainData.size;
                if (worldPos.x >= tp.x && worldPos.x <= tp.x + ts.x && worldPos.z >= tp.z && worldPos.z <= tp.z + ts.z)
                {
                    return t;
                }
            }
            return Terrain.activeTerrain;
        }

        private IEnumerator RespawnRoutine(float delay)
        {
            yield return new WaitForSeconds(delay);

            // Abort campfire respawn if an augment (e.g., Immortal Lover Bond) already revived the player
            if (healthSystem != null && !healthSystem.IsDead)
            {
                yield break;
            }

            RespawnNowAtCampfire();
        }
    }
}