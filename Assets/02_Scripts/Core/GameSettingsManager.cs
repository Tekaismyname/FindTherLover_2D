using System;
using UnityEngine;
using UnityEngine.InputSystem;
using FindTheLover.CameraSystem;

namespace FindTheLover.Core
{
    /// <summary>
    /// Logic & Persistence Layer: Unified PlayerPrefs settings service powering the Main Menu & Pause Settings modal.
    /// Manages Audio levels (Master/BGM/SFX), Mouse Sensitivity & Invert Y, rebindable Interact/Craft hotkeys,
    /// and Display options (Fullscreen & VSync). 100% Standalone Windows (.exe) compatible.
    /// </summary>
    public static class GameSettingsManager
    {
        private const string PrefMasterVol = "FTL_MasterVol";
        private const string PrefBgmVol = "FTL_BgmVol";
        private const string PrefSfxVol = "FTL_SfxVol";
        private const string PrefMouseSens = "FTL_MouseSens";
        private const string PrefInvertY = "FTL_InvertY";
        private const string PrefInteractKeyIdx = "FTL_InteractKey_v2";
        private const string PrefCraftKeyIdx = "FTL_CraftKey_v2";
        private const string PrefFullscreen = "FTL_Fullscreen";
        private const string PrefVSync = "FTL_VSync";

        public const float DefaultMasterVolume = 0.85f;
        public const float DefaultBgmVolume = 0.70f;
        public const float DefaultSfxVolume = 0.90f;
        public const float DefaultMouseSensitivity = 0.15f;

        private static bool _initialized;

        public static float MasterVolume { get; private set; } = DefaultMasterVolume;
        public static float BgmVolume { get; private set; } = DefaultBgmVolume;
        public static float SfxVolume { get; private set; } = DefaultSfxVolume;
        public static float MouseSensitivity { get; private set; } = DefaultMouseSensitivity;
        public static bool InvertY { get; private set; } = false;
        /// <summary>0 = Key F (Default), 1 = Key E.</summary>
        public static int InteractKeyIndex { get; private set; } = 0;
        /// <summary>0 = Key E (Minecraft/Valheim Inventory & Craft Default), 1 = Key C, 2 = Key Tab.</summary>
        public static int CraftKeyIndex { get; private set; } = 0;
        public static bool Fullscreen { get; private set; } = true;
        public static bool VSyncEnabled { get; private set; } = true;

        /// <summary>Broadcast whenever any audio, control, or display setting changes.</summary>
        public static event Action OnSettingsChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;
            LoadFromPrefs();
            ApplyToRuntimeSystems();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _initialized = false;
            OnSettingsChanged = null;
        }

        public static void LoadFromPrefs()
        {
            MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefMasterVol, DefaultMasterVolume));
            BgmVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefBgmVol, DefaultBgmVolume));
            SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefSfxVol, DefaultSfxVolume));
            MouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(PrefMouseSens, DefaultMouseSensitivity), 0.04f, 0.50f);
            InvertY = PlayerPrefs.GetInt(PrefInvertY, 0) == 1;
            InteractKeyIndex = Mathf.Clamp(PlayerPrefs.GetInt(PrefInteractKeyIdx, 0), 0, 1);
            CraftKeyIndex = Mathf.Clamp(PlayerPrefs.GetInt(PrefCraftKeyIdx, 0), 0, 2);
            Fullscreen = PlayerPrefs.GetInt(PrefFullscreen, 1) == 1;
            VSyncEnabled = PlayerPrefs.GetInt(PrefVSync, 1) == 1;
        }

        public static void SaveToPrefs()
        {
            PlayerPrefs.SetFloat(PrefMasterVol, MasterVolume);
            PlayerPrefs.SetFloat(PrefBgmVol, BgmVolume);
            PlayerPrefs.SetFloat(PrefSfxVol, SfxVolume);
            PlayerPrefs.SetFloat(PrefMouseSens, MouseSensitivity);
            PlayerPrefs.SetInt(PrefInvertY, InvertY ? 1 : 0);
            PlayerPrefs.SetInt(PrefInteractKeyIdx, InteractKeyIndex);
            PlayerPrefs.SetInt(PrefCraftKeyIdx, CraftKeyIndex);
            PlayerPrefs.SetInt(PrefFullscreen, Fullscreen ? 1 : 0);
            PlayerPrefs.SetInt(PrefVSync, VSyncEnabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void SetMasterVolume(float value)
        {
            EnsureInitialized();
            MasterVolume = Mathf.Clamp01(value);
            AudioListener.volume = MasterVolume;
            SaveToPrefs();
            OnSettingsChanged?.Invoke();
        }

        public static void SetBgmVolume(float value)
        {
            EnsureInitialized();
            BgmVolume = Mathf.Clamp01(value);
            SaveToPrefs();
            OnSettingsChanged?.Invoke();
        }

        public static void SetSfxVolume(float value)
        {
            EnsureInitialized();
            SfxVolume = Mathf.Clamp01(value);
            SaveToPrefs();
            OnSettingsChanged?.Invoke();
        }

        public static void SetMouseSensitivity(float value)
        {
            EnsureInitialized();
            MouseSensitivity = Mathf.Clamp(value, 0.04f, 0.50f);
            ApplyCameraSettingsLive();
            SaveToPrefs();
            OnSettingsChanged?.Invoke();
        }

        public static void SetInvertY(bool invert)
        {
            EnsureInitialized();
            InvertY = invert;
            ApplyCameraSettingsLive();
            SaveToPrefs();
            OnSettingsChanged?.Invoke();
        }

        public static void SetInteractKeyIndex(int index)
        {
            EnsureInitialized();
            InteractKeyIndex = Mathf.Clamp(index, 0, 1);
            SaveToPrefs();
            OnSettingsChanged?.Invoke();
        }

        public static void SetCraftKeyIndex(int index)
        {
            EnsureInitialized();
            CraftKeyIndex = ((index % 3) + 3) % 3;
            SaveToPrefs();
            OnSettingsChanged?.Invoke();
        }

        public static void SetFullscreen(bool fullscreen)
        {
            EnsureInitialized();
            Fullscreen = fullscreen;
            if (!Application.isEditor)
            {
                Screen.fullScreen = Fullscreen;
            }
            SaveToPrefs();
            OnSettingsChanged?.Invoke();
        }

        public static void SetVSync(bool enabled)
        {
            EnsureInitialized();
            VSyncEnabled = enabled;
            QualitySettings.vSyncCount = VSyncEnabled ? 1 : 0;
            SaveToPrefs();
            OnSettingsChanged?.Invoke();
        }

        public static void ResetToDefaults()
        {
            _initialized = true;
            MasterVolume = DefaultMasterVolume;
            BgmVolume = DefaultBgmVolume;
            SfxVolume = DefaultSfxVolume;
            MouseSensitivity = DefaultMouseSensitivity;
            InvertY = false;
            InteractKeyIndex = 0;
            CraftKeyIndex = 0;
            Fullscreen = true;
            VSyncEnabled = true;

            SaveToPrefs();
            ApplyToRuntimeSystems();
            OnSettingsChanged?.Invoke();
        }

        public static void ApplyToRuntimeSystems()
        {
            AudioListener.volume = MasterVolume;
            QualitySettings.vSyncCount = VSyncEnabled ? 1 : 0;
            if (!Application.isEditor)
            {
                Screen.fullScreen = Fullscreen;
            }
            ApplyCameraSettingsLive();
        }

        public static void ApplyCameraSettingsLive()
        {
            CameraLookController cam = UnityEngine.Object.FindAnyObjectByType<CameraLookController>(FindObjectsInactive.Include);
            if (cam != null)
            {
                cam.ApplySensitivityOverride(MouseSensitivity, InvertY);
            }
        }

        public static string GetInteractKeyLabel() => InteractKeyIndex == 1 ? "E" : "F";
        public static string GetCraftKeyLabel()
        {
            if (CraftKeyIndex == 1) return "C";
            if (CraftKeyIndex == 2) return "TAB";
            return "E";
        }

        public static bool WasInteractPressedThisFrame()
        {
            if (Keyboard.current == null) return false;
            return InteractKeyIndex == 1
                ? Keyboard.current.eKey.wasPressedThisFrame
                : Keyboard.current.fKey.wasPressedThisFrame;
        }

        public static bool WasCraftPressedThisFrame()
        {
            if (Keyboard.current == null) return false;
            if (CraftKeyIndex == 1) return Keyboard.current.cKey.wasPressedThisFrame;
            if (CraftKeyIndex == 2) return Keyboard.current.tabKey.wasPressedThisFrame;
            return Keyboard.current.eKey.wasPressedThisFrame || Keyboard.current.cKey.wasPressedThisFrame;
        }
    }
}
