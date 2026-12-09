using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using FindTheLover.CameraSystem;
using FindTheLover.UI.Data;

namespace FindTheLover.EditorTools
{
    /// <summary>
    /// All-in-one Editor Sync Tool for the HD-2D Camera, HUD Scale, Cutscenes, Grounded Stones,
    /// and 8-Direction Attack 01/02/03 Normalization Pass.
    /// </summary>
    public static class HD2DPolishAndSyncTool
    {
        private const string LocomotionSpriteDir = "Assets/03_Art/Sprites/Characters/Locomotion";
        private const string ClipOutDir = "Assets/03_Art/Animations/Character";
        private const string ControllerPath = "Assets/03_Art/Animations/Player_Locomotions.controller";
        private const string CutsceneDir = "Assets/03_Art/Sprites/UI/Cutscene";
        private const string CutsceneDataPath = "Assets/01_Data/UI/IntroCutscene_Data.asset";
        private const string VolumeProfilePath = "Assets/00_Settings/DefaultVolumeProfile.asset";
        private const string ScenePath = "Assets/05_Scenes/Game.unity";

        private const float TargetStandingHeightM = 4.773f; // Matches Quene_idle_fw (210px @ 44 PPU)
        private const float TargetFeetWorldY = -2.320f;     // Locks shoe sole identically to Idle/Walk/Run

        private static readonly (string dir, Vector2 vec)[] EightDirMap =
        {
            ("fw",   new Vector2( 0f,     -1f)),
            ("fw_r", new Vector2( 0.707f, -0.707f)),
            ("r",    new Vector2( 1f,      0f)),
            ("bw_r", new Vector2( 0.707f,  0.707f)),
            ("bw",   new Vector2( 0f,      1f)),
            ("bw_l", new Vector2(-0.707f,  0.707f)),
            ("l",    new Vector2(-1f,      0f)),
            ("fw_l", new Vector2(-0.707f, -0.707f)),
        };

        [MenuItem("Tools/Find The Lover/Run Full HD-2D Camera, Cutscenes, Rocks & 8-Dir Attacks Sync")]
        public static void RunFullSync()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== HD-2D POLISH & ASSET SYNC REPORT ===");

            // 1. Normalize & slice all 24 Attack01/02/03 8-direction sheets + build clips + update Animator
            Sync24AttackSheetsAndAnimator(sb);

            // 2. Import & assign Cutscreen_01..04.png to IntroCutscene_Data.asset
            SyncNewCutscenes(sb);

            // 3. Configure URP Tilt-Shift Depth of Field on DefaultVolumeProfile.asset
            ConfigureHD2DVolumeProfile(sb);

            // 4. Open SampleScene -> Configure Fixed HD-2D Camera, HUD CanvasScaler, and Ground all Rocks/Stones
            ConfigureSceneCameraHudAndRocks(sb);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"<color=#00FFCC><b>[HD2DPolishAndSyncTool]</b>\n{sb}</color>");
        }

        private static void Sync24AttackSheetsAndAnimator(StringBuilder sb)
        {
            Directory.CreateDirectory(Path.GetFullPath(ClipOutDir));
            var comboClips = new Dictionary<string, Dictionary<string, AnimationClip>>();
            string[] attackPrefixes = { "Quene_Attack01", "Quene_Attack02", "Quene_Attack03" };
            int totalNormalized = 0;

            foreach (string prefix in attackPrefixes)
            {
                var dirClips = new Dictionary<string, AnimationClip>();
                foreach (var entry in EightDirMap)
                {
                    string assetPath = $"{LocomotionSpriteDir}/{prefix}_{entry.dir}.png";
                    string fullPath = Path.GetFullPath(assetPath);
                    if (!File.Exists(fullPath))
                    {
                        sb.AppendLine($"  [MISSING] {assetPath}");
                        continue;
                    }

                    Sprite[] sprites = NormalizeAndSliceSixFrameSheet(assetPath, fullPath, out float computedPpu, out float pivotY);
                    if (sprites == null || sprites.Length == 0)
                    {
                        sb.AppendLine($"  [WARN] Failed to slice {assetPath}");
                        continue;
                    }

                    string clipPath = $"{ClipOutDir}/{prefix}_{entry.dir}.anim";
                    AnimationClip clip = CreateOrUpdateAttackClip(clipPath, sprites, fps: 14f);
                    dirClips[entry.dir] = clip;
                    totalNormalized++;
                    sb.AppendLine($"  [OK] {prefix}_{entry.dir}: frames={sprites.Length}, PPU={computedPpu:F2}, pivotY={pivotY:F4}");
                }
                comboClips[prefix] = dirClips;
            }

            // Wire Attack01_Blend, Attack02_Blend, Attack03_Blend inside Player_Locomotions.controller
            AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (ctrl != null)
            {
                var sm = ctrl.layers[0].stateMachine;
                Wire8DirAttackBlendTree(ctrl, sm, "Attack01_Blend", comboClips["Quene_Attack01"], sb);
                Wire8DirAttackBlendTree(ctrl, sm, "Attack02_Blend", comboClips["Quene_Attack02"], sb);
                Wire8DirAttackBlendTree(ctrl, sm, "Attack03_Blend", comboClips["Quene_Attack03"], sb);
                EditorUtility.SetDirty(ctrl);
            }
            else
            {
                sb.AppendLine($"  [WARN] AnimatorController not found at {ControllerPath}");
            }

            sb.AppendLine($"Attack 01/02/03 Normalized: {totalNormalized}/24 sheets & clips.");
        }

        private static Sprite[] NormalizeAndSliceSixFrameSheet(string assetPath, string fullPath, out float ppu, out float pivotYNorm)
        {
            byte[] pngBytes = File.ReadAllBytes(fullPath);
            Texture2D probe = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            probe.LoadImage(pngBytes);
            int width = probe.width;
            int height = probe.height;
            Color32[] pixels = probe.GetPixels32(); // Unity GetPixels32 is bottom-to-top (y=0 is bottom)!
            UnityEngine.Object.DestroyImmediate(probe);

            const int frameCount = 6;
            float cellW = (float)width / frameCount;

            // Measure frame 0 and frame 5 standing character height & bottom foot pixel (Unity Y-up)
            int maxStandingH = 0;
            int feetMinY = height;
            int[] sampleFrames = { 0, 5 };

            foreach (int fi in sampleFrames)
            {
                int x0 = Mathf.Clamp(Mathf.RoundToInt(fi * cellW), 0, width - 1);
                int x1 = Mathf.Clamp(Mathf.RoundToInt((fi + 1) * cellW), x0 + 1, width);

                int minY = height;
                int maxY = -1;
                for (int y = 0; y < height; y++)
                {
                    int rowOffset = y * width;
                    for (int x = x0; x < x1; x++)
                    {
                        if (pixels[rowOffset + x].a > 20)
                        {
                            if (y < minY) minY = y;
                            if (y > maxY) maxY = y;
                            break;
                        }
                    }
                }

                if (maxY >= minY)
                {
                    int charH = maxY - minY + 1;
                    if (charH > maxStandingH) maxStandingH = charH;
                    if (minY < feetMinY) feetMinY = minY;
                }
            }

            if (maxStandingH <= 20) maxStandingH = 205;
            if (feetMinY >= height) feetMinY = 9;

            ppu = maxStandingH / TargetStandingHeightM;
            float pivotYPx = feetMinY + (-TargetFeetWorldY) * ppu;
            pivotYNorm = Mathf.Clamp(pivotYPx / height, 0.05f, 0.95f);

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return Array.Empty<Sprite>();

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = ppu;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 4096;

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();

            string baseName = Path.GetFileNameWithoutExtension(assetPath);
            var existingRects = provider.GetSpriteRects() ?? Array.Empty<SpriteRect>();
            var newRects = new List<SpriteRect>(frameCount);

            for (int i = 0; i < frameCount; i++)
            {
                int xStart = Mathf.RoundToInt(i * cellW);
                int xEnd = (i == frameCount - 1) ? width : Mathf.RoundToInt((i + 1) * cellW);
                int rectW = Mathf.Max(1, xEnd - xStart);

                // Compute tight horizontal center of visible pixels inside this frame cell so Quene never shifts sideways
                int minX = xEnd;
                int maxX = xStart;
                for (int y = 0; y < height; y++)
                {
                    int rowOffset = y * width;
                    for (int x = xStart; x < xEnd; x++)
                    {
                        if (pixels[rowOffset + x].a > 20)
                        {
                            if (x < minX) minX = x;
                            if (x > maxX) maxX = x;
                        }
                    }
                }
                float pivotXNorm = 0.5f;
                if (maxX >= minX)
                {
                    float centerLocalX = ((minX + maxX) * 0.5f) - xStart;
                    pivotXNorm = Mathf.Clamp(centerLocalX / rectW, 0.25f, 0.75f);
                }

                string spriteName = $"{baseName}_{i}";
                GUID existingId = GUID.Generate();
                for (int e = 0; e < existingRects.Length; e++)
                {
                    if (existingRects[e].name == spriteName)
                    {
                        existingId = existingRects[e].spriteID;
                        break;
                    }
                }

                newRects.Add(new SpriteRect
                {
                    name = spriteName,
                    spriteID = existingId,
                    rect = new Rect(xStart, 0, rectW, height),
                    alignment = SpriteAlignment.Custom,
                    pivot = new Vector2(pivotXNorm, pivotYNorm)
                });
            }

            provider.SetSpriteRects(newRects.ToArray());
            provider.Apply();
            importer.SaveAndReimport();

            Sprite[] loaded = AssetDatabase.LoadAllAssetsAtPath(assetPath)
                .OfType<Sprite>()
                .OrderBy(s => ExtractFrameIndex(s.name))
                .ToArray();
            return loaded;
        }

        private static int ExtractFrameIndex(string spriteName)
        {
            int idx = spriteName.LastIndexOf('_');
            if (idx >= 0 && int.TryParse(spriteName.Substring(idx + 1), out int n)) return n;
            return 0;
        }

        private static AnimationClip CreateOrUpdateAttackClip(string clipPath, Sprite[] sprites, float fps)
        {
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            bool isNew = clip == null;
            if (isNew)
            {
                clip = new AnimationClip();
            }

            clip.frameRate = fps;
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = false;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            EditorCurveBinding spriteBinding = EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite");
            var keys = new ObjectReferenceKeyframe[sprites.Length];
            for (int i = 0; i < sprites.Length; i++)
            {
                keys[i] = new ObjectReferenceKeyframe
                {
                    time = i / fps,
                    value = sprites[i]
                };
            }
            AnimationUtility.SetObjectReferenceCurve(clip, spriteBinding, keys);

            // Guarantee flipX stays false because all 8 compass directions have dedicated spritesheets
            EditorCurveBinding flipBinding = EditorCurveBinding.FloatCurve(string.Empty, typeof(SpriteRenderer), "m_FlipX");
            AnimationCurve flipCurve = AnimationCurve.Constant(0f, (sprites.Length - 1) / fps, 0f);
            AnimationUtility.SetEditorCurve(clip, flipBinding, flipCurve);

            if (isNew)
            {
                AssetDatabase.CreateAsset(clip, clipPath);
            }
            else
            {
                EditorUtility.SetDirty(clip);
            }
            return clip;
        }

        private static void Wire8DirAttackBlendTree(
            AnimatorController ctrl,
            AnimatorStateMachine sm,
            string stateName,
            Dictionary<string, AnimationClip> clips,
            StringBuilder sb)
        {
            AnimatorState targetState = null;
            foreach (var cs in sm.states)
            {
                if (cs.state.name == stateName)
                {
                    targetState = cs.state;
                    break;
                }
            }

            if (targetState == null)
            {
                sb.AppendLine($"  [WARN] State '{stateName}' not found in Animator.");
                return;
            }

            BlendTree bt = targetState.motion as BlendTree;
            if (bt == null)
            {
                bt = new BlendTree { name = stateName };
                AssetDatabase.AddObjectToAsset(bt, ctrl);
                targetState.motion = bt;
            }

            bt.blendType = BlendTreeType.SimpleDirectional2D;
            bt.blendParameter = "PosX";
            bt.blendParameterY = "PosY";
            bt.useAutomaticThresholds = false;

            var childList = new List<ChildMotion>();
            foreach (var entry in EightDirMap)
            {
                if (clips.TryGetValue(entry.dir, out AnimationClip c) && c != null)
                {
                    childList.Add(new ChildMotion
                    {
                        motion = c,
                        position = entry.vec,
                        timeScale = 1f
                    });
                }
            }

            bt.children = childList.ToArray();
            EditorUtility.SetDirty(bt);
            sb.AppendLine($"  [ANIMATOR] Rebuilt {stateName} as 8-Dir SimpleDirectional2D ({childList.Count} clips).");
        }

        private static void SyncNewCutscenes(StringBuilder sb)
        {
            var data = AssetDatabase.LoadAssetAtPath<IntroCutsceneDataSO>(CutsceneDataPath);
            if (data == null)
            {
                sb.AppendLine($"  [WARN] IntroCutscene_Data not found at {CutsceneDataPath}");
                return;
            }

            int wired = 0;
            for (int i = 0; i < 4; i++)
            {
                string path = $"{CutsceneDir}/Cutscreen_0{i + 1}.png";
                TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null)
                {
                    sb.AppendLine($"  [MISSING] {path}");
                    continue;
                }

                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.filterMode = FilterMode.Bilinear;
                ti.mipmapEnabled = false;
                ti.maxTextureSize = 2048;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SaveAndReimport();

                Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sp != null && data.slides != null && i < data.slides.Count)
                {
                    var slide = data.slides[i];
                    slide.artwork = sp;
                    data.slides[i] = slide;
                    wired++;
                }
            }

            EditorUtility.SetDirty(data);
            sb.AppendLine($"Cutscenes wired to IntroCutscene_Data.asset: {wired}/4 (Cutscreen_01..04.png).");
        }

        private static void ConfigureHD2DVolumeProfile(StringBuilder sb)
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                sb.AppendLine($"  [WARN] VolumeProfile not found at {VolumeProfilePath}");
                return;
            }

            if (!profile.TryGet(out DepthOfField dof))
            {
                dof = profile.Add<DepthOfField>(overrides: true);
            }

            dof.active = true;
            dof.mode.overrideState = true;
            dof.mode.value = DepthOfFieldMode.Bokeh;
            dof.focusDistance.overrideState = true;
            dof.focusDistance.value = 21.5f;
            dof.focalLength.overrideState = true;
            dof.focalLength.value = 42f;
            dof.aperture.overrideState = true;
            dof.aperture.value = 5.0f; // Gentle HD-2D tilt-shift blur on foreground foliage & distant ridges
            dof.bladeCount.overrideState = true;
            dof.bladeCount.value = 5;

            EditorUtility.SetDirty(profile);
            sb.AppendLine("Configured HD-2D Tilt-Shift Bokeh DepthOfField on DefaultVolumeProfile.asset.");
        }

        private static void ConfigureSceneCameraHudAndRocks(StringBuilder sb)
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                sb.AppendLine($"  [WARN] Could not open {ScenePath}");
                return;
            }

            // 1. Configure Fixed HD-2D Diorama Camera on Main Camera
            Camera mainCam = Camera.main ?? UnityEngine.Object.FindAnyObjectByType<Camera>();
            if (mainCam != null)
            {
                mainCam.fieldOfView = 30f;
                EditorUtility.SetDirty(mainCam);

                var clc = mainCam.GetComponent<CameraLookController>();
                if (clc != null)
                {
                    SerializedObject so = new SerializedObject(clc);
                    so.FindProperty("lockFixedDioramaCamera").boolValue = true;
                    so.FindProperty("fixedYawAngle").floatValue = 0f;
                    so.FindProperty("dioramaPitchAngle").floatValue = 28f;
                    so.FindProperty("dioramaDistance").floatValue = 21.5f;
                    so.FindProperty("dioramaFieldOfView").floatValue = 30f;
                    so.FindProperty("dioramaTargetOffset").vector3Value = new Vector3(0f, 1.35f, 0f);
                    so.FindProperty("followSmoothTime").floatValue = 0.12f;
                    so.FindProperty("syncDepthOfFieldFocus").boolValue = true;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(clc);

                    GameObject player = GameObject.Find("Quene_Player");
                    if (player != null)
                    {
                        mainCam.transform.position = CameraLookController.ComputeDioramaCameraPosition(
                            player.transform.position,
                            new Vector3(0f, 1.35f, 0f),
                            28f,
                            0f,
                            21.5f);
                        mainCam.transform.rotation = Quaternion.Euler(28f, 0f, 0f);
                    }
                    sb.AppendLine("Configured Main Camera -> Fixed HD-2D Diorama (Pitch=28, Dist=21.5m, FOV=30).");
                }
            }

            // 2. Ensure Global Volume in Scene has DefaultVolumeProfile with HD-2D Bokeh
            Volume[] vols = UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsInactive.Include);
            VolumeProfile defaultProf = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            for (int i = 0; i < vols.Length; i++)
            {
                VolumeProfile p = vols[i].sharedProfile ?? defaultProf;
                if (p != null && p != defaultProf)
                {
                    if (!p.TryGet(out DepthOfField sceneDof))
                    {
                        sceneDof = p.Add<DepthOfField>(overrides: true);
                    }
                    sceneDof.active = true;
                    sceneDof.mode.overrideState = true;
                    sceneDof.mode.value = DepthOfFieldMode.Bokeh;
                    sceneDof.focusDistance.overrideState = true;
                    sceneDof.focusDistance.value = 21.5f;
                    sceneDof.focalLength.overrideState = true;
                    sceneDof.focalLength.value = 42f;
                    sceneDof.aperture.overrideState = true;
                    sceneDof.aperture.value = 5.0f;
                    EditorUtility.SetDirty(p);
                }
            }

            // 3. Standardize HUD_Canvas CanvasScaler for crisp 16:9 & Editor Game View scaling
            GameObject hudCanvas = GameObject.Find("HUD_Canvas");
            if (hudCanvas != null)
            {
                CanvasScaler scaler = hudCanvas.GetComponent<CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(1920f, 1080f);
                    scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                    scaler.matchWidthOrHeight = 0.5f;
                    EditorUtility.SetDirty(scaler);
                    sb.AppendLine("Standardized HUD_Canvas CanvasScaler (1920x1080, MatchWidthOrHeight=0.5).");
                }
            }

            // 4. Ground EVERY Rock / Stone / Ore / Crystal / Obsidian object in SampleScene firmly into Terrain!
            int groundedCount = 0;
            Terrain[] terrains = Terrain.activeTerrains;
            Transform[] allTransforms = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include);
            var processedRoots = new HashSet<Transform>();

            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform tr = allTransforms[i];
                if (tr == null) continue;
                string lower = tr.name.ToLowerInvariant();
                if (!(lower.Contains("rock") || lower.Contains("stone") || lower.Contains("ore") ||
                      lower.Contains("crystal") || lower.Contains("obsidian"))) continue;
                if (lower.Contains("item_") || lower.Contains("weapon") || lower.Contains("ui") ||
                    lower.Contains("canvas") || lower.Contains("bridge") || lower.Contains("archway") ||
                    lower.Contains("pillar") || lower.Contains("altar") || lower.Contains("tablet")) continue;

                // Resolve owning prop root (ResourceNode parent or direct Renderer object)
                var rn = tr.GetComponentInParent<FindTheLover.Environment.ResourceNode>();
                Transform propRoot = rn != null ? rn.transform : tr;
                if (processedRoots.Contains(propRoot)) continue;

                Renderer rend = propRoot.GetComponentInChildren<Renderer>();
                if (rend == null) continue;
                processedRoots.Add(propRoot);

                Terrain owner = FindTerrainFor(terrains, propRoot.position);
                if (owner == null) continue;

                float groundY = owner.SampleHeight(propRoot.position) + owner.transform.position.y;
                float padAndSlopeSink = Mathf.Max(0.32f, rend.bounds.size.y * 0.16f);
                float deltaY = (groundY - padAndSlopeSink) - rend.bounds.min.y;
                if (Mathf.Abs(deltaY) > 0.01f)
                {
                    propRoot.position += Vector3.up * deltaY;
                    EditorUtility.SetDirty(propRoot);
                }
                groundedCount++;
            }

            sb.AppendLine($"Grounded {groundedCount} Rock/Stone/Ore/Crystal/Obsidian scene objects into Terrain.");
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static Terrain FindTerrainFor(Terrain[] terrains, Vector3 worldPos)
        {
            for (int i = 0; i < terrains.Length; i++)
            {
                Terrain t = terrains[i];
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

        [MenuItem("Tools/Find The Lover/Build MenuGame Scene, Polish Terrain & Water VFX")]
        public static void BuildMenuGamePolishTerrainAndWater()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== MENUGAME SCENE, TERRAIN & WATER VFX POLISH ===");

            // 1. Upgrade Water Materials VFX (Crystal Turquoise Shore, Deep Sapphire Ocean, Crisp Foam)
            PolishWaterMaterial("Assets/03_Art/Materials/Water/Ocean_Water_Mat.mat", isLake: false, sb);
            PolishWaterMaterial("Assets/03_Art/Materials/Water/RealisticWater_Mat.mat", isLake: true, sb);

            // 2. Smooth & Polish Terrain Splatmaps & Layer Smoothness in SampleScene
            PolishTerrainsInSampleScene(sb);

            // 3. Create Dedicated MenuGame.unity Scene (Scene 0) with Cutscreen_02.png Background
            CreateMenuGameScene(sb);

            // 4. Register Build Settings: [0: MenuGame.unity, 1: SampleScene.unity]
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene("Assets/05_Scenes/MenuGame.unity", true),
                new EditorBuildSettingsScene(ScenePath, true)
            };
            sb.AppendLine("Updated EditorBuildSettings -> [0: MenuGame.unity, 1: SampleScene.unity].");

            // Re-open SampleScene cleanly after building MenuGame
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"<color=#55FFCC><b>[HD2DPolishAndSyncTool]</b>\n{sb}</color>");
        }

        private static void PolishWaterMaterial(string matPath, bool isLake, StringBuilder sb)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                sb.AppendLine($"  [SKIP] Material not found: {matPath}");
                return;
            }

            if (mat.HasProperty("_ShallowColor"))
                mat.SetColor("_ShallowColor", isLake ? new Color(0.18f, 0.80f, 0.74f, 0.72f) : new Color(0.16f, 0.74f, 0.84f, 0.76f));
            if (mat.HasProperty("_DeepColor"))
                mat.SetColor("_DeepColor", isLake ? new Color(0.03f, 0.28f, 0.34f, 0.92f) : new Color(0.02f, 0.16f, 0.36f, 0.95f));
            if (mat.HasProperty("_DepthMaxDistance")) mat.SetFloat("_DepthMaxDistance", isLake ? 2.6f : 4.2f);
            if (mat.HasProperty("_FoamColor")) mat.SetColor("_FoamColor", new Color(0.95f, 0.99f, 1.0f, 0.96f));
            if (mat.HasProperty("_FoamDistance")) mat.SetFloat("_FoamDistance", isLake ? 0.65f : 0.92f);
            if (mat.HasProperty("_FoamNoiseScale")) mat.SetFloat("_FoamNoiseScale", 16f);
            if (mat.HasProperty("_FoamSpeed")) mat.SetFloat("_FoamSpeed", 0.95f);
            if (mat.HasProperty("_WaveHeight")) mat.SetFloat("_WaveHeight", isLake ? 0.045f : 0.11f);
            if (mat.HasProperty("_WaveFrequency")) mat.SetFloat("_WaveFrequency", isLake ? 2.0f : 1.55f);
            if (mat.HasProperty("_WaveSpeed")) mat.SetFloat("_WaveSpeed", 1.30f);
            if (mat.HasProperty("_NormalStrength")) mat.SetFloat("_NormalStrength", isLake ? 1.6f : 2.15f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.94f);
            if (mat.HasProperty("_FresnelPower")) mat.SetFloat("_FresnelPower", 3.1f);
            if (mat.HasProperty("_RefractionStrength")) mat.SetFloat("_RefractionStrength", 0.038f);

            EditorUtility.SetDirty(mat);
            sb.AppendLine($"  [WATER VFX] Polished {matPath}");
        }

        private static void PolishTerrainsInSampleScene(StringBuilder sb)
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid()) return;

            Terrain[] terrains = Terrain.activeTerrains;
            int polished = 0;

            for (int tIdx = 0; tIdx < terrains.Length; tIdx++)
            {
                Terrain t = terrains[tIdx];
                if (t == null || t.terrainData == null) continue;
                TerrainData td = t.terrainData;

                // Soften TerrainLayer smoothness & crisp tiling so ground looks warm & painterly (no plastic glare)
                TerrainLayer[] layers = td.terrainLayers;
                if (layers != null)
                {
                    for (int l = 0; l < layers.Length; l++)
                    {
                        if (layers[l] == null) continue;
                        layers[l].smoothness = 0.08f;
                        layers[l].metallic = 0f;
                        if (layers[l].tileSize.x < 6f) layers[l].tileSize = new Vector2(10f, 10f);
                        EditorUtility.SetDirty(layers[l]);
                    }
                }

                // Apply 1 gentle 3x3 Gaussian blend pass across Terrain alphamaps for buttery sand->grass->dirt transitions
                int aw = td.alphamapWidth;
                int ah = td.alphamapHeight;
                int ac = td.alphamapLayers;
                if (aw > 4 && ah > 4 && ac >= 2)
                {
                    float[,,] src = td.GetAlphamaps(0, 0, aw, ah);
                    float[,,] dst = new float[ah, aw, ac];
                    for (int y = 0; y < ah; y++)
                    {
                        for (int x = 0; x < aw; x++)
                        {
                            float sum = 0f;
                            for (int c = 0; c < ac; c++)
                            {
                                float acc = src[y, x, c] * 4f;
                                int y0 = Mathf.Max(0, y - 1), y1 = Mathf.Min(ah - 1, y + 1);
                                int x0 = Mathf.Max(0, x - 1), x1 = Mathf.Min(aw - 1, x + 1);
                                acc += src[y0, x, c] + src[y1, x, c] + src[y, x0, c] + src[y, x1, c];
                                float v = acc / 8f;
                                dst[y, x, c] = v;
                                sum += v;
                            }
                            if (sum > 0.0001f)
                            {
                                for (int c = 0; c < ac; c++) dst[y, x, c] /= sum;
                            }
                        }
                    }
                    td.SetAlphamaps(0, 0, dst);
                    EditorUtility.SetDirty(td);
                }

                // Enable crisp soft grass distance & shadow integration for HD-2D look
                t.detailObjectDistance = 120f;
                t.basemapDistance = 400f;
                EditorUtility.SetDirty(t);
                polished++;
            }

            // Also ensure CameraLookController in SampleScene has scroll zoom serialized cleanly
            var clc = UnityEngine.Object.FindAnyObjectByType<CameraLookController>();
            if (clc != null)
            {
                SerializedObject so = new SerializedObject(clc);
                so.FindProperty("enableScrollZoom").boolValue = true;
                so.FindProperty("minDioramaDistance").floatValue = 13.5f;
                so.FindProperty("maxDioramaDistance").floatValue = 30.0f;
                so.FindProperty("scrollZoomStep").floatValue = 2.2f;
                so.FindProperty("zoomSmoothTime").floatValue = 0.14f;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(clc);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            sb.AppendLine($"  [TERRAIN] Smoothed & polished {polished} Terrain(s) in SampleScene.unity.");
        }

        private static void CreateMenuGameScene(StringBuilder sb)
        {
            string menuScenePath = "Assets/05_Scenes/MenuGame.unity";
            var menuScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Main Camera
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.06f, 0.05f, 1f);
            camGo.AddComponent<AudioListener>();

            // 2. EventSystem with New Input System UI Module
            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<UnityEngine.EventSystems.EventSystem>();
            esGo.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();

            // 3. MenuGameSceneController wired to Cutscreen_02.png (Sunrise Beach Oil Painting!)
            GameObject ctrlGo = new GameObject("MenuGame_Controller");
            var ctrl = ctrlGo.AddComponent<FindTheLover.UI.MenuGameSceneController>();
            Sprite bgSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/03_Art/Sprites/UI/Cutscene/Cutscreen_02.png");
            if (bgSprite != null)
            {
                SerializedObject so = new SerializedObject(ctrl);
                so.FindProperty("_backgroundArtwork").objectReferenceValue = bgSprite;
                so.FindProperty("_gameplaySceneName").stringValue = "Game";
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorSceneManager.SaveScene(menuScene, menuScenePath);
            sb.AppendLine($"  [SCENE] Created {menuScenePath} with Cutscreen_02.png background & InputSystem EventSystem.");
        }
    }
}
