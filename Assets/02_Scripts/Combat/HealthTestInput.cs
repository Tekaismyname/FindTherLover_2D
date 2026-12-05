using UnityEngine;
using UnityEngine.InputSystem;

namespace FindTheLover.Combat
{
    /// <summary>
    /// Debug testing utility to simulate damage and healing using non-conflicting function keys.
    /// Press F7 to take 20 damage, Press F8 to heal 20 health (Editor & Development Builds only).
    /// </summary>
    public class HealthTestInput : MonoBehaviour
    {
        private HealthSystem _healthSystem;

        private void Awake()
        {
            _healthSystem = GetComponent<HealthSystem>();
            if (_healthSystem == null)
            {
                _healthSystem = GetComponentInChildren<HealthSystem>();
            }
        }

        private void Update()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (_healthSystem == null || FindTheLover.UI.GameModalState.IsAnyModalBlockingGameplay) return;

            // Press F7: Simulate taking 20 damage (replaces K to eliminate collision with AugmentManager QA hotkey)
            if (Keyboard.current != null && Keyboard.current.f7Key.wasPressedThisFrame)
            {
                _healthSystem.TakeDamage(20f, transform.position, Vector3.back);
            }

            // Press F8: Simulate healing 20 health (Editor & Development Builds only)
            if (Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame)
            {
                _healthSystem.Heal(20f);
            }
#endif
        }
    }
}