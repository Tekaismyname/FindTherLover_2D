using System;
using FindTheLover.Combat;
using FindTheLover.Equipment.Data;
using FindTheLover.Player;
using FindTheLover.PlayerLocomotion;
using UnityEngine;

namespace FindTherLover.Player
{
    /// <summary>
    /// Logic & Presentation Layer: Modular Hand Socket controller managing held weapons & tools.
    /// Renders standalone weapon sprites tinted by 5 material tiers, executes juicy procedural swing arcs
    /// synchronized with PlayerCombat combos, dynamically layers SortingOrder (in front/behind Quene),
    /// and eliminates the need for dozens of baked weapon character spritesheets.
    /// </summary>
    public class PlayerEquipment : MonoBehaviour
    {
        [Header("Modular Hand Socket Configuration")]
        [Tooltip("Pivot transform anchored near the character's hand/hip.")]
        [SerializeField] private Transform beltSocket;

        [Tooltip("Hand anchor offset relative to character center when facing Front (South).")]
        [SerializeField] private Vector2 handOffsetRight = new Vector2(0.74f, -0.78f);

        [Tooltip("Hand anchor offset when in Side profile (Right; mirrored automatically for Left).")]
        [SerializeField] private Vector2 handOffsetSide = new Vector2(0.46f, -0.76f);

        [Tooltip("Hand anchor offset when facing away (Back / North).")]
        [SerializeField] private Vector2 handOffsetBack = new Vector2(0.64f, -0.68f);

        [Tooltip("Small local Z separation (meters) to prevent 3D Z-fighting with the character sprite when orbiting horizontally.")]
        [SerializeField] private float depthLayerZOffset = 0.08f;

        [Tooltip("Idle resting Z rotation angle (degrees) for modular sprites when facing right.")]
        [SerializeField] private float idleTiltAngle = -14f;

        [Header("Starting Equipment")]
        [Tooltip("Item automatically equipped upon scene initialization if Hotbar does not override.")]
        [SerializeField] private EquipmentItemDataSO initialEquipment;

        [Header("Procedural Slash Juice")]
        [Tooltip("Forward thrust push distance during a fallback procedural melee swing.")]
        [SerializeField] private float swingForwardReach = 0.65f;

        [Tooltip("Temporary scale punch peak during weapon swing.")]
        [SerializeField] private float swingScalePunch = 1.18f;

        /// <summary>
        /// Single discrete animation frame pose anchoring the Modular Hand Socket directly to Quene's pixel fist.
        /// </summary>
        [Serializable]
        public struct HandFramePose
        {
            public Vector2 localPosition;
            public float localZAngle;
            public int sortingOffset;

            public HandFramePose(float x, float y, float zAngle, int sortingOffset = 2)
            {
                this.localPosition = new Vector2(x, y);
                this.localZAngle = zAngle;
                this.sortingOffset = sortingOffset;
            }
        }

        [Header("Frame-by-Frame Hand Socket Poses (OneHandSlash - Sword, 6 Frames)")]
        [Tooltip("Enable to lock your manual Inspector tweaks; leave unchecked to auto-sync calibrated pixel-exact poses.")]
        [SerializeField] private bool useCustomInspectorPoses = false;

        [SerializeField] private HandFramePose[] slashFrontFrames = new HandFramePose[]
        {
            new HandFramePose(-0.82f, -0.68f,  145f,  2), // F0: Ready low left
            new HandFramePose(-0.66f, -0.10f,  100f,  2), // F1: Cocking near left chest
            new HandFramePose(-1.04f,  0.18f,   72f,  2), // F2: High left wind-up apex
            new HandFramePose( 0.28f, -0.02f,  -38f,  2), // F3: Explosive mid-slash across right chest
            new HandFramePose( 0.64f, -0.02f,  -68f,  2), // F4: Extended right follow-through
            new HandFramePose(-0.82f, -0.68f,  140f,  2)  // F5: Recovery to ready stance
        };

        [SerializeField] private HandFramePose[] slashSideFrames = new HandFramePose[]
        {
            new HandFramePose( 0.20f, -0.58f,  -20f,  2), // F0: Ready fist at hip
            new HandFramePose( 0.02f, -0.14f,   32f,  2), // F1: Lifting blade to chest
            new HandFramePose(-0.42f,  0.06f,   95f,  2), // F2: Coiled wind-up behind shoulder
            new HandFramePose( 0.70f, -0.04f,  -42f,  2), // F3: Explosive forward horizontal slash
            new HandFramePose( 0.66f, -0.56f,  -92f,  2), // F4: Low downward follow-through
            new HandFramePose( 0.20f, -0.58f,  -20f,  2)  // F5: Recovery back to ready
        };

        [SerializeField] private HandFramePose[] slashBackFrames = new HandFramePose[]
        {
            new HandFramePose( 0.74f, -0.78f,  -30f, -1), // F0: Ready low right behind back
            new HandFramePose( 0.68f, -0.12f,   18f, -1), // F1: Raising right hand
            new HandFramePose( 0.88f,  0.22f,   42f, -1), // F2: High right wind-up
            new HandFramePose(-0.68f, -0.08f,  135f, -1), // F3: Swept across far left
            new HandFramePose( 0.74f, -0.68f,  -85f, -1), // F4: Follow-through lower right
            new HandFramePose( 0.74f, -0.78f,  -30f, -1)  // F5: Recovery
        };

        [Header("Frame-by-Frame Hand Socket Poses (OverheadSwing - Axe/Pickaxe, 6 Frames)")]
        [SerializeField] private HandFramePose[] overheadFrontFrames = new HandFramePose[]
        {
            new HandFramePose(-0.82f, -0.42f,   30f,  2), // F0: Tool ready at side
            new HandFramePose( 0.00f, -0.35f,   45f,  2), // F1: Two-handed lift at chest
            new HandFramePose( 0.00f,  1.70f,   48f,  2), // F2: High overhead apex
            new HandFramePose( 0.00f, -1.10f, -128f,  2), // F3: Explosive vertical cleave downward
            new HandFramePose( 0.00f, -1.42f, -132f,  2), // F4: Low ground impact recoil
            new HandFramePose(-0.82f, -0.42f,   25f,  2)  // F5: Recovery to side
        };

        [SerializeField] private HandFramePose[] overheadSideFrames = new HandFramePose[]
        {
            new HandFramePose( 0.16f, -0.76f,  -15f,  2), // F0: Side ready
            new HandFramePose( 0.44f, -0.40f,   22f,  2), // F1: Two-handed lift forward
            new HandFramePose( 0.34f,  1.55f,   68f,  2), // F2: High overhead wind-up apex
            new HandFramePose( 0.78f,  0.06f,  -45f,  2), // F3: Forward-downward cleave
            new HandFramePose( 0.62f, -1.16f, -108f,  2), // F4: Deep ground impact
            new HandFramePose( 0.16f, -0.76f,  -15f,  2)  // F5: Recovery
        };

        [SerializeField] private HandFramePose[] overheadBackFrames = new HandFramePose[]
        {
            new HandFramePose( 0.74f, -0.58f,  -15f, -1), // F0: Ready behind back
            new HandFramePose( 0.00f, -0.18f,   40f, -1), // F1: Raising tool
            new HandFramePose( 0.00f,  1.68f,   48f, -1), // F2: High overhead above silhouette
            new HandFramePose( 0.00f, -0.88f, -118f, -1), // F3: Downward cleave
            new HandFramePose( 0.00f, -1.25f, -130f, -1), // F4: Ground impact
            new HandFramePose( 0.74f, -0.58f,  -15f, -1)  // F5: Recovery
        };

        // Sibling component references
        private SpriteRenderer _playerSpriteRenderer;
        private Animator _animator;
        private PlayerLocomotion _playerLocomotion;
        private PlayerCombat _playerCombat;
        private PlayerHarvestInteraction _harvestInteraction;
        private HealthSystem _healthSystem;
        private SpriteRenderer _itemSpriteRenderer;

        // Pre-hashed Animator state identifiers for zero-allocation frame & flipX tracking
        private static readonly int StateIdleHash = Animator.StringToHash("Idle_Blend");
        private static readonly int StateMoveHash = Animator.StringToHash("Move_Blend");
        private static readonly int StateOneHandSlashHash = Animator.StringToHash("OneHandSlash_Blend");
        private static readonly int StateOverheadSwingHash = Animator.StringToHash("OverheadSwing_Blend");
        private static readonly int StateEatHealHash = Animator.StringToHash("EatHeal_Blend");
        private static readonly int StateTakeHitHash = Animator.StringToHash("TakeHit_Blend");
        private static readonly int StateDeathHash = Animator.StringToHash("Death_Blend");
        private static readonly int StateAttack01Hash = Animator.StringToHash("Attack01_Blend");
        private static readonly int StateAttack02Hash = Animator.StringToHash("Attack02_Blend");
        private static readonly int StateAttack03Hash = Animator.StringToHash("Attack03_Blend");

        // Runtime equipment state
        private EquipmentItemDataSO currentData;
        private GameObject currentInstance;
        private Vector3 initialSocketScale = Vector3.one;

        // Procedural swing state
        private bool _isSwinging;
        private float _swingElapsed;
        private float _activeSwingDuration = 0.22f;
        private float _activeStartAngle = 55f;
        private float _activeEndAngle = -105f;
        private int _activeComboStep = 1;

        /// <summary>Event broadcast whenever the player equips or unequips gear (consumed by GameDataManager & HotbarUI).</summary>
        public event Action<EquipmentItemDataSO> OnEquipmentChanged;

        public EquipmentItemDataSO CurrentEquippedData => currentData;
        public EquipmentType CurrentEquipmentType => currentData != null ? currentData.equipmentType : EquipmentType.None;
        public float CurrentWeaponDamageBonus => currentData != null ? currentData.weaponDamageBonus : 0f;
        public float CurrentHarvestPowerMultiplier => currentData != null ? Mathf.Max(0.5f, currentData.harvestPowerMultiplier) : 1f;
        public HarvestToolType CurrentHarvestTool
        {
            get
            {
                if (currentData == null) return HarvestToolType.None;
                return currentData.equipmentType switch
                {
                    EquipmentType.Axe => HarvestToolType.Axe,
                    EquipmentType.Pickaxe => HarvestToolType.Pickaxe,
                    _ => HarvestToolType.None
                };
            }
        }
        public bool IsSwinging => _isSwinging;

        public enum FacingDirection2D
        {
            Front,
            Back,
            Right,
            Left
        }

        /// <summary>
        /// Pure deterministic 4-way facing classifier based on camera-relative 2D movement input.
        /// Eliminates flipX desync bugs when transitioning between side attacks and front/back walks.
        /// </summary>
        public static FacingDirection2D ResolveFacingDirection(Vector2 facing)
        {
            if (facing.sqrMagnitude < 0.01f) return FacingDirection2D.Front;

            if (Mathf.Abs(facing.x) >= Mathf.Abs(facing.y) && Mathf.Abs(facing.x) > 0.2f)
            {
                return facing.x < 0f ? FacingDirection2D.Left : FacingDirection2D.Right;
            }

            return facing.y > 0.15f ? FacingDirection2D.Back : FacingDirection2D.Front;
        }

        private void Awake()
        {
            _playerSpriteRenderer = GetComponent<SpriteRenderer>();
            _animator = GetComponent<Animator>();
            _playerLocomotion = GetComponent<PlayerLocomotion>();
            _playerCombat = GetComponent<PlayerCombat>();
            _harvestInteraction = GetComponent<PlayerHarvestInteraction>();
            _healthSystem = GetComponent<HealthSystem>();

            if (!useCustomInspectorPoses)
            {
                ApplyCalibratedDefaultPoses();
            }

            if (beltSocket != null)
            {
                initialSocketScale = beltSocket.localScale;
                if (Mathf.Abs(initialSocketScale.x) < 0.01f) initialSocketScale = Vector3.one;
            }
            else
            {
                GameObject fallback = new GameObject("Hand_Socket");
                fallback.transform.SetParent(transform, false);
                fallback.transform.localPosition = new Vector3(handOffsetRight.x, handOffsetRight.y, 0f);
                beltSocket = fallback.transform;
                initialSocketScale = Vector3.one;
            }
        }

        private void OnEnable()
        {
            if (_playerCombat != null)
            {
                _playerCombat.OnAttackSwingStarted += HandleAttackSwingStarted;
            }
        }

        private void OnDisable()
        {
            if (_playerCombat != null)
            {
                _playerCombat.OnAttackSwingStarted -= HandleAttackSwingStarted;
            }
        }

        private void Start()
        {
            if (currentData == null && initialEquipment != null)
            {
                EquipItem(initialEquipment);
            }
        }

        private void LateUpdate()
        {
            UpdateSwingTimer();
            UpdateSortingAndFlipping();
        }

        /// <summary>
        /// Equips a new item blueprint into the Modular Hand Socket, supporting both custom prefabs
        /// (e.g., Torch/Lantern) and standalone tiered weapon sprites (Sword, Axe, Pickaxe).
        /// </summary>
        public void EquipItem(EquipmentItemDataSO newItem)
        {
            if (newItem == null)
            {
                UnequipCurrentItem();
                return;
            }

            UnequipCurrentItem(silent: true);
            currentData = newItem;

            if (beltSocket != null)
            {
                if (newItem.heldPrefab != null)
                {
                    currentInstance = Instantiate(newItem.heldPrefab, beltSocket);
                    currentInstance.transform.localPosition = newItem.localOffset;
                    currentInstance.transform.localRotation = Quaternion.Euler(newItem.localRotation);
                    _itemSpriteRenderer = currentInstance.GetComponentInChildren<SpriteRenderer>();
                }
                else if (newItem.weaponSprite != null)
                {
                    // Build clean Modular Weapon visual directly from Sprite + Tier Tint Color!
                    currentInstance = new GameObject($"ModularWeapon_{newItem.displayName}");
                    currentInstance.transform.SetParent(beltSocket, false);
                    currentInstance.transform.localPosition = newItem.localOffset;
                    currentInstance.transform.localRotation = Quaternion.Euler(newItem.localRotation);
                    currentInstance.transform.localScale = Vector3.one * Mathf.Max(0.1f, newItem.visualScale);

                    _itemSpriteRenderer = currentInstance.AddComponent<SpriteRenderer>();
                    _itemSpriteRenderer.sprite = newItem.weaponSprite;
                    _itemSpriteRenderer.color = newItem.tierTintColor;
                    if (_playerSpriteRenderer != null)
                    {
                        _itemSpriteRenderer.sortingLayerID = _playerSpriteRenderer.sortingLayerID;
                    }
                }
            }

            SyncToolWithHarvestSystem(newItem.equipmentType);
            Debug.Log($"[PlayerEquipment] Equipped Modular Gear: {newItem.displayName} [{newItem.materialTier} {newItem.equipmentType}] (+{newItem.weaponDamageBonus} DMG)");
            OnEquipmentChanged?.Invoke(currentData);
        }

        /// <summary>
        /// Removes and destroys the currently equipped visual in the hand socket.
        /// </summary>
        public void UnequipCurrentItem(bool silent = false)
        {
            bool hadItem = currentData != null || currentInstance != null;
            if (currentInstance != null)
            {
                Destroy(currentInstance);
                currentInstance = null;
                _itemSpriteRenderer = null;
            }

            currentData = null;
            _isSwinging = false;
            SyncToolWithHarvestSystem(EquipmentType.None);

            if (!silent && hadItem)
            {
                OnEquipmentChanged?.Invoke(null);
            }
        }

        /// <summary>
        /// Starts a procedural weapon swing arc on the Modular Hand Socket matching the active combo step.
        /// </summary>
        public void TriggerWeaponSwing(int comboStep = 1)
        {
            if (currentData == null || currentInstance == null) return;

            _activeComboStep = Mathf.Clamp(comboStep, 1, 3);
            _activeSwingDuration = Mathf.Max(0.08f, currentData.swingDuration);
            _swingElapsed = 0f;
            _isSwinging = true;

            // Alternate slash arc direction per combo step for juicy 3-hit visual variety!
            if (_activeComboStep == 2 && currentData.equipmentType == EquipmentType.Sword)
            {
                // Combo Step 2: Reverse upward backhand slash
                _activeStartAngle = currentData.swingEndAngle;
                _activeEndAngle = currentData.swingStartAngle + 15f;
            }
            else if (_activeComboStep == 3)
            {
                // Combo Step 3: Wide heavy finisher arc
                _activeStartAngle = currentData.swingStartAngle + 25f;
                _activeEndAngle = currentData.swingEndAngle - 25f;
            }
            else
            {
                // Combo Step 1 / Axe Chop / Pickaxe Mine: Crisp downward cleave
                _activeStartAngle = currentData.swingStartAngle;
                _activeEndAngle = currentData.swingEndAngle;
            }
        }

        /// <summary>
        /// Pure deterministic interpolation helper computing Z rotation angle across a swing (0..1).
        /// </summary>
        public static float EvaluateSwingAngle(float startAngle, float endAngle, float normalizedProgress)
        {
            float t = Mathf.Clamp01(normalizedProgress);
            // Fast explosive acceleration into smooth follow-through easing (EaseOutBack feel)
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            return Mathf.Lerp(startAngle, endAngle, eased);
        }

        private void HandleAttackSwingStarted(int comboStep, Vector2 facing2D)
        {
            TriggerWeaponSwing(comboStep);
        }

        private void UpdateSwingTimer()
        {
            if (!_isSwinging) return;

            _swingElapsed += Time.deltaTime;
            if (_swingElapsed >= _activeSwingDuration)
            {
                _isSwinging = false;
                _swingElapsed = 0f;
            }
        }

        /// <summary>
        /// Pure deterministic mapper converting Animator normalizedTime [0..1] into a clamped discrete frame index [0..frameCount-1].
        /// </summary>
        public static int ResolveFrameIndex(float normalizedTime, int frameCount)
        {
            if (frameCount <= 1) return 0;
            float clamped = Mathf.Clamp01(normalizedTime);
            return Mathf.Clamp(Mathf.FloorToInt(clamped * frameCount), 0, frameCount - 1);
        }

        /// <summary>
        /// Pure deterministic frame-by-frame pose evaluator with automatic Left-side horizontal & angular mirroring.
        /// </summary>
        public static HandFramePose EvaluateFramePose(HandFramePose[] table, float normalizedTime, bool mirrorHorizontal)
        {
            if (table == null || table.Length == 0)
            {
                return new HandFramePose(0f, 0f, 0f, 2);
            }

            int idx = ResolveFrameIndex(normalizedTime, table.Length);
            HandFramePose raw = table[idx];
            if (!mirrorHorizontal) return raw;

            return new HandFramePose(-raw.localPosition.x, raw.localPosition.y, -raw.localZAngle, raw.sortingOffset);
        }

        /// <summary>
        /// Pure deterministic SpriteRenderer.flipX resolver eliminating Unity 2D BlendTree boolean blending bugs.
        /// Native 8-way states (Idle_Blend, Move_Blend, Attack01/02/03_Blend) NEVER flip;
        /// only 3-view action states (OneHandSlash, OverheadSwing, EatHeal, TakeHit, Death) flip when facing Left.
        /// </summary>
        public static bool ShouldFlipSpriteForState(int stateShortNameHash, FacingDirection2D facingDir)
        {
            if (facingDir != FacingDirection2D.Left) return false;
            if (stateShortNameHash == StateIdleHash ||
                stateShortNameHash == StateMoveHash ||
                stateShortNameHash == StateAttack01Hash ||
                stateShortNameHash == StateAttack02Hash ||
                stateShortNameHash == StateAttack03Hash)
            {
                return false;
            }

            return stateShortNameHash == StateOneHandSlashHash
                || stateShortNameHash == StateOverheadSwingHash
                || stateShortNameHash == StateEatHealHash
                || stateShortNameHash == StateTakeHitHash
                || stateShortNameHash == StateDeathHash;
        }

        /// <summary>
        /// Dynamically positions the Modular Hand Socket for all 4 character facing views (Front, Back, Left, Right).
        /// Deterministically drives SpriteRenderer.flipX for mirrored Left action states, snaps frame-by-frame to exact
        /// animated fist coordinates during OneHandSlash_Blend & OverheadSwing_Blend, and hides socket during Death & EatHeal.
        /// </summary>
        public void UpdateSortingAndFlipping()
        {
            if (_playerLocomotion == null || _playerSpriteRenderer == null || beltSocket == null) return;

            int activeStateHash = 0;
            bool isActionStateSlash = false;
            bool isActionStateOverhead = false;
            bool isHiddenAnimState = false;
            float animNormalizedTime = 0f;

            if (_animator != null && _animator.isActiveAndEnabled && _animator.runtimeAnimatorController != null)
            {
                AnimatorStateInfo st = _animator.GetCurrentAnimatorStateInfo(0);
                activeStateHash = st.shortNameHash;
                animNormalizedTime = st.normalizedTime;

                if (activeStateHash == StateDeathHash || activeStateHash == StateEatHealHash)
                {
                    isHiddenAnimState = true;
                }
                else if (activeStateHash == StateOneHandSlashHash)
                {
                    isActionStateSlash = true;
                }
                else if (activeStateHash == StateOverheadSwingHash)
                {
                    isActionStateOverhead = true;
                }
            }

            Vector2 facing = _playerLocomotion.LastFacingDirection;
            FacingDirection2D facingDir = ResolveFacingDirection(facing);

            // 0. Deterministic flipX override in LateUpdate (runs AFTER Animator so BlendTree can never block Left flip!)
            bool desiredFlipX = ShouldFlipSpriteForState(activeStateHash, facingDir);
            if (_playerSpriteRenderer.flipX != desiredFlipX)
            {
                _playerSpriteRenderer.flipX = desiredFlipX;
            }

            // Hide Modular Hand Socket cleanly while Quene is Dead or Eating/Healing berries
            bool shouldShowSocket = (_healthSystem == null || !_healthSystem.IsDead) && !isHiddenAnimState;
            if (beltSocket.gameObject.activeSelf != shouldShowSocket)
            {
                beltSocket.gameObject.SetActive(shouldShowSocket);
            }
            if (!shouldShowSocket) return;

            bool isFacingLeft = facingDir == FacingDirection2D.Left;
            bool isFacingBack = facingDir == FacingDirection2D.Back;
            bool isSideProfile = facingDir == FacingDirection2D.Left || facingDir == FacingDirection2D.Right;
            float dirSign = isFacingLeft ? -1f : 1f;

            // DynamicBillboard faces away from camera along +Z (LookRotation(camForward)),
            // so negative local Z is closer to the camera (in front of Quene), positive local Z is behind Quene.
            float localZ = isFacingBack ? Mathf.Abs(depthLayerZOffset) : -Mathf.Abs(depthLayerZOffset);

            // A. Frame-by-Frame Precision Socket Sync for OneHandSlash (Sword) & OverheadSwing (Axe/Pickaxe)
            if (isActionStateSlash || isActionStateOverhead)
            {
                HandFramePose[] activeTable = isActionStateSlash
                    ? (facingDir == FacingDirection2D.Back ? slashBackFrames : (isSideProfile ? slashSideFrames : slashFrontFrames))
                    : (facingDir == FacingDirection2D.Back ? overheadBackFrames : (isSideProfile ? overheadSideFrames : overheadFrontFrames));

                bool mirrorSide = isFacingLeft;
                HandFramePose pose = EvaluateFramePose(activeTable, animNormalizedTime, mirrorSide);
                float frameScaleSign = mirrorSide ? -1f : 1f;
                int frameIdx = ResolveFrameIndex(animNormalizedTime, activeTable != null ? activeTable.Length : 6);
                // Subtle scale impact punch on active hit frames (F3 & F4)
                float hitPunch = (frameIdx == 3 || frameIdx == 4) ? swingScalePunch : 1f;

                if (_itemSpriteRenderer != null)
                {
                    _itemSpriteRenderer.sortingOrder = _playerSpriteRenderer.sortingOrder + pose.sortingOffset;
                }

                float poseZ = pose.sortingOffset < 0 ? Mathf.Abs(depthLayerZOffset) : -Mathf.Abs(depthLayerZOffset);
                beltSocket.localPosition = new Vector3(pose.localPosition.x, pose.localPosition.y, poseZ);
                beltSocket.localRotation = Quaternion.Euler(0f, 0f, pose.localZAngle);
                beltSocket.localScale = new Vector3(
                    Mathf.Abs(initialSocketScale.x) * frameScaleSign * hitPunch,
                    Mathf.Abs(initialSocketScale.y) * hitPunch,
                    Mathf.Abs(initialSocketScale.z)
                );
                return;
            }

            // B. Standard 4-Way Idle / Walk / Run Resting Pose (plus fallback procedural swing for non-baked tools)
            if (_itemSpriteRenderer != null)
            {
                _itemSpriteRenderer.sortingOrder = isFacingBack
                    ? _playerSpriteRenderer.sortingOrder - 1
                    : _playerSpriteRenderer.sortingOrder + 2;
            }

            float zAngle = isFacingBack ? idleTiltAngle * 0.6f : idleTiltAngle;
            float reachX = 0f;
            float reachY = 0f;
            float scaleMult = 1f;

            if (_isSwinging && _activeSwingDuration > 0f)
            {
                float progress = Mathf.Clamp01(_swingElapsed / _activeSwingDuration);
                zAngle = EvaluateSwingAngle(_activeStartAngle, _activeEndAngle, progress);
                float punchCurve = Mathf.Sin(progress * Mathf.PI);
                reachX = punchCurve * swingForwardReach;
                reachY = punchCurve * (isFacingBack ? 0.25f : 0.10f);
                scaleMult = Mathf.Lerp(1f, swingScalePunch, punchCurve);
            }

            Vector2 baseAnchor = facingDir switch
            {
                FacingDirection2D.Back => handOffsetBack,
                FacingDirection2D.Left => handOffsetSide,
                FacingDirection2D.Right => handOffsetSide,
                _ => handOffsetRight
            };

            float anchoredX = (baseAnchor.x + (isSideProfile ? reachX : reachX * 0.55f)) * dirSign;
            float anchoredY = baseAnchor.y + reachY;

            beltSocket.localPosition = new Vector3(anchoredX, anchoredY, localZ);
            beltSocket.localRotation = Quaternion.Euler(0f, 0f, zAngle * dirSign);
            beltSocket.localScale = new Vector3(
                Mathf.Abs(initialSocketScale.x) * dirSign * scaleMult,
                Mathf.Abs(initialSocketScale.y) * scaleMult,
                Mathf.Abs(initialSocketScale.z)
            );
        }

        /// <summary>
        /// Applies pixel-calibrated 6-frame Hand Socket pose tables and grounded resting hand offsets
        /// matched to the standardized -2.32m feet baseline (PPU=44 for 260px strips, PPU=112 for 724px strips).
        /// </summary>
        private void ApplyCalibratedDefaultPoses()
        {
            // Resting 4-way hand anchors aligned to lifted -2.32m feet baseline
            handOffsetRight = new Vector2(0.68f, -0.36f);
            handOffsetSide  = new Vector2(0.36f, -0.38f);
            handOffsetBack  = new Vector2(0.58f, -0.32f);

            slashFrontFrames = new HandFramePose[]
            {
                new HandFramePose(-0.82f, -0.59f,  145f,  2),
                new HandFramePose(-0.66f, -0.01f,  100f,  2),
                new HandFramePose(-1.04f,  0.27f,   72f,  2),
                new HandFramePose( 0.28f,  0.07f,  -38f,  2),
                new HandFramePose( 0.64f,  0.07f,  -68f,  2),
                new HandFramePose(-0.82f, -0.59f,  140f,  2)
            };
            slashSideFrames = new HandFramePose[]
            {
                new HandFramePose( 0.20f, -0.49f,  -20f,  2),
                new HandFramePose( 0.02f, -0.05f,   32f,  2),
                new HandFramePose(-0.42f,  0.15f,   95f,  2),
                new HandFramePose( 0.70f,  0.05f,  -42f,  2),
                new HandFramePose( 0.66f, -0.47f,  -92f,  2),
                new HandFramePose( 0.20f, -0.49f,  -20f,  2)
            };
            slashBackFrames = new HandFramePose[]
            {
                new HandFramePose( 0.74f, -0.69f,  -30f, -1),
                new HandFramePose( 0.68f, -0.03f,   18f, -1),
                new HandFramePose( 0.88f,  0.31f,   42f, -1),
                new HandFramePose(-0.68f,  0.01f,  135f, -1),
                new HandFramePose( 0.74f, -0.59f,  -85f, -1),
                new HandFramePose( 0.74f, -0.69f,  -30f, -1)
            };
            overheadFrontFrames = new HandFramePose[]
            {
                new HandFramePose(-0.74f,  0.00f,   30f,  2),
                new HandFramePose( 0.00f,  0.06f,   45f,  2),
                new HandFramePose( 0.00f,  1.92f,   48f,  2),
                new HandFramePose( 0.00f, -0.62f, -128f,  2),
                new HandFramePose( 0.00f, -0.91f, -132f,  2),
                new HandFramePose(-0.74f,  0.00f,   25f,  2)
            };
            overheadSideFrames = new HandFramePose[]
            {
                new HandFramePose( 0.15f, -0.31f,  -15f,  2),
                new HandFramePose( 0.40f,  0.02f,   22f,  2),
                new HandFramePose( 0.31f,  1.79f,   68f,  2),
                new HandFramePose( 0.71f,  0.43f,  -45f,  2),
                new HandFramePose( 0.56f, -0.67f, -108f,  2),
                new HandFramePose( 0.15f, -0.31f,  -15f,  2)
            };
            overheadBackFrames = new HandFramePose[]
            {
                new HandFramePose( 0.67f, -0.15f,  -15f, -1),
                new HandFramePose( 0.00f,  0.22f,   40f, -1),
                new HandFramePose( 0.00f,  1.90f,   48f, -1),
                new HandFramePose( 0.00f, -0.42f, -118f, -1),
                new HandFramePose( 0.00f, -0.76f, -130f, -1),
                new HandFramePose( 0.67f, -0.15f,  -15f, -1)
            };
        }

        private void SyncToolWithHarvestSystem(EquipmentType eqType)
        {
            if (_harvestInteraction == null) return;

            switch (eqType)
            {
                case EquipmentType.Axe:
                    _harvestInteraction.SetEquippedTool(HarvestToolType.Axe);
                    break;
                case EquipmentType.Pickaxe:
                    _harvestInteraction.SetEquippedTool(HarvestToolType.Pickaxe);
                    break;
                default:
                    _harvestInteraction.SetEquippedTool(HarvestToolType.None);
                    break;
            }
        }
    }
}
