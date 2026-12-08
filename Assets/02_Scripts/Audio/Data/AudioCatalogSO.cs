using System;
using System.Collections.Generic;
using UnityEngine;

namespace FindTheLover.Audio.Data
{
    /// <summary>
    /// Strongly-typed identifiers for all 15 survival, combat, crafting, economy, and puzzle SFX clips.
    /// </summary>
    public enum SoundEffectId
    {
        SwordSwing = 0,
        HitImpact = 1,
        CritImpact = 2,
        WoodChop = 3,
        RockMine = 4,
        ToolBlocked = 5,
        PickupItem = 6,
        GoldCoin = 7,
        CraftAnvil = 8,
        WorkbenchBuild = 9,
        EatHeal = 10,
        PlayerHurt = 11,
        EnemyDefeat = 12,
        AugmentSelect = 13,
        SoulFlameGate = 14
    }

    /// <summary>
    /// Single sound-effect binding with per-clip gain and subtle pitch randomization for organic Game Feel.
    /// </summary>
    [Serializable]
    public struct SfxEntry
    {
        public SoundEffectId id;
        public AudioClip clip;
        [Range(0f, 1.5f)] public float volumeScale;
        [Range(0f, 0.25f)] public float pitchVariance;
    }

    /// <summary>
    /// Data Layer (ScriptableObject): Flyweight Audio Catalog mapping Day/Night BGM tracks and
    /// all 15 strongly-typed SFX clips. Loaded automatically from Resources/Audio_Master_Catalog
    /// in both Editor and Standalone Windows (.exe) builds.
    /// </summary>
    [CreateAssetMenu(fileName = "Audio_Master_Catalog", menuName = "Find The Lover/Audio/Audio Master Catalog")]
    public class AudioCatalogSO : ScriptableObject
    {
        [Header("Background Music (Seamless Loop & Crossfade)")]
        public AudioClip bgmDayIsland;
        public AudioClip bgmNightSurvival;
        [Range(0.2f, 6.0f)] public float bgmCrossfadeDuration = 2.5f;
        [Range(0f, 1f)] public float bgmBaseGain = 0.55f;

        [Header("Sound Effects (15 Core Clips)")]
        public List<SfxEntry> sfxEntries = new List<SfxEntry>();

        private Dictionary<SoundEffectId, SfxEntry> _lookup;

        /// <summary>
        /// Rebuilds the O(1) SFX dictionary lookup (call after dynamic test injection).
        /// </summary>
        public void RebuildLookup()
        {
            _lookup = new Dictionary<SoundEffectId, SfxEntry>();
            if (sfxEntries == null) return;
            for (int i = 0; i < sfxEntries.Count; i++)
            {
                _lookup[sfxEntries[i].id] = sfxEntries[i];
            }
        }

        public bool TryGetSfx(SoundEffectId id, out SfxEntry entry)
        {
            if (_lookup == null) RebuildLookup();
            return _lookup.TryGetValue(id, out entry) && entry.clip != null;
        }
    }
}
