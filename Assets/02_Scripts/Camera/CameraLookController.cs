using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using FindTheLover.UI;

namespace FindTheLover.CameraSystem
{
    /// <summary>
    /// Logic & Presentation Layer: Fixed HD-2D Diorama Camera (Octopath-style elevated telephoto angle)
    /// with optional legacy horizontal-orbit fallback.
    /// Locks yaw & elevated downward pitch (~28 deg), pulls back with a narrow telephoto FOV (~30 deg),
    /// glides smoothly with SmoothDamp, and dynamically focuses URP Bokeh Depth-of-Field on Quene.
    /// </summary>
    public class CameraLookController : MonoBehaviour
    {
        public static bool IsFixedDioramaActive { get; private set; } = true;

        [Header("Fixed HD-2D Diorama Camera (Recommended)")]
        [Tooltip("When enabled, locks camera to a fixed elevated HD-2D diorama angle (no mouse orbit spin).")]
        [SerializeField] private bool lockFixedDioramaCamera = true;
        [Tooltip("Fixed horizontal yaw angle in degrees (0 = facing North across the island).")]
        [SerializeField] private float fixedYawAngle = 0f;
        [Tooltip("Elevated downward diorama pitch angle in degrees (26-32 gives rich 2.5D depth).")]
        [SerializeField] private float dioramaPitchAngle = 28f;
        [Tooltip("Camera distance from Quene's pivot (paired with narrow telephoto FOV for HD-2D framing).")]
        [SerializeField] private float dioramaDistance = 21.5f;
        [Tooltip("Telephoto vertical Field of View in degrees (28-34 frames Quene cleanly with lush foreground trees).")]
        [SerializeField] private float dioramaFieldOfView = 30f;
        [Tooltip("World-space pivot offset on Quene (chest/head height).")]
        [SerializeField] private Vector3 dioramaTargetOffset = new Vector3(0f, 1.35f, 0f);
        [Tooltip("Smooth positional follow damping duration in seconds.")]
        [SerializeField] private float followSmoothTime = 0.12f;

        [Header("Mouse-Wheel Zoom (HD-2D Diorama)")]
        [Tooltip("Allows zooming closer/farther smoothly using the mouse scroll wheel.")]
        [SerializeField] private bool enableScrollZoom = true;
        [Tooltip("Closest allowed camera distance when zooming in.")]
        [SerializeField] private float minDioramaDistance = 13.5f;
        [Tooltip("Farthest allowed camera distance when zooming out.")]
        [SerializeField] private float maxDioramaDistance = 30.0f;
        [Tooltip("Zoom distance step per scroll notch.")]
        [SerializeField] private float scrollZoomStep = 2.2f;
        [Tooltip("Smooth zoom damping time in seconds.")]
        [SerializeField] private float zoomSmoothTime = 0.14f;

        [Header("HD-2D Tilt-Shift Depth of Field")]
        [Tooltip("Automatically syncs URP Bokeh DepthOfField focus distance to the live camera-to-player distance.")]
        [SerializeField] private bool syncDepthOfFieldFocus = true;

        [Header("Legacy Orbit Settings (Used only if lockFixedDioramaCamera is disabled)")]
        [SerializeField] private CameraSettingSO settings;
        [SerializeField] private Transform pitchTransform;
        [SerializeField] private Transform yawTransform;
        [SerializeField] private bool lockVerticalPitch = true;
        [SerializeField] private float fixedPitchAngle = 15f;
        [SerializeField] private Transform target;
        [SerializeField] private Vector3 targetOffset = new Vector3(0f, 1.2f, 0f);
        [SerializeField] private float distance = 10.5f;

        private ILookInputProvider _lookInputProvider;
        private Camera _cameraComponent;
        private DepthOfField _cachedDof;
        private float _yaw;
        private float _pitch;
        private float _targetPitch;
        private float _targetYaw;
        private float _yawVelocity;
        private float _pitchVelocity;
        private Vector3 _positionVelocity;
        private float _targetDioramaDistance;
        private float _currentDioramaDistance;
        private float _zoomVelocity;
        private bool _hasSnappedInitialPosition;

        public bool LockVerticalPitch => lockVerticalPitch || lockFixedDioramaCamera;
        public bool IsFixedDioramaMode => lockFixedDioramaCamera;
        public float CurrentYaw => _yaw;
        public float CurrentPitch => _pitch;
        public float DioramaDistance => dioramaDistance;
        public float DioramaPitchAngle => dioramaPitchAngle;
        public float DioramaFieldOfView => dioramaFieldOfView;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            IsFixedDioramaActive = true;
        }

        /// <summary>
        /// Applies runtime Mouse Sensitivity and Invert Y preferences from GameSettingsManager.
        /// </summary>
        public void ApplySensitivityOverride(float sensitivity, bool invertY)
        {
            if (settings == null) return;
            float clamped = Mathf.Clamp(sensitivity, 0.04f, 0.50f);
            settings.sensitivityX = clamped;
            settings.sensitivityY = clamped;
            settings.inverY = invertY;
        }

        /// <summary>
        /// Pure deterministic helper computing clamped target zoom distance from mouse scroll delta.
        /// Scroll up (+Y) zooms closer (decreases distance); scroll down (-Y) zooms farther (increases distance).
        /// </summary>
        public static float ComputeNextZoomDistance(
            float currentTargetDistance,
            float scrollDeltaY,
            float zoomStep,
            float minDist,
            float maxDist)
        {
            float safeMin = Mathf.Max(4f, minDist);
            float safeMax = Mathf.Max(safeMin, maxDist);
            if (Mathf.Abs(scrollDeltaY) < 0.01f)
            {
                return Mathf.Clamp(currentTargetDistance, safeMin, safeMax);
            }

            float dir = Mathf.Sign(scrollDeltaY);
            float next = currentTargetDistance - (dir * Mathf.Max(0.25f, zoomStep));
            return Mathf.Clamp(next, safeMin, safeMax);
        }

        /// <summary>
        /// Pure deterministic helper computing the fixed HD-2D diorama camera world position.
        /// </summary>
        public static Vector3 ComputeDioramaCameraPosition(
            Vector3 targetPos,
            Vector3 pivotOffset,
            float pitchDeg,
            float yawDeg,
            float camDistance)
        {
            Quaternion rot = Quaternion.Euler(pitchDeg, yawDeg, 0f);
            Vector3 pivot = targetPos + pivotOffset;
            return pivot + rot * new Vector3(0f, 0f, -Mathf.Max(2f, camDistance));
        }

        /// <summary>
        /// Pure deterministic helper that computes the next target (yaw, pitch) given look delta.
        /// Keeps pitch strictly locked when lockVertical is true.
        /// </summary>
        public static Vector2 ComputeTargetAngles(
            float currentTargetYaw,
            float currentTargetPitch,
            Vector2 lookDelta,
            float sensitivityX,
            float sensitivityY,
            bool invertY,
            float minPitch,
            float maxPitch,
            bool lockVertical,
            float lockedPitch)
        {
            float nextYaw = currentTargetYaw + lookDelta.x * sensitivityX;
            if (lockVertical)
            {
                return new Vector2(nextYaw, lockedPitch);
            }

            float pitchDelta = (invertY ? 1f : -1f) * lookDelta.y * sensitivityY;
            float nextPitch = Mathf.Clamp(currentTargetPitch + pitchDelta, minPitch, maxPitch);
            return new Vector2(nextYaw, nextPitch);
        }

        private void Awake()
        {
            _cameraComponent = GetComponent<Camera>();
            if (target == null)
            {
                var player = GameObject.Find("Quene_Player") ?? GameObject.FindGameObjectWithTag("Player");
                if (player != null) target = player.transform;
            }
            _lookInputProvider = GetComponent<ILookInputProvider>();
            if (pitchTransform == null) pitchTransform = transform;

            IsFixedDioramaActive = lockFixedDioramaCamera;

            if (lockFixedDioramaCamera)
            {
                _yaw = fixedYawAngle;
                _targetYaw = fixedYawAngle;
                _pitch = dioramaPitchAngle;
                _targetPitch = dioramaPitchAngle;
                _targetDioramaDistance = Mathf.Clamp(dioramaDistance, minDioramaDistance, maxDioramaDistance);
                _currentDioramaDistance = _targetDioramaDistance;
                ApplyDioramaLens();
            }
            else
            {
                _yaw = yawTransform != null ? yawTransform.eulerAngles.y : pitchTransform.eulerAngles.y;
                if (lockVerticalPitch)
                {
                    _pitch = fixedPitchAngle;
                    _targetPitch = fixedPitchAngle;
                }
                else
                {
                    _pitch = pitchTransform.localEulerAngles.x;
                    if (_pitch > 180f) _pitch -= 360f;
                    _targetPitch = _pitch;
                }
                _targetYaw = _yaw;
            }
        }

        private void Start()
        {
            FindTheLover.Core.GameSettingsManager.EnsureInitialized();
            ApplySensitivityOverride(
                FindTheLover.Core.GameSettingsManager.MouseSensitivity,
                FindTheLover.Core.GameSettingsManager.InvertY);

            if (lockFixedDioramaCamera)
            {
                ApplyDioramaLens();
                LocateDepthOfFieldVolume();
                if (target != null)
                {
                    SnapToDioramaTargetImmediately();
                }
            }
        }

        private void OnEnable()
        {
            IsFixedDioramaActive = lockFixedDioramaCamera;
            if (lockFixedDioramaCamera)
            {
                ApplyDioramaLens();
                _hasSnappedInitialPosition = false;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        /// <summary>
        /// Immediately snaps the camera to the HD-2D diorama framing around the current target.
        /// </summary>
        public void SnapToDioramaTargetImmediately()
        {
            if (target == null) return;
            if (_currentDioramaDistance <= 0.1f)
            {
                _targetDioramaDistance = Mathf.Clamp(dioramaDistance, minDioramaDistance, maxDioramaDistance);
                _currentDioramaDistance = _targetDioramaDistance;
            }
            Quaternion rot = Quaternion.Euler(dioramaPitchAngle, fixedYawAngle, 0f);
            transform.position = ComputeDioramaCameraPosition(target.position, dioramaTargetOffset, dioramaPitchAngle, fixedYawAngle, _currentDioramaDistance);
            transform.rotation = rot;
            _positionVelocity = Vector3.zero;
            _hasSnappedInitialPosition = true;
        }

        private void ApplyDioramaLens()
        {
            if (_cameraComponent != null)
            {
                _cameraComponent.fieldOfView = Mathf.Clamp(dioramaFieldOfView, 20f, 65f);
            }
        }

        private void LocateDepthOfFieldVolume()
        {
            if (!syncDepthOfFieldFocus) return;
            Volume[] volumes = FindObjectsByType<Volume>(FindObjectsInactive.Exclude);
            for (int i = 0; i < volumes.Length; i++)
            {
                if (volumes[i] != null && volumes[i].profile != null &&
                    volumes[i].profile.TryGet(out DepthOfField dof))
                {
                    _cachedDof = dof;
                    return;
                }
            }
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                var player = GameObject.Find("Quene_Player") ?? GameObject.FindGameObjectWithTag("Player");
                if (player != null) target = player.transform;
            }

            if (lockFixedDioramaCamera)
            {
                UpdateFixedDioramaCamera();
                return;
            }

            if (settings == null || _lookInputProvider == null) return;

            Vector2 delta = _lookInputProvider.GetLookDelta();
            Vector2 nextTargets = ComputeTargetAngles(
                _targetYaw,
                _targetPitch,
                delta,
                settings.sensitivityX,
                settings.sensitivityY,
                settings.inverY,
                settings.minPitch,
                settings.maxPitch,
                lockVerticalPitch,
                fixedPitchAngle);

            _targetYaw = nextTargets.x;
            _targetPitch = nextTargets.y;

            _yaw = Mathf.SmoothDampAngle(_yaw, _targetYaw, ref _yawVelocity, settings.smoothTime);
            _pitch = lockVerticalPitch
                ? fixedPitchAngle
                : Mathf.Clamp(Mathf.SmoothDamp(_pitch, _targetPitch, ref _pitchVelocity, settings.smoothTime), settings.minPitch, settings.maxPitch);

            Quaternion rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            if (target != null)
            {
                Vector3 pivotPosition = target.position + targetOffset;
                Vector3 desiredPosition = pivotPosition + rotation * new Vector3(0f, 0f, -distance);
                transform.position = desiredPosition;
                transform.rotation = rotation;
            }
            else
            {
                transform.rotation = rotation;
            }
        }

        private void UpdateFixedDioramaCamera()
        {
            _yaw = fixedYawAngle;
            _pitch = dioramaPitchAngle;
            Quaternion fixedRotation = Quaternion.Euler(_pitch, _yaw, 0f);
            transform.rotation = fixedRotation;

            if (_targetDioramaDistance <= 0.1f)
            {
                _targetDioramaDistance = Mathf.Clamp(dioramaDistance, minDioramaDistance, maxDioramaDistance);
                _currentDioramaDistance = _targetDioramaDistance;
            }

            // Smooth mouse-wheel zoom when not scrolling inside a UI modal or over HUD elements
            if (enableScrollZoom &&
                Mouse.current != null &&
                !GameModalState.IsAnyModalBlockingGameplay &&
                (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
            {
                float scrollY = Mouse.current.scroll.ReadValue().y;
                if (Mathf.Abs(scrollY) > 0.05f)
                {
                    _targetDioramaDistance = ComputeNextZoomDistance(
                        _targetDioramaDistance,
                        scrollY,
                        scrollZoomStep,
                        minDioramaDistance,
                        maxDioramaDistance);
                }
            }

            _currentDioramaDistance = Mathf.SmoothDamp(
                _currentDioramaDistance,
                _targetDioramaDistance,
                ref _zoomVelocity,
                Mathf.Max(0.02f, zoomSmoothTime));

            if (target == null) return;

            Vector3 desiredPosition = ComputeDioramaCameraPosition(
                target.position,
                dioramaTargetOffset,
                _pitch,
                _yaw,
                _currentDioramaDistance);

            if (!_hasSnappedInitialPosition || Vector3.SqrMagnitude(transform.position - desiredPosition) > 64f)
            {
                transform.position = desiredPosition;
                _positionVelocity = Vector3.zero;
                _hasSnappedInitialPosition = true;
            }
            else
            {
                transform.position = Vector3.SmoothDamp(
                    transform.position,
                    desiredPosition,
                    ref _positionVelocity,
                    Mathf.Max(0.01f, followSmoothTime));
            }

            if (syncDepthOfFieldFocus && _cachedDof != null && _cachedDof.active)
            {
                float liveDist = Vector3.Distance(transform.position, target.position + dioramaTargetOffset);
                _cachedDof.focusDistance.value = Mathf.Max(2f, liveDist);
            }
        }
    }
}
