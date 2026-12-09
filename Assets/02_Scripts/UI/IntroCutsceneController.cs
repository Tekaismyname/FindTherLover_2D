using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using FindTheLover.CameraSystem;
using FindTheLover.Core;
using FindTheLover.UI.Data;

namespace FindTheLover.UI
{
    /// <summary>
    /// Logic & Presentation Layer: Executes the 3-Part English Opening Cutscene:
    /// Part 1: 4 Storyboard Panels (Ken Burns slow zoom + English Typewriter subtitles + [SPACE] Skip).
    /// Part 2: Spawns Quene cleanly on the Southern Intro Beach beside Shipwreck Debris & Ancient Rune Tablet.
    /// Part 3: Live 3D Cinematic Camera Glide (Letterbox bars) sweeping from ocean over Quene toward Campfire Sanctuary,
    ///         followed by Gameplay Handover & Chapter Title Banner.
    /// </summary>
    public class IntroCutsceneController : MonoBehaviour
    {
        public static IntroCutsceneController Instance { get; private set; }

        [Header("Data Blueprint")]
        [SerializeField] private IntroCutsceneDataSO _cutsceneData;

        [Header("Spawn Anchor")]
        [SerializeField] private Transform _introBeachSpawnPoint;

        [Header("Part 1: Storyboard UI References")]
        [SerializeField] private GameObject _storyboardRoot;
        [SerializeField] private Image _slideArtworkImage;
        [SerializeField] private TextMeshProUGUI _slideTitleText;
        [SerializeField] private TextMeshProUGUI _subtitleText;
        [SerializeField] private TextMeshProUGUI _slideCounterText;
        [SerializeField] private Button _skipButton;
        [SerializeField] private CanvasGroup _fadeOverlayGroup;

        [Header("Part 3: Cinematic Letterbox & Chapter Banner")]
        [SerializeField] private GameObject _letterboxRoot;
        [SerializeField] private GameObject _chapterBannerRoot;
        [SerializeField] private CanvasGroup _chapterBannerGroup;
        [SerializeField] private TextMeshProUGUI _chapterTitleText;
        [SerializeField] private TextMeshProUGUI _chapterObjectiveText;

        private bool _isPlaying;
        private bool _skipRequested;
        private bool _advanceSlideRequested;
        private Coroutine _activeRoutine;

        public bool IsPlaying => _isPlaying;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            if (!_isPlaying)
            {
                HideAllCutsceneVisuals();
            }
            if (_skipButton != null) _skipButton.onClick.AddListener(RequestSkipAll);
        }

        private void OnDestroy()
        {
            if (_skipButton != null) _skipButton.onClick.RemoveListener(RequestSkipAll);
            if (Instance == this) GameModalState.IsCutscenePlaying = false;
        }

        private void Update()
        {
            if (!_isPlaying || Keyboard.current == null) return;

            if (Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                RequestSkipAll();
            }
            else if (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame)
            {
                _advanceSlideRequested = true;
            }
        }

        /// <summary>
        /// Starts the complete 3-part opening sequence (Storyboard -> Beach Spawn -> 3D Camera Glide -> Gameplay).
        /// </summary>
        public void PlayIntroCutscene()
        {
            if (_activeRoutine != null) StopCoroutine(_activeRoutine);
            _skipRequested = false;
            _advanceSlideRequested = false;
            _isPlaying = true;
            GameModalState.IsCutscenePlaying = true;
            _activeRoutine = StartCoroutine(RunFullOpeningSequenceRoutine());
        }

        public void RequestSkipAll()
        {
            _skipRequested = true;
            _advanceSlideRequested = true;
        }

        /// <summary>
        /// Pure deterministic typewriter character count evaluator (for Unit Testing).
        /// </summary>
        public static int EvaluateTypewriterVisibleChars(int totalLength, float elapsedSeconds, float charsPerSecond)
        {
            if (totalLength <= 0 || elapsedSeconds <= 0f || charsPerSecond <= 0f) return 0;
            return Mathf.Clamp(Mathf.FloorToInt(elapsedSeconds * charsPerSecond), 0, totalLength);
        }

        /// <summary>
        /// Pure deterministic Ken Burns smooth zoom evaluator (for Unit Testing).
        /// </summary>
        public static float EvaluateKenBurnsScale(float normalizedTime, float maxScale)
        {
            float t = Mathf.Clamp01(normalizedTime);
            return Mathf.Lerp(1.0f, Mathf.Max(1.0f, maxScale), Mathf.SmoothStep(0f, 1f, t));
        }

        private IEnumerator RunFullOpeningSequenceRoutine()
        {
            MainMenuModalUI.SetGameplayControlsEnabled(false);
            MainMenuModalUI.SetGameplayHudVisible(false);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // Place Quene onto the Southern Intro Beach immediately so 3D world is staged behind the Storyboard
            Vector3 beachPos = PositionQueneOnIntroBeach();

            // --- PART 1: 4 STORYBOARD PANELS (ENGLISH + KEN BURNS + TYPEWRITER) ---
            if (_cutsceneData != null && _cutsceneData.slides != null && _cutsceneData.slides.Count > 0 && _storyboardRoot != null)
            {
                _storyboardRoot.SetActive(true);
                int totalSlides = _cutsceneData.slides.Count;

                for (int i = 0; i < totalSlides && !_skipRequested; i++)
                {
                    CutsceneSlideData slide = _cutsceneData.slides[i];
                    _advanceSlideRequested = false;

                    if (_slideArtworkImage != null)
                    {
                        _slideArtworkImage.sprite = slide.artwork;
                        _slideArtworkImage.color = slide.artwork != null ? Color.white : new Color(0.08f, 0.10f, 0.16f, 1f);
                        _slideArtworkImage.rectTransform.localScale = Vector3.one;
                    }
                    if (_slideTitleText != null) _slideTitleText.text = slide.slideTitle;
                    if (_slideCounterText != null) _slideCounterText.text = $"CHAPTER PROLOGUE  ({i + 1} / {totalSlides})   |   [SPACE] NEXT   •   [ESC] SKIP";

                    yield return StartCoroutine(FadeOverlay(1f, 0f, 0.35f));

                    float duration = Mathf.Max(2.5f, slide.durationSeconds);
                    float elapsed = 0f;
                    string fullSub = slide.subtitleText ?? string.Empty;

                    while (elapsed < duration && !_skipRequested && !_advanceSlideRequested)
                    {
                        elapsed += Time.unscaledDeltaTime;
                        float normT = Mathf.Clamp01(elapsed / duration);

                        // Ken Burns subtle zoom
                        if (_slideArtworkImage != null)
                        {
                            float scale = EvaluateKenBurnsScale(normT, _cutsceneData.kenBurnsMaxScale);
                            _slideArtworkImage.rectTransform.localScale = Vector3.one * scale;
                        }

                        // Typewriter subtitle reveal
                        if (_subtitleText != null)
                        {
                            int chars = EvaluateTypewriterVisibleChars(fullSub.Length, elapsed, _cutsceneData.typewriterCharsPerSecond);
                            _subtitleText.text = fullSub.Substring(0, chars);
                        }

                        yield return null;
                    }

                    // Show complete subtitle briefly if user tapped space mid-typing
                    if (_subtitleText != null) _subtitleText.text = fullSub;
                    if (!_skipRequested)
                    {
                        yield return StartCoroutine(FadeOverlay(0f, 1f, 0.30f));
                    }
                }

                _storyboardRoot.SetActive(false);
            }

            // --- PART 2 & 3: LIVE 3D BEACH AWAKENING CAMERA GLIDE (WITH LETTERBOX BARS) ---
            if (!_skipRequested && Camera.main != null && _cutsceneData != null)
            {
                if (_letterboxRoot != null) _letterboxRoot.SetActive(true);
                yield return StartCoroutine(FadeOverlay(1f, 0f, 0.45f));

                Transform cam = Camera.main.transform;
                Vector3 startCamPos = beachPos + _cutsceneData.cameraStartOffset;
                // End pose matches CameraLookController's Fixed HD-2D Diorama angle (Pitch 28 deg, Distance 21.5m, looking North)
                float endPitch = CameraLookController.IsFixedDioramaActive ? 28f : 15f;
                float endDist = CameraLookController.IsFixedDioramaActive ? 21.5f : 10.5f;
                Quaternion endRot = Quaternion.Euler(endPitch, 0f, 0f);
                Vector3 endPivot = beachPos + new Vector3(0f, 1.35f, 0f);
                Vector3 endCamPos = endPivot + endRot * new Vector3(0f, 0f, -endDist);

                // First look at Quene & Shipwreck, then sweep gently north along the S-curve trail toward Campfire Sanctuary
                Vector3 focusStart = beachPos + new Vector3(0f, 1.4f, 0f);
                Vector3 focusMid = beachPos + new Vector3(0f, 2.2f, 18f);

                float glideDur = Mathf.Max(1.5f, _cutsceneData.cameraGlideDuration);
                float tElapsed = 0f;
                _advanceSlideRequested = false;

                while (tElapsed < glideDur && !_skipRequested && !_advanceSlideRequested)
                {
                    tElapsed += Time.unscaledDeltaTime;
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(tElapsed / glideDur));

                    cam.position = Vector3.Lerp(startCamPos, endCamPos, t);

                    // Blend look target from Quene -> northern trail -> final gameplay forward pitch
                    Vector3 lookPt = Vector3.Lerp(focusStart, focusMid, Mathf.Sin(t * Mathf.PI * 0.65f));
                    Quaternion glideLook = Quaternion.LookRotation((lookPt - cam.position).normalized);
                    cam.rotation = Quaternion.Slerp(glideLook, endRot, Mathf.SmoothStep(0.45f, 1f, t));
                    yield return null;
                }

                cam.position = endCamPos;
                cam.rotation = endRot;
            }
            else if (Camera.main != null)
            {
                // Immediate clean gameplay camera snap when skipped
                float endPitch = CameraLookController.IsFixedDioramaActive ? 28f : 15f;
                float endDist = CameraLookController.IsFixedDioramaActive ? 21.5f : 10.5f;
                Quaternion endRot = Quaternion.Euler(endPitch, 0f, 0f);
                Vector3 endPivot = beachPos + new Vector3(0f, 1.35f, 0f);
                Camera.main.transform.position = endPivot + endRot * new Vector3(0f, 0f, -endDist);
                Camera.main.transform.rotation = endRot;
            }

            // --- GAMEPLAY HANDOVER ---
            if (_letterboxRoot != null) _letterboxRoot.SetActive(false);
            if (_fadeOverlayGroup != null) _fadeOverlayGroup.alpha = 0f;

            _isPlaying = false;
            GameModalState.IsCutscenePlaying = false;
            MainMenuModalUI.SetGameplayHudVisible(true);
            MainMenuModalUI.SetGameplayControlsEnabled(true);
            bool freeCursor = CameraLookController.IsFixedDioramaActive;
            Cursor.lockState = freeCursor ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = freeCursor;

            if (GameDataManager.Instance != null && GameDataManager.Instance.CurrentData != null)
            {
                GameDataManager.Instance.CurrentData.world.hasCompletedIntroCutscene = true;
            }

            // Display romantic Chapter Title Banner cleanly over live gameplay
            if (_cutsceneData != null && _chapterBannerRoot != null)
            {
                StartCoroutine(ShowChapterBannerRoutine());
            }
        }

        private Vector3 PositionQueneOnIntroBeach()
        {
            Vector3 targetPos = _introBeachSpawnPoint != null
                ? _introBeachSpawnPoint.position
                : (_cutsceneData != null ? _cutsceneData.beachSpawnPosition : new Vector3(0f, 6.4f, -90f));

            // Sample the exact Terrain covering targetPos XZ (multi-island safe: never rely on single Terrain.activeTerrain!)
            Terrain owner = FindTerrainCovering(targetPos);
            if (owner != null)
            {
                float groundY = owner.SampleHeight(targetPos) + owner.transform.position.y;
                // Align with Quene's standardized -2.32m sprite feet baseline so sneakers rest cleanly on the beach
                targetPos.y = groundY + 2.38f;
            }

            GameObject quene = GameObject.Find("Quene_Player") ?? GameObject.FindGameObjectWithTag("Player");
            if (quene != null)
            {
                CharacterController cc = quene.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                quene.transform.position = targetPos;
                if (cc != null) cc.enabled = true;
            }

            return targetPos;
        }

        private IEnumerator ShowChapterBannerRoutine()
        {
            _chapterBannerRoot.SetActive(true);
            if (_chapterTitleText != null) _chapterTitleText.text = _cutsceneData.chapterTitle;
            if (_chapterObjectiveText != null) _chapterObjectiveText.text = _cutsceneData.initialObjective;

            if (_chapterBannerGroup != null)
            {
                yield return StartCoroutine(FadeCanvasGroup(_chapterBannerGroup, 0f, 1f, 0.5f));
                yield return new WaitForSecondsRealtime(_cutsceneData.bannerDisplayDuration);
                yield return StartCoroutine(FadeCanvasGroup(_chapterBannerGroup, 1f, 0f, 0.75f));
            }
            else
            {
                yield return new WaitForSecondsRealtime(_cutsceneData.bannerDisplayDuration);
            }

            _chapterBannerRoot.SetActive(false);
        }

        private IEnumerator FadeOverlay(float from, float to, float duration)
        {
            if (_fadeOverlayGroup == null) yield break;
            yield return StartCoroutine(FadeCanvasGroup(_fadeOverlayGroup, from, to, duration));
        }

        private static IEnumerator FadeCanvasGroup(CanvasGroup group, float from, float to, float duration)
        {
            if (group == null) yield break;
            float elapsed = 0f;
            group.alpha = from;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration)));
                yield return null;
            }
            group.alpha = to;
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

        private void HideAllCutsceneVisuals()
        {
            if (_storyboardRoot != null) _storyboardRoot.SetActive(false);
            if (_letterboxRoot != null) _letterboxRoot.SetActive(false);
            if (_chapterBannerRoot != null) _chapterBannerRoot.SetActive(false);
            if (_fadeOverlayGroup != null) _fadeOverlayGroup.alpha = 0f;
        }
    }
}
