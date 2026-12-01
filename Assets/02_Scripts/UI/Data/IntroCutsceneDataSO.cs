using System;
using System.Collections.Generic;
using UnityEngine;

namespace FindTheLover.UI.Data
{
    [Serializable]
    public struct CutsceneSlideData
    {
        [Tooltip("16:9 Storyboard artwork displayed during this beat.")]
        public Sprite artwork;

        [Tooltip("Short chapter header displayed above the subtitle (English).")]
        public string slideTitle;

        [Tooltip("English narrative subtitle typed out smoothly during this slide.")]
        [TextArea(2, 4)]
        public string subtitleText;

        [Tooltip("How long (seconds) this slide stays on screen before advancing.")]
        [Range(2f, 12f)] public float durationSeconds;
    }

    /// <summary>
    /// Data Layer (ScriptableObject): Blueprint configuring the 3-part English Opening Cutscene
    /// (4 Storyboard Panels with Ken Burns zoom + Live 3D Beach Camera Glide + Chapter Title Banner).
    /// Zero hardcoded narrative strings or timings in controller scripts.
    /// </summary>
    [CreateAssetMenu(fileName = "IntroCutscene_Data", menuName = "Find The Lover/UI/Intro Cutscene Data")]
    public class IntroCutsceneDataSO : ScriptableObject
    {
        [Header("Part 1: Storyboard Panels (16:9)")]
        public List<CutsceneSlideData> slides = new List<CutsceneSlideData>();

        [Tooltip("Characters revealed per second during typewriter subtitle playback.")]
        [Range(15f, 100f)] public float typewriterCharsPerSecond = 44f;

        [Tooltip("Smooth Ken Burns zoom scale reached by the end of each slide.")]
        [Range(1.0f, 1.25f)] public float kenBurnsMaxScale = 1.09f;

        [Header("Part 2 & 3: Live 3D Beach Spawn & Camera Glide")]
        [Tooltip("World position on the Southern Sandy Beach where Quene awakens on a New Survival run.")]
        public Vector3 beachSpawnPosition = new Vector3(0f, 6.4f, -90f);

        [Tooltip("Camera starting offset relative to the beach spawn point (looking from sea onto shipwreck & Quene).")]
        public Vector3 cameraStartOffset = new Vector3(-7.5f, 6.5f, -14.0f);

        [Tooltip("Duration (seconds) of the smooth 3D camera glide from the shoreline into gameplay follow camera.")]
        [Range(1.5f, 8.0f)] public float cameraGlideDuration = 3.8f;

        [Header("Gameplay Handover Chapter Banner (English)")]
        public string chapterTitle = "DAY 1 — THE FORGOTTEN SHORE";
        public string initialObjective = "Follow the northern dirt path to reach the Campfire Sanctuary before nightfall.";
        [Range(2f, 8f)] public float bannerDisplayDuration = 4.5f;
    }
}
