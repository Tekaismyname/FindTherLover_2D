using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FindTheLover.UI
{
    /// <summary>
    /// Presentation Layer: Self-mounting contextual interaction prompt pill positioned cleanly above the Hotbar.
    /// Automatically displays "[E] LIGHT BRAZIER", "[E] CLAIM SOUL FLAME", "[E] BURN THORN GATE", etc.
    /// when the player stands near any puzzle object, and hides automatically during blocking modals.
    /// </summary>
    public class InteractPromptUI : MonoBehaviour
    {
        private static InteractPromptUI _instance;

        private struct PromptEntry
        {
            public string Message;
            public Color AccentColor;
        }

        private static readonly Dictionary<int, PromptEntry> ActivePrompts = new Dictionary<int, PromptEntry>();
        private static int _lastDisplayedHash;

        private GameObject _pillRoot;
        private Image _pillBorder;
        private TextMeshProUGUI _promptText;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ActivePrompts.Clear();
            _instance = null;
            _lastDisplayedHash = 0;
        }

        /// <summary>
        /// Registers or updates an on-screen contextual prompt for an interactable world object.
        /// </summary>
        public static void ShowPrompt(Object source, string message, Color accentColor)
        {
            if (source == null || string.IsNullOrEmpty(message)) return;
            EnsureInstance();
            ActivePrompts[source.GetInstanceID()] = new PromptEntry
            {
                Message = message,
                AccentColor = accentColor
            };
        }

        /// <summary>
        /// Clears the contextual prompt registered by a specific interactable world object.
        /// </summary>
        public static void HidePrompt(Object source)
        {
            if (source == null) return;
            ActivePrompts.Remove(source.GetInstanceID());
        }

        private static void EnsureInstance()
        {
            if (_instance != null || !Application.isPlaying) return;

            GameObject hudCanvas = GameObject.Find("HUD_Canvas");
            if (hudCanvas == null) return;

            GameObject host = new GameObject("InteractPrompt_Root", typeof(RectTransform));
            host.transform.SetParent(hudCanvas.transform, false);
            _instance = host.AddComponent<InteractPromptUI>();
            _instance.BuildVisualPill(host.transform);
        }

        private void BuildVisualPill(Transform parent)
        {
            RectTransform rootRect = parent.GetComponent<RectTransform>();
            rootRect.anchorMin = new Vector2(0.5f, 0f);
            rootRect.anchorMax = new Vector2(0.5f, 0f);
            rootRect.pivot = new Vector2(0.5f, 0f);
            rootRect.anchoredPosition = new Vector2(0f, 134f); // Cleanly sits above Hotbar (92px + 16px + 20px hint)
            rootRect.sizeDelta = new Vector2(380f, 40f);

            _pillRoot = parent.gameObject;
            _pillBorder = parent.gameObject.AddComponent<Image>();
            _pillBorder.color = new Color(1.0f, 0.82f, 0.30f, 0.95f);

            GameObject inner = new GameObject("InnerBg", typeof(RectTransform));
            inner.transform.SetParent(parent, false);
            RectTransform ir = inner.GetComponent<RectTransform>();
            ir.anchorMin = Vector2.zero;
            ir.anchorMax = Vector2.one;
            ir.offsetMin = new Vector2(2f, 2f);
            ir.offsetMax = new Vector2(-2f, -2f);
            Image bg = inner.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.10f, 0.16f, 0.92f);

            GameObject textObj = new GameObject("PromptText", typeof(RectTransform));
            textObj.transform.SetParent(inner.transform, false);
            RectTransform tr = textObj.GetComponent<RectTransform>();
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = new Vector2(10f, 0f);
            tr.offsetMax = new Vector2(-10f, 0f);

            _promptText = textObj.AddComponent<TextMeshProUGUI>();
            _promptText.alignment = TextAlignmentOptions.Center;
            _promptText.fontSize = 16f;
            _promptText.fontStyle = FontStyles.Bold;
            _promptText.color = Color.white;

            _pillRoot.SetActive(false);
        }

        private void LateUpdate()
        {
            if (_pillRoot == null) return;

            bool shouldShow = ActivePrompts.Count > 0 && !GameModalState.IsAnyModalBlockingGameplay;
            if (!shouldShow)
            {
                if (_pillRoot.activeSelf) _pillRoot.SetActive(false);
                _lastDisplayedHash = 0;
                return;
            }

            // Pick the active prompt cleanly with zero allocations
            PromptEntry chosen = default;
            foreach (var kv in ActivePrompts)
            {
                chosen = kv.Value;
                break;
            }

            if (!_pillRoot.activeSelf) _pillRoot.SetActive(true);

            int hash = chosen.Message != null ? chosen.Message.GetHashCode() : 0;
            if (hash != _lastDisplayedHash)
            {
                _lastDisplayedHash = hash;
                if (_promptText != null) _promptText.text = chosen.Message;
                if (_pillBorder != null) _pillBorder.color = chosen.AccentColor;
            }
        }
    }
}
