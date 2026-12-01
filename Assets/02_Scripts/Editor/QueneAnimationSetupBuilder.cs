using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace FindTheLover.EditorTools
{
    /// <summary>
    /// Slices all newly added Quene animation spritesheets (8-Way Walk, TakeHit, Death, OverheadSwing),
    /// auto-calibrates PPU to match Quene_idle_fw world height (6.47m), generates AnimationClips (.anim),
    /// and wires every BlendTree & transition inside Player_Locomotions.controller.
    /// </summary>
    public static class QueneAnimationSetupBuilder
    {
        private const string SpriteDir = "Assets/03_Art/Sprites/Characters/Locomotion";
        private const string ClipOutDir = "Assets/03_Art/Animations/Character";
        private const string ControllerPath = "Assets/03_Art/Animations/Player_Locomotions.controller";
        private const float BaseIdlePpu = 112f;
        private const float BaseIdleHeightPx = 724f;

        [MenuItem("Tools/Find The Lover/Setup Quene Animations (8-Way Walk + TakeHit + Death + OverheadSwing)")]
        public static string SetupAllNewQueneAnimations()
        {
            Directory.CreateDirectory(Path.GetFullPath(ClipOutDir));
            var log = new System.Text.StringBuilder();

            // 1. Slice & build 8-Way Walking Clips (8 frames, 10 FPS, Loop, PPU 112)
            var walkClips = new Dictionary<string, AnimationClip>();
            string[] walkDirs = { "fw", "fw_r", "r", "bw_r", "bw", "bw_l", "l", "fw_l" };
            foreach (string dir in walkDirs)
            {
                string texPath = $"{SpriteDir}/Quene_walk_{dir}.png";
                Sprite[] sprites = SliceHorizontalGrid(texPath, expectedFrames: 8, targetPpu: BaseIdlePpu);
                if (sprites.Length > 0)
                {
                    walkClips[dir] = CreateOrUpdateClip($"{ClipOutDir}/Quene_Walk_{dir}.anim", sprites, fps: 10f, loop: true, flipX: false);
                }
            }
            log.AppendLine($"Walk clips built: {walkClips.Count}/8");

            // 2. Slice & build TakeHit Clips (4 frames, 12 FPS, Non-Loop, PPU 112)
            var hitClips = Build4WayFrom3Views("Quene_TakeHit", "Quene_TakeHit", expectedFrames: 4, fps: 12f, loop: false, targetPpu: BaseIdlePpu);
            log.AppendLine($"TakeHit clips built: {hitClips.Count}/4");

            // 3. Slice & build Death Clips (6 frames, 10 FPS, Non-Loop, PPU 112)
            var deathClips = Build4WayFrom3Views("Quene_death", "Quene_Death", expectedFrames: 6, fps: 10f, loop: false, targetPpu: BaseIdlePpu);
            log.AppendLine($"Death clips built: {deathClips.Count}/4");

            // 4. Slice & build OverheadSwing Clips (6 frames, 14 FPS, Non-Loop, PPU auto-scaled for 260px strip height!)
            // 260 / 724 * 112 = 40.22 -> keeps Quene's world height 100% identical to Idle/Walk/Run!
            float overheadPpu = Mathf.Round(BaseIdlePpu * (260f / BaseIdleHeightPx));
            var overheadClips = Build4WayFrom3Views("Quene_Overhead_Swing", "Quene_OverheadSwing", expectedFrames: 6, fps: 14f, loop: false, targetPpu: overheadPpu);
            log.AppendLine($"OverheadSwing clips built: {overheadClips.Count}/4 (PPU={overheadPpu})");

            // 5. Wire Player_Locomotions.controller cleanly
            AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (ctrl != null)
            {
                WireAnimatorController(ctrl, walkClips, hitClips, deathClips, overheadClips);
                EditorUtility.SetDirty(ctrl);
                log.AppendLine("Wired Player_Locomotions.controller successfully!");
            }
            else
            {
                log.AppendLine("WARNING: Player_Locomotions.controller not found at " + ControllerPath);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"<color=#00FFAA><b>[QueneAnimationSetupBuilder]</b>\n{log}</color>");
            return log.ToString();
        }

        private static Dictionary<string, AnimationClip> Build4WayFrom3Views(string filePrefix, string clipPrefix, int expectedFrames, float fps, bool loop, float targetPpu)
        {
            var dict = new Dictionary<string, AnimationClip>();
            Sprite[] fw = SliceHorizontalGrid($"{SpriteDir}/{filePrefix}_fw.png", expectedFrames, targetPpu);
            Sprite[] r = SliceHorizontalGrid($"{SpriteDir}/{filePrefix}_r.png", expectedFrames, targetPpu);
            Sprite[] bw = SliceHorizontalGrid($"{SpriteDir}/{filePrefix}_bw.png", expectedFrames, targetPpu);

            if (fw.Length > 0) dict["fw"] = CreateOrUpdateClip($"{ClipOutDir}/{clipPrefix}_fw.anim", fw, fps, loop, flipX: false);
            if (r.Length > 0)
            {
                dict["r"] = CreateOrUpdateClip($"{ClipOutDir}/{clipPrefix}_r.anim", r, fps, loop, flipX: false);
                dict["l"] = CreateOrUpdateClip($"{ClipOutDir}/{clipPrefix}_l.anim", r, fps, loop, flipX: true);
            }
            if (bw.Length > 0) dict["bw"] = CreateOrUpdateClip($"{ClipOutDir}/{clipPrefix}_bw.anim", bw, fps, loop, flipX: false);

            return dict;
        }

        private static Sprite[] SliceHorizontalGrid(string assetPath, int expectedFrames, float targetPpu)
        {
            if (!File.Exists(Path.GetFullPath(assetPath))) return System.Array.Empty<Sprite>();

            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti == null) return System.Array.Empty<Sprite>();

            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Multiple;
            ti.spritePixelsPerUnit = targetPpu;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.isReadable = true;
            ti.SaveAndReimport();

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (tex == null) return System.Array.Empty<Sprite>();

            // Slice using exact equal horizontal cells with FULL height (0..tex.height) & center pivot (0.5, 0.5)
            // so the ground feet baseline stays 100% aligned with Quene_idle_fw even when kneeling/dying/raising arms!
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider dataProvider = factory.GetSpriteEditorDataProviderFromObject(ti);
            dataProvider.InitSpriteEditorDataProvider();

            int cellW = tex.width / expectedFrames;
            string baseName = Path.GetFileNameWithoutExtension(assetPath);
            var rects = new SpriteRect[expectedFrames];

            for (int i = 0; i < expectedFrames; i++)
            {
                rects[i] = new SpriteRect
                {
                    name = $"{baseName}_{i}",
                    rect = new Rect(i * cellW, 0, cellW, tex.height),
                    alignment = SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f),
                    spriteID = GUID.Generate()
                };
            }

            dataProvider.SetSpriteRects(rects);
            dataProvider.Apply();
            ti.isReadable = false;
            ti.SaveAndReimport();

            return AssetDatabase.LoadAllAssetsAtPath(assetPath)
                .OfType<Sprite>()
                .OrderBy(s => s.rect.x)
                .ToArray();
        }

        private static AnimationClip CreateOrUpdateClip(string clipPath, Sprite[] sprites, float fps, bool loop, bool flipX)
        {
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, clipPath);
            }

            clip.ClearCurves();
            clip.frameRate = fps;

            // Sprite frame keyframes
            EditorCurveBinding spriteBinding = new EditorCurveBinding
            {
                type = typeof(SpriteRenderer),
                path = "",
                propertyName = "m_Sprite"
            };

            ObjectReferenceKeyframe[] keyframes = new ObjectReferenceKeyframe[sprites.Length];
            for (int i = 0; i < sprites.Length; i++)
            {
                keyframes[i] = new ObjectReferenceKeyframe
                {
                    time = i / fps,
                    value = sprites[i]
                };
            }
            AnimationUtility.SetObjectReferenceCurve(clip, spriteBinding, keyframes);

            // Explicit FlipX curve so _l clips mirror cleanly without ever leaving stale flipX on _fw/_r/_bw!
            if (flipX)
            {
                EditorCurveBinding flipBinding = EditorCurveBinding.DiscreteCurve("", typeof(SpriteRenderer), "m_FlipX");
                float endTime = Mathf.Max(1f / fps, (sprites.Length - 1) / fps);
                AnimationCurve flipCurve = new AnimationCurve(
                    new Keyframe(0f, 1f, float.PositiveInfinity, float.PositiveInfinity),
                    new Keyframe(endTime, 1f, float.PositiveInfinity, float.PositiveInfinity)
                );
                AnimationUtility.SetEditorCurve(clip, flipBinding, flipCurve);
            }

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            settings.stopTime = sprites.Length / fps;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static void WireAnimatorController(
            AnimatorController ctrl,
            Dictionary<string, AnimationClip> walkClips,
            Dictionary<string, AnimationClip> hitClips,
            Dictionary<string, AnimationClip> deathClips,
            Dictionary<string, AnimationClip> overheadClips)
        {
            EnsureParam(ctrl, "TakeHit", AnimatorControllerParameterType.Trigger);
            EnsureParam(ctrl, "IsDead", AnimatorControllerParameterType.Bool);
            EnsureParam(ctrl, "OverheadSwing", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            AnimatorState idleState = FindState(sm, "Idle_Blend");
            AnimatorState moveState = FindState(sm, "Move_Blend");

            // 1. Update Move_Blend with ALL 8 new Walk directions (radius 1.0) + preserve existing 4 Run clips (radius 2.0)
            if (moveState != null && moveState.motion is BlendTree moveTree)
            {
                var existingRunMotions = new List<(Vector2 pos, Motion motion)>();
                foreach (var ch in moveTree.children)
                {
                    if (ch.motion != null && ch.position.magnitude > 1.5f)
                    {
                        existingRunMotions.Add((ch.position, ch.motion));
                    }
                }

                moveTree.children = System.Array.Empty<ChildMotion>();
                const float diag = 0.7071f;
                var walkCoords = new (string key, Vector2 pos)[]
                {
                    ("fw",   new Vector2(0f, -1f)),
                    ("fw_r", new Vector2(diag, -diag)),
                    ("r",    new Vector2(1f, 0f)),
                    ("bw_r", new Vector2(diag, diag)),
                    ("bw",   new Vector2(0f, 1f)),
                    ("bw_l", new Vector2(-diag, diag)),
                    ("l",    new Vector2(-1f, 0f)),
                    ("fw_l", new Vector2(-diag, -diag))
                };

                foreach (var wc in walkCoords)
                {
                    if (walkClips.TryGetValue(wc.key, out AnimationClip c) && c != null)
                    {
                        moveTree.AddChild(c, wc.pos);
                    }
                }

                foreach (var rm in existingRunMotions)
                {
                    moveTree.AddChild(rm.motion, rm.pos);
                }
                EditorUtility.SetDirty(moveTree);
            }

            // 2. Create/Update OverheadSwing_Blend (Axe Chop & Pickaxe Mine!)
            AnimatorState overheadState = Upsert4WayBlendState(ctrl, sm, "OverheadSwing_Blend", overheadClips, new Vector3(360, 220, 0));
            WireAnyStateTrigger(sm, overheadState, idleState, "OverheadSwing", requireAlive: true, autoExitToIdle: true);

            // 3. Create/Update TakeHit_Blend (Damage Flinch!)
            AnimatorState hitState = Upsert4WayBlendState(ctrl, sm, "TakeHit_Blend", hitClips, new Vector3(360, 300, 0));
            WireAnyStateTrigger(sm, hitState, idleState, "TakeHit", requireAlive: true, autoExitToIdle: true);

            // 4. Create/Update Death_Blend (Collapse & hold final frame until revived!)
            AnimatorState deathState = Upsert4WayBlendState(ctrl, sm, "Death_Blend", deathClips, new Vector3(360, 380, 0));
            WireDeathTransitions(sm, deathState, idleState);
        }

        private static AnimatorState Upsert4WayBlendState(AnimatorController ctrl, AnimatorStateMachine sm, string stateName, Dictionary<string, AnimationClip> clips, Vector3 pos)
        {
            AnimatorState st = FindState(sm, stateName);
            if (st == null) st = sm.AddState(stateName, pos);

            BlendTree bt = st.motion as BlendTree;
            if (bt == null)
            {
                bt = new BlendTree
                {
                    name = stateName + "_Tree",
                    blendType = BlendTreeType.SimpleDirectional2D,
                    blendParameter = "PosX",
                    blendParameterY = "PosY"
                };
                AssetDatabase.AddObjectToAsset(bt, ctrl);
                st.motion = bt;
            }
            else
            {
                bt.blendType = BlendTreeType.SimpleDirectional2D;
                bt.blendParameter = "PosX";
                bt.blendParameterY = "PosY";
                bt.children = System.Array.Empty<ChildMotion>();
            }

            if (clips.TryGetValue("fw", out var fw)) bt.AddChild(fw, new Vector2(0f, -1f));
            if (clips.TryGetValue("bw", out var bw)) bt.AddChild(bw, new Vector2(0f, 1f));
            if (clips.TryGetValue("r", out var r)) bt.AddChild(r, new Vector2(1f, 0f));
            if (clips.TryGetValue("l", out var l)) bt.AddChild(l, new Vector2(-1f, 0f));
            EditorUtility.SetDirty(bt);
            return st;
        }

        private static void WireAnyStateTrigger(AnimatorStateMachine sm, AnimatorState targetState, AnimatorState idleState, string triggerParam, bool requireAlive, bool autoExitToIdle)
        {
            if (targetState == null) return;

            bool hasEntry = false;
            foreach (var t in sm.anyStateTransitions)
            {
                if (t.destinationState == targetState) { hasEntry = true; break; }
            }
            if (!hasEntry)
            {
                var tr = sm.AddAnyStateTransition(targetState);
                tr.hasExitTime = false;
                tr.duration = 0f;
                tr.canTransitionToSelf = true;
                tr.AddCondition(AnimatorConditionMode.If, 0f, triggerParam);
                if (requireAlive) tr.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsDead");
            }

            if (autoExitToIdle && idleState != null && targetState.transitions.Length == 0)
            {
                var exit = targetState.AddTransition(idleState);
                exit.hasExitTime = true;
                exit.exitTime = 1f;
                exit.duration = 0f;
            }
        }

        private static void WireDeathTransitions(AnimatorStateMachine sm, AnimatorState deathState, AnimatorState idleState)
        {
            if (deathState == null) return;

            bool hasEntry = false;
            foreach (var t in sm.anyStateTransitions)
            {
                if (t.destinationState == deathState) { hasEntry = true; break; }
            }
            if (!hasEntry)
            {
                var tr = sm.AddAnyStateTransition(deathState);
                tr.hasExitTime = false;
                tr.duration = 0f;
                tr.canTransitionToSelf = false;
                tr.AddCondition(AnimatorConditionMode.If, 0f, "IsDead");
            }

            if (idleState != null && deathState.transitions.Length == 0)
            {
                var revive = deathState.AddTransition(idleState);
                revive.hasExitTime = false;
                revive.duration = 0f;
                revive.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsDead");
            }
        }

        private static void EnsureParam(AnimatorController ctrl, string name, AnimatorControllerParameterType type)
        {
            foreach (var p in ctrl.parameters)
            {
                if (p.name == name) return;
            }
            ctrl.AddParameter(name, type);
        }

        private static AnimatorState FindState(AnimatorStateMachine sm, string name)
        {
            foreach (var cs in sm.states)
            {
                if (cs.state.name == name) return cs.state;
            }
            return null;
        }
    }
}
