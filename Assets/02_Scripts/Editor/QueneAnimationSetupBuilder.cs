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
    /// Slices all Quene animation spritesheets (8-Way Idle, 8-Way Walk, 8-Way Run, OneHandSlash,
    /// OverheadSwing, EatHeal, TakeHit, Death), auto-calibrates PPU by strip height so world height stays
    /// 100% uniform (~6.46m), generates AnimationClips (.anim), and wires every BlendTree & transition
    /// inside Player_Locomotions.controller.
    /// </summary>
    public static class QueneAnimationSetupBuilder
    {
        private const string SpriteDir = "Assets/03_Art/Sprites/Characters/Locomotion";
        private const string ClipOutDir = "Assets/03_Art/Animations/Character";
        private const string ControllerPath = "Assets/03_Art/Animations/Player_Locomotions.controller";
        private const float BaseIdlePpu = 112f;
        private const float BaseIdleHeightPx = 724f;
        private const float CompactStripPpu = 44f;       // Keeps 260px strips (charH ~212px) identical to 724px Walk (~4.82m)
        private const float TargetFeetWorldY = -2.32f;   // Locks every sprite's solid sneaker bottom cleanly onto ground plane!
        private static readonly string[] EightDirs = { "fw", "fw_r", "r", "bw_r", "bw", "bw_l", "l", "fw_l" };

        [MenuItem("Tools/Find The Lover/Setup All Quene Animations (Idle + Walk + Run + Slash + Swing + Heal)")]
        public static string SetupAllNewQueneAnimations()
        {
            Directory.CreateDirectory(Path.GetFullPath(ClipOutDir));
            var log = new System.Text.StringBuilder();

            // 1. Slice & build 8-Way Idle Clips (8 frames, 8 FPS, Loop, Auto-PPU 40 for 260px height)
            var idleClips = Build8WayClips("Quene_idle", "Quene_Idle", expectedFrames: 8, fps: 8f, loop: true);
            log.AppendLine($"Idle clips built: {idleClips.Count}/8");

            // 2. Slice & build 8-Way Walking Clips (8 frames, 10 FPS, Loop, Auto-PPU 112 for 724px height)
            var walkClips = Build8WayClips("Quene_walk", "Quene_Walk", expectedFrames: 8, fps: 10f, loop: true);
            log.AppendLine($"Walk clips built: {walkClips.Count}/8");

            // 3. Slice & build 8-Way Running Clips (8 frames, 14 FPS, Loop, Auto-PPU 40 for 260px height)
            var runClips = Build8WayClips("Quene_run", "Quene_Run", expectedFrames: 8, fps: 14f, loop: true);
            log.AppendLine($"Run clips built: {runClips.Count}/8");

            // 4. Slice & build OneHandSlash Clips (6 frames, 15 FPS, Non-Loop, Auto-PPU 112)
            // Handles filename variant "Quene_OneHand_Slash_fww.png" automatically.
            var slashClips = Build4WayFrom3Views(
                "Quene_OneHand_Slash",
                "Quene_OneHandSlash",
                expectedFrames: 6,
                fps: 15f,
                loop: false,
                fwFileOverride: "Quene_OneHand_Slash_fww.png");
            log.AppendLine($"OneHandSlash clips built: {slashClips.Count}/4");

            // 5. Slice & build OverheadSwing Clips (6 frames, 14 FPS, Non-Loop, Auto-PPU 40 for 260px height)
            var overheadClips = Build4WayFrom3Views("Quene_Overhead_Swing", "Quene_OverheadSwing", expectedFrames: 6, fps: 14f, loop: false);
            log.AppendLine($"OverheadSwing clips built: {overheadClips.Count}/4");

            // 6. Slice & build EatHeal Clips (6 frames, 10 FPS, Non-Loop, Auto-PPU 112, wide gapMergePx=28 to keep floating '+' sparkles inside frames!)
            var healClips = Build4WayFrom3Views("Quene_Healing", "Quene_EatHeal", expectedFrames: 6, fps: 10f, loop: false, gapMergePx: 28);
            log.AppendLine($"EatHeal clips built: {healClips.Count}/4");

            // 7. Slice & build TakeHit Clips (4 frames, 12 FPS, Non-Loop, Auto-PPU 112)
            var hitClips = Build4WayFrom3Views("Quene_TakeHit", "Quene_TakeHit", expectedFrames: 4, fps: 12f, loop: false);
            log.AppendLine($"TakeHit clips built: {hitClips.Count}/4");

            // 8. Slice & build Death Clips (6 frames, 10 FPS, Non-Loop, Auto-PPU 112)
            var deathClips = Build4WayFrom3Views("Quene_death", "Quene_Death", expectedFrames: 6, fps: 10f, loop: false);
            log.AppendLine($"Death clips built: {deathClips.Count}/4");

            // 9. Wire Player_Locomotions.controller cleanly
            AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (ctrl != null)
            {
                WireAnimatorController(ctrl, idleClips, walkClips, runClips, slashClips, overheadClips, healClips, hitClips, deathClips);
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

        private static Dictionary<string, AnimationClip> Build8WayClips(string filePrefix, string clipPrefix, int expectedFrames, float fps, bool loop)
        {
            var dict = new Dictionary<string, AnimationClip>();
            foreach (string dir in EightDirs)
            {
                string texPath = ResolveSpriteAssetPath($"{filePrefix}_{dir}.png");
                if (string.IsNullOrEmpty(texPath)) continue;

                Sprite[] sprites = SliceHorizontalGrid(texPath, expectedFrames, targetPpu: 0f, gapMergePx: 4);
                if (sprites.Length > 0)
                {
                    dict[dir] = CreateOrUpdateClip($"{ClipOutDir}/{clipPrefix}_{dir}.anim", sprites, fps, loop, flipX: false);
                }
            }
            return dict;
        }

        private static Dictionary<string, AnimationClip> Build4WayFrom3Views(
            string filePrefix,
            string clipPrefix,
            int expectedFrames,
            float fps,
            bool loop,
            float targetPpu = 0f,
            int gapMergePx = 4,
            string fwFileOverride = null)
        {
            var dict = new Dictionary<string, AnimationClip>();
            string fwPath = !string.IsNullOrEmpty(fwFileOverride)
                ? ResolveSpriteAssetPath(fwFileOverride)
                : ResolveSpriteAssetPath($"{filePrefix}_fw.png");
            if (string.IsNullOrEmpty(fwPath)) fwPath = ResolveSpriteAssetPath($"{filePrefix}_fw.png");

            string rPath = ResolveSpriteAssetPath($"{filePrefix}_r.png");
            string bwPath = ResolveSpriteAssetPath($"{filePrefix}_bw.png");

            Sprite[] fw = !string.IsNullOrEmpty(fwPath) ? SliceHorizontalGrid(fwPath, expectedFrames, targetPpu, gapMergePx) : System.Array.Empty<Sprite>();
            Sprite[] r = !string.IsNullOrEmpty(rPath) ? SliceHorizontalGrid(rPath, expectedFrames, targetPpu, gapMergePx) : System.Array.Empty<Sprite>();
            Sprite[] bw = !string.IsNullOrEmpty(bwPath) ? SliceHorizontalGrid(bwPath, expectedFrames, targetPpu, gapMergePx) : System.Array.Empty<Sprite>();

            if (fw.Length > 0) dict["fw"] = CreateOrUpdateClip($"{ClipOutDir}/{clipPrefix}_fw.anim", fw, fps, loop, flipX: false);
            if (r.Length > 0)
            {
                dict["r"] = CreateOrUpdateClip($"{ClipOutDir}/{clipPrefix}_r.anim", r, fps, loop, flipX: false);
                dict["l"] = CreateOrUpdateClip($"{ClipOutDir}/{clipPrefix}_l.anim", r, fps, loop, flipX: true);
            }
            if (bw.Length > 0) dict["bw"] = CreateOrUpdateClip($"{ClipOutDir}/{clipPrefix}_bw.anim", bw, fps, loop, flipX: false);

            return dict;
        }

        /// <summary>
        /// Case-insensitive asset path resolver inside SpriteDir so mixed-case filenames
        /// (e.g., Quene_Idle_bw_l.png) always match their exact Unity AssetDatabase path.
        /// </summary>
        private static string ResolveSpriteAssetPath(string fileName)
        {
            string directPath = $"{SpriteDir}/{fileName}";
            if (File.Exists(Path.GetFullPath(directPath)))
            {
                // Resolve actual filename casing on disk so AssetImporter.GetAtPath succeeds consistently
                string fullDir = Path.GetFullPath(SpriteDir);
                foreach (string file in Directory.GetFiles(fullDir, "*.png"))
                {
                    string diskName = Path.GetFileName(file);
                    if (string.Equals(diskName, fileName, System.StringComparison.OrdinalIgnoreCase))
                    {
                        return $"{SpriteDir}/{diskName}";
                    }
                }
                return directPath;
            }
            return null;
        }

        private static Sprite[] SliceHorizontalGrid(string assetPath, int expectedFrames, float targetPpu = 0f, int gapMergePx = 4)
        {
            if (string.IsNullOrEmpty(assetPath) || !File.Exists(Path.GetFullPath(assetPath))) return System.Array.Empty<Sprite>();

            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti == null) return System.Array.Empty<Sprite>();

            // CRITICAL: Prevent Unity from downscaling 2172x724 strips to 2048x683!
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Multiple;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.maxTextureSize = 4096;
            ti.isReadable = true;
            ti.SaveAndReimport();

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (tex == null) return System.Array.Empty<Sprite>();

            int w = tex.width;
            int h = tex.height;

            // Auto-calibrate PPU by strip height so 260px strips (PPU 44, charH ~212px -> 4.82m) match 724px Walk (~4.85m)!
            float resolvedPpu = targetPpu > 0f
                ? targetPpu
                : (h <= 320 ? CompactStripPpu : Mathf.Round(BaseIdlePpu * (h / BaseIdleHeightPx)));
            ti.spritePixelsPerUnit = Mathf.Max(8f, resolvedPpu);

            Color32[] pixels = tex.GetPixels32();

            // 0. Measure exact solid-pixel bottom row (sneaker sole) across the strip so feet NEVER sink into terrain!
            int feetYpx = h - 1;
            for (int y = 0; y < h; y++)
            {
                bool rowHasSolid = false;
                int rowOffset = y * w;
                for (int x = 0; x < w; x++)
                {
                    if (pixels[rowOffset + x].a > 128)
                    {
                        rowHasSolid = true;
                        break;
                    }
                }
                if (rowHasSolid)
                {
                    feetYpx = y;
                    break;
                }
            }
            if (feetYpx >= h - 1) feetYpx = 0;
            // Solve (feetYpx - normPivotY * h) / resolvedPpu = TargetFeetWorldY (-2.32m)
            float normPivotY = Mathf.Clamp((feetYpx - TargetFeetWorldY * resolvedPpu) / h, 0.05f, 0.95f);

            // 1. Scan every column to detect exact non-transparent character islands
            bool[] colHasPixel = new bool[w];
            for (int x = 0; x < w; x++)
            {
                for (int y = 0; y < h; y++)
                {
                    if (pixels[y * w + x].a > 16)
                    {
                        colHasPixel[x] = true;
                        break;
                    }
                }
            }

            // 2. Group contiguous columns into frame islands (merging small gaps like floating '+' sparkles)
            var islands = new List<Vector2Int>();
            int startX = -1;
            int gap = 0;
            for (int x = 0; x < w; x++)
            {
                if (colHasPixel[x])
                {
                    if (startX < 0) startX = x;
                    gap = 0;
                }
                else if (startX >= 0)
                {
                    gap++;
                    if (gap > gapMergePx)
                    {
                        int endX = x - gap;
                        if (endX - startX >= 24) islands.Add(new Vector2Int(startX, endX));
                        startX = -1;
                        gap = 0;
                    }
                }
            }
            if (startX >= 0)
            {
                int endX = w - 1 - gap;
                if (endX - startX >= 24) islands.Add(new Vector2Int(startX, endX));
            }

            // If AI generated slightly more tiny noise specs, keep the expectedFrames widest islands sorted left-to-right
            if (islands.Count > expectedFrames)
            {
                islands.Sort((a, b) => (b.y - b.x).CompareTo(a.y - a.x));
                islands = islands.GetRange(0, expectedFrames);
                islands.Sort((a, b) => a.x.CompareTo(b.x));
            }
            else if (islands.Count < expectedFrames)
            {
                // Fallback if two frames touched: divide evenly across total foreground bounding range [firstFgX..lastFgX]
                int firstFg = 0, lastFg = w - 1;
                while (firstFg < w && !colHasPixel[firstFg]) firstFg++;
                while (lastFg > firstFg && !colHasPixel[lastFg]) lastFg--;
                int spanW = Mathf.Max(expectedFrames, lastFg - firstFg + 1);
                float step = (float)spanW / expectedFrames;
                islands.Clear();
                for (int i = 0; i < expectedFrames; i++)
                {
                    int sx = Mathf.RoundToInt(firstFg + i * step);
                    int ex = Mathf.RoundToInt(firstFg + (i + 1) * step) - 1;
                    islands.Add(new Vector2Int(Mathf.Clamp(sx, 0, w - 1), Mathf.Clamp(ex, 0, w - 1)));
                }
            }

            // 3. Build exact SpriteRects with 2px breathing room clamped cleanly at midpoints between neighbors!
            // Keep FULL strip height (0..h) & center pivot (0.5, 0.5) so feet baseline never drifts or bounces!
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider dataProvider = factory.GetSpriteEditorDataProviderFromObject(ti);
            dataProvider.InitSpriteEditorDataProvider();

            string baseName = Path.GetFileNameWithoutExtension(assetPath);
            var rects = new SpriteRect[islands.Count];

            for (int i = 0; i < islands.Count; i++)
            {
                int leftLimit = i == 0 ? 0 : (islands[i - 1].y + islands[i].x) / 2;
                int rightLimit = i == islands.Count - 1 ? w - 1 : (islands[i].y + islands[i + 1].x) / 2;

                int rectMinX = Mathf.Max(leftLimit, islands[i].x - 4);
                int rectMaxX = Mathf.Min(rightLimit, islands[i].y + 4);
                int rectW = Mathf.Max(4, rectMaxX - rectMinX + 1);

                // Compute exact horizontal center of character pixels inside rect so pivot eliminates X-jitter!
                float charCenterX = (islands[i].x + islands[i].y) * 0.5f;
                float normPivotX = Mathf.Clamp01((charCenterX - rectMinX) / rectW);

                rects[i] = new SpriteRect
                {
                    name = $"{baseName}_{i}",
                    rect = new Rect(rectMinX, 0, rectW, h),
                    alignment = SpriteAlignment.Custom,
                    pivot = new Vector2(normPivotX, normPivotY),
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

            // NOTE: Do NOT write m_FlipX curves into BlendTree clips!
            // Unity's 2D BlendTree cannot reliably blend discrete boolean m_FlipX across directions.
            // PlayerEquipment.LateUpdate() drives SpriteRenderer.flipX deterministically per active state.

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            settings.stopTime = sprites.Length / fps;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static void WireAnimatorController(
            AnimatorController ctrl,
            Dictionary<string, AnimationClip> idleClips,
            Dictionary<string, AnimationClip> walkClips,
            Dictionary<string, AnimationClip> runClips,
            Dictionary<string, AnimationClip> slashClips,
            Dictionary<string, AnimationClip> overheadClips,
            Dictionary<string, AnimationClip> healClips,
            Dictionary<string, AnimationClip> hitClips,
            Dictionary<string, AnimationClip> deathClips)
        {
            EnsureParam(ctrl, "TakeHit", AnimatorControllerParameterType.Trigger);
            EnsureParam(ctrl, "IsDead", AnimatorControllerParameterType.Bool);
            EnsureParam(ctrl, "OneHandSlash", AnimatorControllerParameterType.Trigger);
            EnsureParam(ctrl, "OverheadSwing", AnimatorControllerParameterType.Trigger);
            EnsureParam(ctrl, "EatHeal", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            AnimatorState idleState = FindState(sm, "Idle_Blend");
            AnimatorState moveState = FindState(sm, "Move_Blend");

            const float diag = 0.7071f;
            var eightDirCoords = new (string key, Vector2 pos)[]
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

            // 1. Update Idle_Blend with ALL 8 new Idle directions (radius 1.0)
            if (idleState != null && idleState.motion is BlendTree idleTree)
            {
                idleTree.blendType = BlendTreeType.FreeformDirectional2D;
                idleTree.blendParameter = "PosX";
                idleTree.blendParameterY = "PosY";
                idleTree.children = System.Array.Empty<ChildMotion>();

                foreach (var dc in eightDirCoords)
                {
                    if (idleClips.TryGetValue(dc.key, out AnimationClip c) && c != null)
                    {
                        idleTree.AddChild(c, dc.pos);
                    }
                }
                EditorUtility.SetDirty(idleTree);
            }

            // 2. Update Move_Blend with ALL 8 Walk (radius 1.0) + ALL 8 Run (radius 2.0) = 16 motions!
            if (moveState != null && moveState.motion is BlendTree moveTree)
            {
                moveTree.blendType = BlendTreeType.FreeformDirectional2D;
                moveTree.blendParameter = "PosX";
                moveTree.blendParameterY = "PosY";
                moveTree.children = System.Array.Empty<ChildMotion>();

                foreach (var dc in eightDirCoords)
                {
                    if (walkClips.TryGetValue(dc.key, out AnimationClip wc) && wc != null)
                    {
                        moveTree.AddChild(wc, dc.pos);
                    }
                }

                foreach (var dc in eightDirCoords)
                {
                    if (runClips.TryGetValue(dc.key, out AnimationClip rc) && rc != null)
                    {
                        moveTree.AddChild(rc, dc.pos * 2.0f);
                    }
                }
                EditorUtility.SetDirty(moveTree);
            }

            // 3. Create/Update OneHandSlash_Blend (Sword 1-Handed Slash!)
            AnimatorState slashState = Upsert4WayBlendState(ctrl, sm, "OneHandSlash_Blend", slashClips, new Vector3(360, 140, 0));
            WireAnyStateTrigger(sm, slashState, idleState, "OneHandSlash", requireAlive: true, autoExitToIdle: true);

            // 4. Create/Update OverheadSwing_Blend (Axe Chop & Pickaxe Mine!)
            AnimatorState overheadState = Upsert4WayBlendState(ctrl, sm, "OverheadSwing_Blend", overheadClips, new Vector3(360, 220, 0));
            WireAnyStateTrigger(sm, overheadState, idleState, "OverheadSwing", requireAlive: true, autoExitToIdle: true);

            // 5. Create/Update EatHeal_Blend (Consumable Berry/Food Heal with '+' sparkles!)
            AnimatorState healState = Upsert4WayBlendState(ctrl, sm, "EatHeal_Blend", healClips, new Vector3(360, 460, 0));
            WireAnyStateTrigger(sm, healState, idleState, "EatHeal", requireAlive: true, autoExitToIdle: true);

            // 6. Create/Update TakeHit_Blend (Damage Flinch!)
            AnimatorState hitState = Upsert4WayBlendState(ctrl, sm, "TakeHit_Blend", hitClips, new Vector3(360, 300, 0));
            WireAnyStateTrigger(sm, hitState, idleState, "TakeHit", requireAlive: true, autoExitToIdle: true);

            // 7. Create/Update Death_Blend (Collapse & hold final frame until revived!)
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
