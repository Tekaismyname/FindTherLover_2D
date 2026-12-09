using UnityEngine;
using UnityEngine.InputSystem;
using FindTheLover.Combat;

namespace FindTheLover.PlayerLocomotion
{
    /// <summary>
    /// Controls 3D character movement across terrain slopes using CharacterController,
    /// calculates camera-relative directional motion, applies physical gravity,
    /// and synchronizes animation BlendTree parameters (PosX, PosY).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(SpriteRenderer))]
    public class PlayerLocomotion : MonoBehaviour
    {
        [Header("Input Actions (New Input System)")]
        [Tooltip("Reference to the 2D movement action (Value > Vector2)")]
        [SerializeField] private InputActionReference moveAction;
        [Tooltip("Reference to the sprint action (Button)")]
        [SerializeField] private InputActionReference sprintAction;

        [Header("Movement Speeds")]
        [Tooltip("Standard walking speed in units per second")]
        [SerializeField] private float walkSpeed = 4.0f;
        [Tooltip("Running sprint speed in units per second")]
        [SerializeField] private float runSpeed = 7.0f;
        [Tooltip("Acceleration smoothing factor")]
        [SerializeField] private float acceleration = 12.0f;
        [Tooltip("Braking deceleration rate when releasing movement keys (higher = less sliding)")]
        [SerializeField] private float deceleration = 80.0f;
        [Header("Physics & Ground Snapping")]
        [Tooltip("Gravity multiplier applied when falling")]
        [SerializeField] private float gravityMultiplier = 2.0f;
        [Tooltip("Downward grounding force to keep player glued to slopes")]
        [SerializeField] private float groundStickForce = 3.0f;

        [Header("Sprite Settings")]
        [Tooltip("Automatically flip sprite horizontally when moving left")]
        [SerializeField] private bool autoFlipX = false;

        [Header("Water Boundary Guard (Prohibits Wading into Ocean / Lakes)")]
        [Tooltip("Prevents the player from walking into deep water while allowing bridge crossings.")]
        [SerializeField] private bool blockWaterEntry = true;
        [Tooltip("Elevation safety buffer above the water plane before blocking shoreline entry.")]
        [SerializeField] private float waterShoreMargin = 0.34f;

        [Header("Juice & Effects")]
        [Tooltip("Particle system spawned at player feet while walking and sprinting")]
        [SerializeField] private ParticleSystem footstepDustParticle;

        private struct WaterBodyVolume
        {
            public Bounds Bounds;
            public float SurfaceY;
        }

        private readonly System.Collections.Generic.List<WaterBodyVolume> _waterBodies = new System.Collections.Generic.List<WaterBodyVolume>();
        private float _detectedWaterLevelY = 5.20f;
        private float _nextFootstepBurstTime;
        private ParticleSystem _shoreSplashParticle;
        private float _nextShoreSplashTime;

        // Component references
        private CharacterController characterController;
        private Animator animator;
        private SpriteRenderer spriteRenderer;
        private PlayerCombat playerCombat;
        private HealthSystem healthSystem;
        private UnityEngine.Camera mainCamera;

        // Runtime state
        private Vector2 moveInput;
        private Vector3 currentVelocity;
        private float verticalVelocity;
        private bool isSprinting;
        private float _speedMultiplier = 1f;

        private Vector2 lastFacingDirection = new Vector2(0f, -1f);
        private Vector3 lastWorldFacingDirection = Vector3.back;

        public Vector2 LastFacingDirection => lastFacingDirection;
        public Vector3 LastWorldFacingDirection => lastWorldFacingDirection;
        public bool IsSprinting => isSprinting && moveInput.sqrMagnitude > 0.05f;
        public float SpeedMultiplier => _speedMultiplier;

        /// <summary>
        /// Sets the movement speed multiplier applied by augments or buffs (e.g., 1.2 for +20% speed).
        /// </summary>
        public void SetSpeedMultiplier(float multiplier)
        {
            _speedMultiplier = Mathf.Clamp(multiplier, 0.2f, 3.0f);
        }
        // Pre-computed Animator parameter hashes for optimal performance
        private static readonly int PosXHash = Animator.StringToHash("PosX");
        private static readonly int PosYHash = Animator.StringToHash("PosY");
        private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");
        private static readonly int TakeHitHash = Animator.StringToHash("TakeHit");
        private static readonly int IsDeadHash = Animator.StringToHash("IsDead");

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            animator = GetComponent<Animator>();
            spriteRenderer = GetComponent<SpriteRenderer>();
            playerCombat = GetComponent<PlayerCombat>();
            healthSystem = GetComponent<HealthSystem>();
            mainCamera = UnityEngine.Camera.main;

            // Configure CharacterController defaults if not set
            if (characterController != null)
            {
                characterController.slopeLimit = 50f;
                characterController.stepOffset = 0.5f;
                if (characterController.height < 1.0f)
                {
                    characterController.height = 1.8f;
                    characterController.center = new Vector3(0f, 0.9f, 0f);
                    characterController.radius = 0.4f;
                }
            }

            DetectSceneWaterLevel();
            ConfigureSoftFootstepVfx();
            EnsureShoreSplashVfx();
        }

        /// <summary>
        /// Pure deterministic water-entry check used by locomotion and automated unit tests.
        /// Returns true when the destination terrain is submerged below waterLevel + shoreMargin
        /// AND there is no solid bridge deck supporting the player above water.
        /// </summary>
        public static bool IsPointBlockedByWater(
            float terrainHeight,
            float waterLevel,
            float shoreMargin,
            bool hasBridgeFloorAboveWater)
        {
            if (hasBridgeFloorAboveWater) return false;
            return terrainHeight < (waterLevel + Mathf.Max(0f, shoreMargin));
        }

        private void DetectSceneWaterLevel()
        {
            _waterBodies.Clear();
            _detectedWaterLevelY = 5.20f;

            Renderer[] allRenderers = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude);
            for (int i = 0; i < allRenderers.Length; i++)
            {
                Renderer r = allRenderers[i];
                if (r == null) continue;
                string n = r.gameObject.name.ToLowerInvariant();
                if (!(n.Contains("water") || n.Contains("ocean") || n.Contains("lake") || n.Contains("swamp_water"))) continue;
                if (n.Contains("splash") || n.Contains("vfx") || n.Contains("particle")) continue;

                Bounds b = r.bounds;
                if (b.size.x < 4f || b.size.z < 4f) continue;

                float surfY = Mathf.Max(r.transform.position.y, b.max.y);
                _waterBodies.Add(new WaterBodyVolume { Bounds = b, SurfaceY = surfY });
                if (n.Contains("ocean")) _detectedWaterLevelY = surfY;
            }
        }

        private float GetEffectiveWaterLevelAt(Vector3 worldPos)
        {
            float maxSurf = _detectedWaterLevelY;
            for (int i = 0; i < _waterBodies.Count; i++)
            {
                Bounds b = _waterBodies[i].Bounds;
                if (worldPos.x >= b.min.x - 1f && worldPos.x <= b.max.x + 1f &&
                    worldPos.z >= b.min.z - 1f && worldPos.z <= b.max.z + 1f)
                {
                    if (_waterBodies[i].SurfaceY > maxSurf)
                    {
                        maxSurf = _waterBodies[i].SurfaceY;
                    }
                }
            }
            return maxSurf;
        }

        private bool IsDestinationBlockedByWater(Vector3 worldPos)
        {
            if (!blockWaterEntry) return false;

            float localWaterY = GetEffectiveWaterLevelAt(worldPos);

            // Allow crossing solid bridges/piers spanning above water
            bool hasBridgeFloor = false;
            Vector3 rayStart = new Vector3(worldPos.x, Mathf.Max(transform.position.y + 1.8f, localWaterY + 2.5f), worldPos.z);
            RaycastHit[] hits = Physics.RaycastAll(rayStart, Vector3.down, 8.5f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null || col.transform.root == transform.root) continue;
                if (col is TerrainCollider) continue;
                string lower = col.gameObject.name.ToLowerInvariant();
                if (lower.Contains("water") || lower.Contains("ocean") || lower.Contains("lake")) continue;

                if (hits[i].point.y >= localWaterY + 0.30f)
                {
                    hasBridgeFloor = true;
                    break;
                }
            }

            if (hasBridgeFloor) return false;

            if (!TrySampleTerrainHeightAt(worldPos, out float terrainY))
            {
                return true;
            }

            return IsPointBlockedByWater(terrainY, localWaterY, waterShoreMargin, false);
        }

        private static bool TrySampleTerrainHeightAt(Vector3 worldPos, out float height)
        {
            height = 0f;
            Terrain[] terrains = Terrain.activeTerrains;
            for (int i = 0; i < terrains.Length; i++)
            {
                Terrain t = terrains[i];
                if (t == null || t.terrainData == null) continue;
                Vector3 tp = t.transform.position;
                Vector3 ts = t.terrainData.size;
                if (worldPos.x >= tp.x && worldPos.x <= tp.x + ts.x && worldPos.z >= tp.z && worldPos.z <= tp.z + ts.z)
                {
                    height = t.SampleHeight(worldPos) + tp.y;
                    return true;
                }
            }
            return false;
        }

        private void ConfigureSoftFootstepVfx()
        {
            if (footstepDustParticle == null) return;
            var main = footstepDustParticle.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.58f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.34f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 1.05f);
            main.gravityModifier = -0.10f; // Gentle airy puff lift
            main.maxParticles = 48;

            var emission = footstepDustParticle.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f; // Driven by rhythmic footstep bursts for crisp cadence

            var colOverLife = footstepDustParticle.colorOverLifetime;
            colOverLife.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0.45f, 0.45f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = new ParticleSystem.MinMaxGradient(g);

            var sizeOverLife = footstepDustParticle.sizeOverLifetime;
            sizeOverLife.enabled = true;
            AnimationCurve sc = new AnimationCurve(
                new Keyframe(0f, 0.45f),
                new Keyframe(0.35f, 1.05f),
                new Keyframe(1f, 1.55f));
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, sc);

            var pr = footstepDustParticle.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                ApplySoftRadialParticleMaterial(pr, new Color(0.90f, 0.85f, 0.72f, 0.85f));
                pr.sortingOrder = -1;
            }
        }

        private void EnsureShoreSplashVfx()
        {
            if (_shoreSplashParticle != null) return;
            GameObject go = new GameObject("ShorelineSplash_VFX");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.15f, 0f);

            _shoreSplashParticle = go.AddComponent<ParticleSystem>();
            var main = _shoreSplashParticle.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.52f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
            main.startColor = new Color(0.78f, 0.96f, 1.00f, 0.85f);
            main.gravityModifier = 0.65f;
            main.maxParticles = 32;

            var emission = _shoreSplashParticle.emission;
            emission.enabled = false;

            var shape = _shoreSplashParticle.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 36f;
            shape.radius = 0.28f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var pr = go.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                ApplySoftRadialParticleMaterial(pr, new Color(0.84f, 0.97f, 1.00f, 0.92f));
                pr.sortingOrder = 1;
            }
        }

        private static void ApplySoftRadialParticleMaterial(ParticleSystemRenderer pr, Color tint)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Sprites/Default");
            if (sh == null) return;

            Texture2D tex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < 32; y++)
            {
                for (int x = 0; x < 32; x++)
                {
                    float dx = (x - 15.5f) / 14.5f;
                    float dy = (y - 15.5f) / 14.5f;
                    float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                    float a = Mathf.Pow(1f - d, 1.8f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();

            Material mat = new Material(sh);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            mat.renderQueue = 3000;
            pr.sharedMaterial = mat;
        }

        private Color ResolveBiomeDustColor()
        {
            if (TrySampleTerrainHeightAt(transform.position, out float h) && h < _detectedWaterLevelY + 1.55f)
            {
                return new Color(0.95f, 0.86f, 0.64f, 0.68f); // Golden beach sand
            }
            if (transform.position.x > 250f)
            {
                return new Color(0.52f, 0.68f, 0.56f, 0.62f); // Zone 2 swamp moss mist
            }
            return new Color(0.78f, 0.72f, 0.56f, 0.60f); // Zone 1 warm sunlit earth
        }

        private void OnEnable()
        {
            if (moveAction != null && moveAction.action != null) moveAction.action.Enable();
            if (sprintAction != null && sprintAction.action != null) sprintAction.action.Enable();
            if (healthSystem != null)
            {
                healthSystem.OnDamaged += HandlePlayerDamaged;
                healthSystem.OnDeath += HandlePlayerDeath;
            }
        }

        private void OnDisable()
        {
            if (moveAction != null && moveAction.action != null) moveAction.action.Disable();
            if (sprintAction != null && sprintAction.action != null) sprintAction.action.Disable();
            if (healthSystem != null)
            {
                healthSystem.OnDamaged -= HandlePlayerDamaged;
                healthSystem.OnDeath -= HandlePlayerDeath;
            }
        }

        private void HandlePlayerDamaged(Vector3 hitPoint)
        {
            if (animator != null && (healthSystem == null || !healthSystem.IsDead))
            {
                animator.SetFloat(PosXHash, lastFacingDirection.x);
                animator.SetFloat(PosYHash, lastFacingDirection.y);
                animator.SetTrigger(TakeHitHash);
            }
        }

        private void HandlePlayerDeath()
        {
            if (animator != null)
            {
                animator.SetFloat(PosXHash, lastFacingDirection.x);
                animator.SetFloat(PosYHash, lastFacingDirection.y);
                animator.SetBool(IsDeadHash, true);
            }
        }

        private void Update()
        {
            if (mainCamera == null) mainCamera = UnityEngine.Camera.main;

            ProcessInput();
            ApplyMovement();
            UpdateAnimation();
        }

        /// <summary>
        /// Reads directional movement vector and sprint button from New Input System.
        /// </summary>
        private void ProcessInput()
        {
            // Strictly honor rebindable keyboard movement keys from GameSettingsManager, with optional Gamepad stick fallback
            Vector2 customKeyMove = FindTheLover.Core.GameSettingsManager.ReadMovementInput();
            if (customKeyMove.sqrMagnitude > 0.001f)
            {
                moveInput = customKeyMove;
            }
            else if (Gamepad.current != null)
            {
                moveInput = Gamepad.current.leftStick.ReadValue();
                if (moveInput.sqrMagnitude > 1f) moveInput.Normalize();
            }
            else
            {
                moveInput = Vector2.zero;
            }

            isSprinting = FindTheLover.Core.GameSettingsManager.IsSprintPressed() ||
                          (Gamepad.current != null && Gamepad.current.leftStickButton.isPressed);

            // Handle horizontal sprite flipping
            if (autoFlipX && spriteRenderer != null)
            {
                if (moveInput.x > 0.05f) spriteRenderer.flipX = false;
                else if (moveInput.x < -0.05f) spriteRenderer.flipX = true;
            }

            if (moveInput.sqrMagnitude > 0.05f)
            {
                lastFacingDirection = moveInput.normalized;
            }
        }

        /// <summary>
        /// Calculates camera-relative 3D motion vector and moves CharacterController.
        /// </summary>
        private void ApplyMovement()
        {
            if (characterController == null) return;

            // Lock movement while dead or locked in an attack animation
            if ((healthSystem != null && healthSystem.IsDead) || (playerCombat != null && playerCombat.IsMovementLocked()))
            {
                moveInput = Vector2.zero;
            }

            // 1. Calculate camera-relative movement direction in X-Z ground plane
            Vector3 camForward = mainCamera != null ? mainCamera.transform.forward : Vector3.forward;
            Vector3 camRight = mainCamera != null ? mainCamera.transform.right : Vector3.right;
            camForward.y = 0f;
            camRight.y = 0f;
            camForward.Normalize();
            camRight.Normalize();

            Vector3 targetDirection = (camRight * moveInput.x + camForward * moveInput.y);
            if (targetDirection.sqrMagnitude > 0.05f)
            {
                lastWorldFacingDirection = targetDirection.normalized;
            }
                        // 2. Check if the player is actively pressing movement keys
            bool hasMoveInput = moveInput.sqrMagnitude > 0.01f;

            // Calculate target horizontal speed (Run speed, Walk speed, or 0 when stopping) scaled by augment multiplier
            float targetSpeed = hasMoveInput ? (isSprinting ? runSpeed : walkSpeed) * _speedMultiplier : 0f;
            Vector3 targetHorizontalVelocity = targetDirection * targetSpeed;

            // Select acceleration when moving, or high-friction deceleration when stopping to prevent foot sliding
            float speedChangeRate = hasMoveInput ? acceleration : deceleration;

            // Smoothly move current velocity toward target velocity using the selected rate
            currentVelocity = Vector3.MoveTowards(currentVelocity, targetHorizontalVelocity, speedChangeRate * Time.deltaTime);
            // 3. Gravity and slope grounding
            if (characterController.isGrounded)
            {
                // Firm downward stick force so player doesn't float down slopes
                verticalVelocity = -groundStickForce;
            }
            else
            {
                verticalVelocity += Physics.gravity.y * gravityMultiplier * Time.deltaTime;
            }

            // 4. Water Boundary Guard: prohibit wading into ocean/lakes with smooth shoreline sliding
            Vector3 horizontalStep = currentVelocity * Time.deltaTime;
            if (blockWaterEntry && horizontalStep.sqrMagnitude > 0.00001f)
            {
                Vector3 probeAhead = transform.position + horizontalStep + horizontalStep.normalized * 0.45f;
                if (IsDestinationBlockedByWater(probeAhead))
                {
                    // Try wall-sliding along X-only or Z-only so Quene glides naturally along beaches
                    Vector3 slideX = new Vector3(horizontalStep.x, 0f, 0f);
                    Vector3 slideZ = new Vector3(0f, 0f, horizontalStep.z);
                    bool canX = Mathf.Abs(slideX.x) > 0.0001f && !IsDestinationBlockedByWater(transform.position + slideX + Vector3.right * Mathf.Sign(slideX.x) * 0.45f);
                    bool canZ = Mathf.Abs(slideZ.z) > 0.0001f && !IsDestinationBlockedByWater(transform.position + slideZ + Vector3.forward * Mathf.Sign(slideZ.z) * 0.45f);

                    if (canX && !canZ) currentVelocity.z = 0f;
                    else if (canZ && !canX) currentVelocity.x = 0f;
                    else currentVelocity = Vector3.zero;

                    // Emit gentle shoreline water splash when pushing against the surf
                    if (_shoreSplashParticle != null && Time.time >= _nextShoreSplashTime)
                    {
                        _nextShoreSplashTime = Time.time + 0.42f;
                        _shoreSplashParticle.Emit(5);
                    }
                }
            }

            // 5. Combine horizontal motion and vertical gravity
            Vector3 finalMotion = currentVelocity;
            finalMotion.y = verticalVelocity;

            // 6. Biome-aware rhythmic Footstep Dust VFX (subtle on Walk, lively on Sprint)
            if (footstepDustParticle != null)
            {
                bool isMovingGrounded = moveInput.sqrMagnitude > 0.08f && characterController.isGrounded && currentVelocity.sqrMagnitude > 0.5f;
                if (isMovingGrounded && Time.time >= _nextFootstepBurstTime)
                {
                    var main = footstepDustParticle.main;
                    main.startColor = ResolveBiomeDustColor();
                    int count = isSprinting ? 4 : 2;
                    footstepDustParticle.Emit(count);
                    _nextFootstepBurstTime = Time.time + (isSprinting ? 0.16f : 0.30f);
                }
            }

            characterController.Move(finalMotion * Time.deltaTime);
        }

        /// <summary>
        /// Updates the 2D Animator BlendTree with directional coordinates.
        /// </summary>
        private void UpdateAnimation()
        {
            if (animator == null) return;

            bool isDead = healthSystem != null && healthSystem.IsDead;
            animator.SetBool(IsDeadHash, isDead);
            if (isDead) return;

            // Không ghi đè khi nhân vật đang vung kiếm
            if (playerCombat != null && playerCombat.IsMovementLocked()) return;

            if (moveInput.sqrMagnitude > 0.01f)
            {
                // ĐANG DI CHUYỂN
                animator.SetBool(IsMovingHash, true);

                float blendMultiplier = isSprinting ? 2.0f : 1.0f;
                animator.SetFloat(PosXHash, moveInput.x * blendMultiplier);
                animator.SetFloat(PosYHash, moveInput.y * blendMultiplier);
            }
            else
            {
                // ĐỨNG YÊN: Giữ nguyên hướng nhìn cuối cùng để Animator phát đúng Idle tương ứng!
                animator.SetBool(IsMovingHash, false);

                animator.SetFloat(PosXHash, lastFacingDirection.x);
                animator.SetFloat(PosYHash, lastFacingDirection.y);
            }
        }
    }
}
