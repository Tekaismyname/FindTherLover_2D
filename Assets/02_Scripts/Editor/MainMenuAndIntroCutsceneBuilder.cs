using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.UI;
using FindTheLover.UI;
using FindTheLover.UI.Data;

namespace FindTheLover.EditorTools
{
    /// <summary>
    /// One-click Editor Setup Builder installing:
    /// 1. Main Menu UI (MainMenu_Root.prefab) with Seed input/randomizer, New Survival, Continue, Controls Guide, Quit.
    /// 2. 4 English 16:9 Storyboard Panels & IntroCutscene_Data.asset.
    /// 3. Southern Intro Beach Spawn Point (0, 6.4, -90) + ProBuilder Shipwreck_Debris & Glowing Ancient_Rune_Tablet.
    /// 4. IntroCutscene_Root.prefab (Storyboard + Letterbox + Chapter Title Banner).
    /// </summary>
    public static class MainMenuAndIntroCutsceneBuilder
    {
        private const string CutsceneArtDir = "Assets/03_Art/Sprites/UI/Cutscene";
        private const string CutsceneDataPath = "Assets/01_Data/UI/IntroCutscene_Data.asset";
        private const string MainMenuPrefabPath = "Assets/04_Prefabs/UIs/MainMenu_Root.prefab";
        private const string CutscenePrefabPath = "Assets/04_Prefabs/UIs/IntroCutscene_Root.prefab";

        [MenuItem("Tools/Find The Lover/Setup Main Menu & 3-Part English Intro Cutscene")]
        public static string SetupMainMenuAndCutscene()
        {
            Directory.CreateDirectory(Path.GetFullPath("Assets/01_Data/UI"));
            Directory.CreateDirectory(Path.GetFullPath("Assets/04_Prefabs/UIs"));
            Directory.CreateDirectory(Path.GetFullPath("Assets/04_Prefabs/Environment/Architecture"));

            // 1. Import 4 Storyboard Panels & create IntroCutscene_Data.asset
            Sprite[] panels = ImportStoryboardSprites();
            IntroCutsceneDataSO cutsceneData = CreateOrUpdateCutsceneData(panels);

            // 2. Build Southern Intro Beach Spawn Point + ProBuilder Shipwreck Debris + Ancient Rune Tablet
            Transform beachSpawn = BuildIntroBeachPropsAndSpawn();

            // 3. Build Main Menu UI & Intro Cutscene UI inside HUD_Canvas
            BuildMainMenuUI();
            BuildIntroCutsceneUI(cutsceneData, beachSpawn);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorSceneManager.SaveOpenScenes();

            string msg = $"Main Menu + 3-Part English Intro Cutscene + Beach Spawn ({beachSpawn.position}) built cleanly!";
            Debug.Log($"<color=#FFD700><b>[MainMenuAndIntroCutsceneBuilder] {msg}</b></color>");
            return msg;
        }

        private static Sprite[] ImportStoryboardSprites()
        {
            var sprites = new Sprite[4];
            for (int i = 0; i < 4; i++)
            {
                string path = $"{CutsceneArtDir}/Intro_Panel_0{i + 1}.jpg";
                if (!File.Exists(Path.GetFullPath(path))) continue;

                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti != null)
                {
                    ti.textureType = TextureImporterType.Sprite;
                    ti.spriteImportMode = SpriteImportMode.Single;
                    ti.mipmapEnabled = false;
                    ti.textureCompression = TextureImporterCompression.CompressedHQ;
                    ti.SaveAndReimport();
                }
                sprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }
            return sprites;
        }

        private static IntroCutsceneDataSO CreateOrUpdateCutsceneData(Sprite[] panels)
        {
            IntroCutsceneDataSO data = AssetDatabase.LoadAssetAtPath<IntroCutsceneDataSO>(CutsceneDataPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<IntroCutsceneDataSO>();
                AssetDatabase.CreateAsset(data, CutsceneDataPath);
            }

            data.typewriterCharsPerSecond = 44f;
            data.kenBurnsMaxScale = 1.09f;
            data.beachSpawnPosition = new Vector3(0f, 6.4f, -90f);
            data.cameraStartOffset = new Vector3(-8.5f, 6.2f, -15.5f);
            data.cameraGlideDuration = 3.8f;
            data.chapterTitle = "DAY 1 — THE FORGOTTEN SHORE";
            data.initialObjective = "Follow the northern dirt path to reach the Campfire Sanctuary before nightfall.";
            data.bannerDisplayDuration = 4.8f;

            data.slides = new List<CutsceneSlideData>
            {
                new CutsceneSlideData
                {
                    artwork = panels[0],
                    slideTitle = "I.  THE FATEFUL STORM",
                    subtitleText = "A violent midnight tempest tore our vessel apart, swallowing our lantern light beneath towering violet waves...",
                    durationSeconds = 5.5f
                },
                new CutsceneSlideData
                {
                    artwork = panels[1],
                    slideTitle = "II.  WASHED ASHORE",
                    subtitleText = "At first light, Quene awakened alone upon the golden sands of a forgotten archipelago—with only broken timber where two once stood.",
                    durationSeconds = 5.8f
                },
                new CutsceneSlideData
                {
                    artwork = panels[2],
                    slideTitle = "III.  THE ANCIENT RUNE TABLET",
                    subtitleText = "Etched in glowing cyan stone stood a solemn prophecy: 'Endure twenty nights of darkness and rekindle the ancient flames to reunite what the sea divided.'",
                    durationSeconds = 6.2f
                },
                new CutsceneSlideData
                {
                    artwork = panels[3],
                    slideTitle = "IV.  OATH OF SURVIVAL",
                    subtitleText = "Raising a flicker of fire against the encroaching dusk, Quene stepped onto the forest trail. No night would keep them apart.",
                    durationSeconds = 5.8f
                }
            };

            EditorUtility.SetDirty(data);
            return data;
        }

        private static Transform BuildIntroBeachPropsAndSpawn()
        {
            GameObject group = GameObject.Find("Zone1_IntroBeach_Landmark");
            if (group != null) Object.DestroyImmediate(group);
            group = new GameObject("Zone1_IntroBeach_Landmark");

            Vector3 beachCenter = new Vector3(0f, 6.3f, -90f);
            Terrain t = FindTerrainCovering(beachCenter);
            if (t != null) beachCenter.y = t.SampleHeight(beachCenter) + t.transform.position.y;
            group.transform.position = beachCenter;

            // 1. Spawn Point Anchor on Southern Sandy Beach
            GameObject spawnObj = new GameObject("Intro_Beach_SpawnPoint");
            spawnObj.transform.SetParent(group.transform, false);
            spawnObj.transform.position = beachCenter + new Vector3(0f, 0.2f, 0f);

            // Materials (URP Lit)
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material woodMat = UpsertMaterial("Assets/03_Art/Materials/Items/Shipwreck_Wood_Mat.mat", urpLit, new Color(0.38f, 0.24f, 0.14f, 1f), metallic: 0.05f, smooth: 0.2f, emission: Color.black);
            Material stoneMat = UpsertMaterial("Assets/03_Art/Materials/Items/RuneTablet_Stone_Mat.mat", urpLit, new Color(0.28f, 0.31f, 0.36f, 1f), metallic: 0.1f, smooth: 0.25f, emission: Color.black);
            Material runeGlowMat = UpsertMaterial("Assets/03_Art/Materials/Items/RuneTablet_CyanGlow_Mat.mat", urpLit, new Color(0.18f, 0.90f, 1.0f, 1f), metallic: 0f, smooth: 0.8f, emission: new Color(0.15f, 0.85f, 1.0f, 1f) * 2.4f);

            // 2. ProBuilder Shipwreck Debris half-buried in sand to the west of Quene
            GameObject wreck = new GameObject("Shipwreck_Debris");
            wreck.transform.SetParent(group.transform, false);
            Vector3 wreckPos = beachCenter + new Vector3(-5.2f, 0f, -3.5f);
            if (t != null) wreckPos.y = t.SampleHeight(wreckPos) + t.transform.position.y;
            wreck.transform.position = wreckPos;
            wreck.transform.rotation = Quaternion.Euler(4f, 28f, -11f);

            CreatePBBlock("Hull_Base", wreck.transform, new Vector3(4.6f, 0.55f, 2.2f), new Vector3(0f, 0.2f, 0f), Vector3.zero, woodMat);
            CreatePBBlock("Hull_SideL", wreck.transform, new Vector3(4.4f, 1.15f, 0.22f), new Vector3(0f, 0.72f, 1.0f), new Vector3(18f, 0f, 0f), woodMat);
            CreatePBBlock("Hull_SideR", wreck.transform, new Vector3(3.6f, 0.95f, 0.22f), new Vector3(0.3f, 0.60f, -1.0f), new Vector3(-16f, 0f, 0f), woodMat);
            CreatePBBlock("Broken_Mast", wreck.transform, new Vector3(0.28f, 4.4f, 0.28f), new Vector3(-0.6f, 1.9f, 0.1f), new Vector3(12f, 0f, -34f), woodMat);
            CreatePBBlock("Scattered_Plank1", wreck.transform, new Vector3(2.2f, 0.12f, 0.42f), new Vector3(3.1f, 0.08f, 1.4f), new Vector3(0f, -22f, 2f), woodMat);
            CreatePBBlock("Scattered_Plank2", wreck.transform, new Vector3(1.8f, 0.12f, 0.38f), new Vector3(2.6f, 0.06f, -1.5f), new Vector3(0f, 38f, -2f), woodMat);
            wreck.AddComponent<BoxCollider>().size = new Vector3(4.8f, 1.6f, 2.5f);
            PrefabUtility.SaveAsPrefabAssetAndConnect(wreck, "Assets/04_Prefabs/Environment/Architecture/Shipwreck_Debris.prefab", InteractionMode.AutomatedAction);

            // 3. ProBuilder Ancient Rune Tablet standing beside the trail entrance to the east of Quene
            GameObject tablet = new GameObject("Ancient_Rune_Tablet");
            tablet.transform.SetParent(group.transform, false);
            Vector3 tabPos = beachCenter + new Vector3(4.4f, 0f, 3.8f);
            if (t != null) tabPos.y = t.SampleHeight(tabPos) + t.transform.position.y;
            tablet.transform.position = tabPos;
            tablet.transform.rotation = Quaternion.Euler(0f, -24f, 0f);

            CreatePBBlock("Tablet_Pedestal", tablet.transform, new Vector3(2.2f, 0.45f, 1.3f), new Vector3(0f, 0.22f, 0f), Vector3.zero, stoneMat);
            CreatePBBlock("Tablet_Slab", tablet.transform, new Vector3(1.55f, 3.4f, 0.42f), new Vector3(0f, 1.95f, 0f), Vector3.zero, stoneMat);
            CreatePBBlock("Tablet_Cap", tablet.transform, new Vector3(1.72f, 0.35f, 0.52f), new Vector3(0f, 3.65f, 0f), Vector3.zero, stoneMat);
            // Glowing cyan rune bands on front face
            CreatePBBlock("Rune_Glyph_Top", tablet.transform, new Vector3(0.95f, 0.18f, 0.48f), new Vector3(0f, 2.75f, 0f), Vector3.zero, runeGlowMat);
            CreatePBBlock("Rune_Glyph_Mid", tablet.transform, new Vector3(0.70f, 0.18f, 0.48f), new Vector3(0f, 2.15f, 0f), Vector3.zero, runeGlowMat);
            CreatePBBlock("Rune_Glyph_Bot", tablet.transform, new Vector3(0.85f, 0.18f, 0.48f), new Vector3(0f, 1.55f, 0f), Vector3.zero, runeGlowMat);

            GameObject glowLightObj = new GameObject("Tablet_CyanLight");
            glowLightObj.transform.SetParent(tablet.transform, false);
            glowLightObj.transform.localPosition = new Vector3(0f, 2.2f, -1.1f);
            Light l = glowLightObj.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.20f, 0.90f, 1.0f, 1f);
            l.intensity = 3.2f;
            l.range = 8.5f;

            BoxCollider tCol = tablet.AddComponent<BoxCollider>();
            tCol.center = new Vector3(0f, 1.8f, 0f);
            tCol.size = new Vector3(2.1f, 3.6f, 1.2f);
            PrefabUtility.SaveAsPrefabAssetAndConnect(tablet, "Assets/04_Prefabs/Environment/Architecture/Ancient_Rune_Tablet.prefab", InteractionMode.AutomatedAction);

            return spawnObj.transform;
        }

        private static void BuildMainMenuUI()
        {
            GameObject hudCanvas = GameObject.Find("HUD_Canvas");
            if (hudCanvas == null) return;

            Transform existing = hudCanvas.transform.Find("MainMenu_Root");
            if (existing != null) Object.DestroyImmediate(existing.gameObject);

            GameObject root = CreateUI("MainMenu_Root", hudCanvas.transform);
            Stretch(root.GetComponent<RectTransform>());

            GameObject panel = CreateUI("MenuBackdrop", root.transform);
            Stretch(panel.GetComponent<RectTransform>());
            panel.AddComponent<Image>().color = new Color(0.03f, 0.05f, 0.10f, 0.62f);

            // Center-Left Sleek Frosted Glass Title Card
            GameObject card = CreateUI("TitleCard", panel.transform);
            RectTransform cr = card.GetComponent<RectTransform>();
            cr.anchorMin = new Vector2(0.5f, 0.5f); cr.anchorMax = new Vector2(0.5f, 0.5f);
            cr.sizeDelta = new Vector2(540f, 520f);
            card.AddComponent<Image>().color = new Color(0.06f, 0.08f, 0.14f, 0.92f);

            // Gold accent top bar
            GameObject accent = CreateUI("GoldAccent", card.transform);
            RectTransform ar = accent.GetComponent<RectTransform>();
            ar.anchorMin = new Vector2(0f, 1f); ar.anchorMax = new Vector2(1f, 1f);
            ar.pivot = new Vector2(0.5f, 1f); ar.sizeDelta = new Vector2(0f, 5f);
            accent.AddComponent<Image>().color = new Color(1f, 0.82f, 0.28f, 1f);

            TextMeshProUGUI mainTitle = CreateTMP("GameTitle", card.transform, "FIND THE LOVER", 40f, FontStyles.Bold, new Color(1f, 0.86f, 0.34f, 1f));
            RectTransform mtr = mainTitle.GetComponent<RectTransform>();
            mtr.anchorMin = new Vector2(0f, 0.82f); mtr.anchorMax = new Vector2(1f, 0.96f);
            mtr.offsetMin = Vector2.zero; mtr.offsetMax = Vector2.zero;
            mainTitle.alignment = TextAlignmentOptions.Center;

            TextMeshProUGUI subTitle = CreateTMP("Subtitle", card.transform, "20-DAY SURVIVAL & ENVIRONMENTAL PUZZLE ADVENTURE", 13f, FontStyles.Bold, new Color(0.78f, 0.88f, 1f, 0.92f));
            RectTransform str = subTitle.GetComponent<RectTransform>();
            str.anchorMin = new Vector2(0.05f, 0.74f); str.anchorMax = new Vector2(0.95f, 0.82f);
            str.offsetMin = Vector2.zero; str.offsetMax = Vector2.zero;
            subTitle.alignment = TextAlignmentOptions.Center;

            // World Seed Input Row
            GameObject seedRow = CreateUI("SeedRow", card.transform);
            RectTransform srr = seedRow.GetComponent<RectTransform>();
            srr.anchorMin = new Vector2(0.5f, 0.5f); srr.anchorMax = new Vector2(0.5f, 0.5f);
            srr.anchoredPosition = new Vector2(0f, 92f);
            srr.sizeDelta = new Vector2(390f, 40f);

            TextMeshProUGUI seedLbl = CreateTMP("SeedLabel", seedRow.transform, "WORLD SEED:", 13f, FontStyles.Bold, new Color(0.85f, 0.90f, 0.98f, 1f));
            RectTransform slr = seedLbl.GetComponent<RectTransform>();
            slr.anchorMin = new Vector2(0f, 0f); slr.anchorMax = new Vector2(0.28f, 1f);
            slr.offsetMin = Vector2.zero; slr.offsetMax = Vector2.zero;
            seedLbl.alignment = TextAlignmentOptions.MidlineLeft;

            // TMP InputField for Seed
            GameObject inputObj = CreateUI("SeedInputField", seedRow.transform);
            RectTransform ifr = inputObj.GetComponent<RectTransform>();
            ifr.anchorMin = new Vector2(0.30f, 0.05f); ifr.anchorMax = new Vector2(0.76f, 0.95f);
            ifr.offsetMin = Vector2.zero; ifr.offsetMax = Vector2.zero;
            inputObj.AddComponent<Image>().color = new Color(0.12f, 0.15f, 0.24f, 1f);
            TMP_InputField seedInput = inputObj.AddComponent<TMP_InputField>();

            GameObject textArea = CreateUI("TextArea", inputObj.transform);
            Stretch(textArea.GetComponent<RectTransform>());
            textArea.AddComponent<RectMask2D>();
            TextMeshProUGUI inputText = CreateTMP("Text", textArea.transform, "20261119", 15f, FontStyles.Bold, Color.white);
            RectTransform itr = inputText.GetComponent<RectTransform>();
            itr.anchorMin = Vector2.zero; itr.anchorMax = Vector2.one;
            itr.offsetMin = new Vector2(10f, 0f); itr.offsetMax = new Vector2(-10f, 0f);
            inputText.alignment = TextAlignmentOptions.MidlineLeft;
            seedInput.textViewport = textArea.GetComponent<RectTransform>();
            seedInput.textComponent = inputText;
            seedInput.text = "20261119";

            Button rndBtn = CreateAnchoredButton("Btn_RandomSeed", seedRow.transform, "RANDOM", new Vector2(0.78f, 0.05f), new Vector2(1f, 0.95f), new Color(0.26f, 0.32f, 0.48f, 1f), 12f);

            // Main Action Buttons
            Button newBtn = CreateMenuButton("Btn_NewSurvival", card.transform, "NEW SURVIVAL", new Vector2(0f, 26f), new Color(0.16f, 0.62f, 0.36f, 1f), 390f, 50f);
            Button contBtn = CreateMenuButton("Btn_Continue", card.transform, "CONTINUE JOURNEY", new Vector2(0f, -34f), new Color(0.20f, 0.44f, 0.74f, 1f), 390f, 48f);
            Button ctrlBtn = CreateMenuButton("Btn_Controls", card.transform, "HOW TO PLAY  /  CONTROLS", new Vector2(0f, -94f), new Color(0.28f, 0.32f, 0.46f, 1f), 390f, 46f);
            Button quitBtn = CreateMenuButton("Btn_Quit", card.transform, "QUIT TO DESKTOP", new Vector2(0f, -154f), new Color(0.62f, 0.20f, 0.24f, 1f), 390f, 44f);

            TextMeshProUGUI footer = CreateTMP("FooterText", card.transform, "v1.0 Singleplayer Edition  |  Survive 20 Nights & Rekindle the Ancient Flames", 12f, FontStyles.Italic, new Color(0.72f, 0.78f, 0.88f, 0.85f));
            RectTransform fr = footer.GetComponent<RectTransform>();
            fr.anchorMin = new Vector2(0.04f, 0.02f); fr.anchorMax = new Vector2(0.96f, 0.10f);
            fr.offsetMin = Vector2.zero; fr.offsetMax = Vector2.zero;
            footer.alignment = TextAlignmentOptions.Center;

            // Controls Sub-Panel Overlay
            GameObject ctrlPanel = CreateUI("ControlsGuide_Panel", panel.transform);
            RectTransform cpr = ctrlPanel.GetComponent<RectTransform>();
            cpr.anchorMin = new Vector2(0.5f, 0.5f); cpr.anchorMax = new Vector2(0.5f, 0.5f);
            cpr.sizeDelta = new Vector2(560f, 460f);
            ctrlPanel.AddComponent<Image>().color = new Color(0.05f, 0.07f, 0.12f, 0.98f);

            TextMeshProUGUI cTitle = CreateTMP("CtrlTitle", ctrlPanel.transform, "SURVIVAL CONTROLS", 26f, FontStyles.Bold, new Color(1f, 0.86f, 0.32f, 1f));
            RectTransform ctr = cTitle.GetComponent<RectTransform>();
            ctr.anchorMin = new Vector2(0f, 0.84f); ctr.anchorMax = new Vector2(1f, 0.96f);
            ctr.offsetMin = Vector2.zero; ctr.offsetMax = Vector2.zero;
            cTitle.alignment = TextAlignmentOptions.Center;

            string controlsGuide =
                "<b>[W / A / S / D]</b>   Move Quene across the island\n" +
                "<b>[LEFT SHIFT]</b>       Sprint (triggers Blazing Dash Augment)\n" +
                "<b>[MOUSE X]</b>          Horizontal 360° Camera Orbit\n" +
                "<b>[LEFT CLICK]</b>      3-Hit Melee Combo / Chop Trees / Mine Rocks\n" +
                "<b>[1 / 2 / 3 / 4]</b>    Hotbar: Sword / Axe / Pickaxe / Torch\n" +
                "<b>[5]</b>                      Eat Red Berries (+25 HP)\n" +
                "<b>[C]</b>                      Open Blacksmith Crafting Forge (5 Tiers)\n" +
                "<b>[E]</b>                      Interact with Braziers, Levers & Altars\n" +
                "<b>[ESC]</b>                  Pause Menu & JSON Save / Load";

            TextMeshProUGUI cBody = CreateTMP("CtrlBody", ctrlPanel.transform, controlsGuide, 15f, FontStyles.Normal, new Color(0.92f, 0.95f, 1f, 1f));
            RectTransform cbr = cBody.GetComponent<RectTransform>();
            cbr.anchorMin = new Vector2(0.08f, 0.20f); cbr.anchorMax = new Vector2(0.92f, 0.82f);
            cbr.offsetMin = Vector2.zero; cbr.offsetMax = Vector2.zero;
            cBody.alignment = TextAlignmentOptions.MidlineLeft;

            Button closeCtrlBtn = CreateMenuButton("Btn_CloseControls", ctrlPanel.transform, "BACK TO MENU", new Vector2(0f, -182f), new Color(0.24f, 0.45f, 0.72f, 1f), 240f, 44f);
            ctrlPanel.SetActive(false);

            MainMenuModalUI menuUI = root.AddComponent<MainMenuModalUI>();
            SerializedObject mso = new SerializedObject(menuUI);
            mso.FindProperty("_showOnStart").boolValue = true;
            mso.FindProperty("_menuRootPanel").objectReferenceValue = panel;
            mso.FindProperty("_controlsPanel").objectReferenceValue = ctrlPanel;
            mso.FindProperty("_seedInputField").objectReferenceValue = seedInput;
            mso.FindProperty("_randomSeedButton").objectReferenceValue = rndBtn;
            mso.FindProperty("_newSurvivalButton").objectReferenceValue = newBtn;
            mso.FindProperty("_continueButton").objectReferenceValue = contBtn;
            mso.FindProperty("_continueButtonLabel").objectReferenceValue = contBtn.GetComponentInChildren<TextMeshProUGUI>();
            mso.FindProperty("_controlsButton").objectReferenceValue = ctrlBtn;
            mso.FindProperty("_closeControlsButton").objectReferenceValue = closeCtrlBtn;
            mso.FindProperty("_quitButton").objectReferenceValue = quitBtn;
            mso.FindProperty("_statusFooterText").objectReferenceValue = footer;
            mso.ApplyModifiedPropertiesWithoutUndo();

            if (!PrefabUtility.IsPartOfPrefabInstance(root))
            {
                PrefabUtility.SaveAsPrefabAssetAndConnect(root, MainMenuPrefabPath, InteractionMode.AutomatedAction);
            }
        }

        private static void BuildIntroCutsceneUI(IntroCutsceneDataSO data, Transform beachSpawn)
        {
            GameObject hudCanvas = GameObject.Find("HUD_Canvas");
            if (hudCanvas == null) return;

            Transform existing = hudCanvas.transform.Find("IntroCutscene_Root");
            if (existing != null) Object.DestroyImmediate(existing.gameObject);

            GameObject root = CreateUI("IntroCutscene_Root", hudCanvas.transform);
            Stretch(root.GetComponent<RectTransform>());

            // 1. Storyboard Panel Root
            GameObject sbRoot = CreateUI("Storyboard_Root", root.transform);
            Stretch(sbRoot.GetComponent<RectTransform>());
            sbRoot.AddComponent<Image>().color = Color.black;

            GameObject artMask = CreateUI("ArtworkViewport", sbRoot.transform);
            Stretch(artMask.GetComponent<RectTransform>());
            artMask.AddComponent<RectMask2D>();

            GameObject artObj = CreateUI("SlideArtwork", artMask.transform);
            Stretch(artObj.GetComponent<RectTransform>());
            Image artImg = artObj.AddComponent<Image>();
            artImg.preserveAspect = false;
            artImg.color = Color.white;

            // Bottom Cinematic Subtitle Strip
            GameObject subBar = CreateUI("SubtitleBar", sbRoot.transform);
            RectTransform sbr = subBar.GetComponent<RectTransform>();
            sbr.anchorMin = new Vector2(0f, 0f); sbr.anchorMax = new Vector2(1f, 0.25f);
            sbr.offsetMin = Vector2.zero; sbr.offsetMax = Vector2.zero;
            subBar.AddComponent<Image>().color = new Color(0.02f, 0.03f, 0.06f, 0.86f);

            TextMeshProUGUI sTitle = CreateTMP("SlideTitle", subBar.transform, "I. THE FATEFUL STORM", 20f, FontStyles.Bold, new Color(1f, 0.86f, 0.34f, 1f));
            RectTransform sttr = sTitle.GetComponent<RectTransform>();
            sttr.anchorMin = new Vector2(0.08f, 0.66f); sttr.anchorMax = new Vector2(0.78f, 0.94f);
            sttr.offsetMin = Vector2.zero; sttr.offsetMax = Vector2.zero;
            sTitle.alignment = TextAlignmentOptions.MidlineLeft;

            TextMeshProUGUI sSub = CreateTMP("SubtitleText", subBar.transform, "", 19f, FontStyles.Normal, new Color(0.95f, 0.96f, 1f, 1f));
            RectTransform ssubr = sSub.GetComponent<RectTransform>();
            ssubr.anchorMin = new Vector2(0.08f, 0.14f); ssubr.anchorMax = new Vector2(0.84f, 0.66f);
            ssubr.offsetMin = Vector2.zero; ssubr.offsetMax = Vector2.zero;
            sSub.alignment = TextAlignmentOptions.TopLeft;

            TextMeshProUGUI sCounter = CreateTMP("SlideCounter", sbRoot.transform, "CHAPTER PROLOGUE (1/4)  |  [SPACE] NEXT  •  [ESC] SKIP", 13f, FontStyles.Bold, new Color(0.85f, 0.90f, 1f, 0.85f));
            RectTransform scr = sCounter.GetComponent<RectTransform>();
            scr.anchorMin = new Vector2(0.04f, 0.92f); scr.anchorMax = new Vector2(0.75f, 0.98f);
            scr.offsetMin = Vector2.zero; scr.offsetMax = Vector2.zero;
            sCounter.alignment = TextAlignmentOptions.MidlineLeft;

            Button skipBtn = CreateAnchoredButton("Btn_SkipCutscene", subBar.transform, "SKIP  [ESC]", new Vector2(0.86f, 0.25f), new Vector2(0.97f, 0.72f), new Color(0.24f, 0.28f, 0.38f, 0.92f), 14f);
            sbRoot.SetActive(false);

            // 2. Cinematic Letterbox Bars (Top & Bottom 11%)
            GameObject lbRoot = CreateUI("Letterbox_Root", root.transform);
            Stretch(lbRoot.GetComponent<RectTransform>());
            GameObject topBar = CreateUI("TopBar", lbRoot.transform);
            RectTransform tbr = topBar.GetComponent<RectTransform>();
            tbr.anchorMin = new Vector2(0f, 0.89f); tbr.anchorMax = Vector2.one;
            tbr.offsetMin = Vector2.zero; tbr.offsetMax = Vector2.zero;
            topBar.AddComponent<Image>().color = Color.black;

            GameObject botBar = CreateUI("BottomBar", lbRoot.transform);
            RectTransform bbr = botBar.GetComponent<RectTransform>();
            bbr.anchorMin = Vector2.zero; bbr.anchorMax = new Vector2(1f, 0.11f);
            bbr.offsetMin = Vector2.zero; bbr.offsetMax = Vector2.zero;
            botBar.AddComponent<Image>().color = Color.black;
            lbRoot.SetActive(false);

            // 3. Chapter Title Banner (Gameplay Handover)
            GameObject chRoot = CreateUI("ChapterBanner_Root", root.transform);
            RectTransform chr = chRoot.GetComponent<RectTransform>();
            chr.anchorMin = new Vector2(0.5f, 0.72f); chr.anchorMax = new Vector2(0.5f, 0.72f);
            chr.sizeDelta = new Vector2(720f, 108f);
            chRoot.AddComponent<Image>().color = new Color(0.04f, 0.06f, 0.11f, 0.78f);
            CanvasGroup chGroup = chRoot.AddComponent<CanvasGroup>();

            TextMeshProUGUI chTitle = CreateTMP("ChapterTitle", chRoot.transform, "DAY 1 — THE FORGOTTEN SHORE", 28f, FontStyles.Bold, new Color(1f, 0.86f, 0.32f, 1f));
            RectTransform chtr = chTitle.GetComponent<RectTransform>();
            chtr.anchorMin = new Vector2(0f, 0.45f); chtr.anchorMax = Vector2.one;
            chtr.offsetMin = Vector2.zero; chtr.offsetMax = Vector2.zero;
            chTitle.alignment = TextAlignmentOptions.Center;

            TextMeshProUGUI chObj = CreateTMP("ChapterObjective", chRoot.transform, "Follow the northern dirt path to reach the Campfire Sanctuary before nightfall.", 15f, FontStyles.Italic, new Color(0.90f, 0.94f, 1f, 0.95f));
            RectTransform chor = chObj.GetComponent<RectTransform>();
            chor.anchorMin = Vector2.zero; chor.anchorMax = new Vector2(1f, 0.46f);
            chor.offsetMin = Vector2.zero; chor.offsetMax = Vector2.zero;
            chObj.alignment = TextAlignmentOptions.Center;
            chRoot.SetActive(false);

            // 4. Black Crossfade Overlay
            GameObject fadeObj = CreateUI("FadeOverlay", root.transform);
            Stretch(fadeObj.GetComponent<RectTransform>());
            Image fadeImg = fadeObj.AddComponent<Image>();
            fadeImg.color = Color.black;
            fadeImg.raycastTarget = false;
            CanvasGroup fadeGroup = fadeObj.AddComponent<CanvasGroup>();
            fadeGroup.alpha = 0f;
            fadeGroup.blocksRaycasts = false;

            IntroCutsceneController ctrl = root.AddComponent<IntroCutsceneController>();
            SerializedObject cso = new SerializedObject(ctrl);
            cso.FindProperty("_cutsceneData").objectReferenceValue = data;
            cso.FindProperty("_introBeachSpawnPoint").objectReferenceValue = beachSpawn;
            cso.FindProperty("_storyboardRoot").objectReferenceValue = sbRoot;
            cso.FindProperty("_slideArtworkImage").objectReferenceValue = artImg;
            cso.FindProperty("_slideTitleText").objectReferenceValue = sTitle;
            cso.FindProperty("_subtitleText").objectReferenceValue = sSub;
            cso.FindProperty("_slideCounterText").objectReferenceValue = sCounter;
            cso.FindProperty("_skipButton").objectReferenceValue = skipBtn;
            cso.FindProperty("_fadeOverlayGroup").objectReferenceValue = fadeGroup;
            cso.FindProperty("_letterboxRoot").objectReferenceValue = lbRoot;
            cso.FindProperty("_chapterBannerRoot").objectReferenceValue = chRoot;
            cso.FindProperty("_chapterBannerGroup").objectReferenceValue = chGroup;
            cso.FindProperty("_chapterTitleText").objectReferenceValue = chTitle;
            cso.FindProperty("_chapterObjectiveText").objectReferenceValue = chObj;
            cso.ApplyModifiedPropertiesWithoutUndo();

            if (!PrefabUtility.IsPartOfPrefabInstance(root))
            {
                PrefabUtility.SaveAsPrefabAssetAndConnect(root, CutscenePrefabPath, InteractionMode.AutomatedAction);
            }
        }

        private static Terrain FindTerrainCovering(Vector3 worldPos)
        {
            foreach (Terrain t in Terrain.activeTerrains)
            {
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

        private static Material UpsertMaterial(string path, Shader shader, Color baseCol, float metallic, float smooth, Color emission)
        {
            Directory.CreateDirectory(Path.GetFullPath(Path.GetDirectoryName(path)));
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", baseCol);
            mat.SetColor("_Color", baseCol);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smooth);
            if (emission.maxColorComponent > 0.01f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void CreatePBBlock(string name, Transform parent, Vector3 size, Vector3 localPos, Vector3 localEuler, Material mat)
        {
            ProBuilderMesh pb = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
            pb.gameObject.name = name;
            pb.transform.SetParent(parent, false);
            pb.transform.localPosition = localPos;
            pb.transform.localRotation = Quaternion.Euler(localEuler);
            MeshRenderer mr = pb.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;
        }

        private static Button CreateMenuButton(string name, Transform parent, string label, Vector2 anchoredPos, Color bgColor, float width, float height)
        {
            GameObject btnObj = CreateUI(name, parent);
            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f); rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(width, height);
            btnObj.AddComponent<Image>().color = bgColor;
            Button btn = btnObj.AddComponent<Button>();
            TextMeshProUGUI txt = CreateTMP("Label", btnObj.transform, label, 17f, FontStyles.Bold, Color.white);
            Stretch(txt.GetComponent<RectTransform>());
            txt.alignment = TextAlignmentOptions.Center;
            return btn;
        }

        private static Button CreateAnchoredButton(string name, Transform parent, string label, Vector2 anchorMin, Vector2 anchorMax, Color bgColor, float fontSize)
        {
            GameObject btnObj = CreateUI(name, parent);
            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            btnObj.AddComponent<Image>().color = bgColor;
            Button btn = btnObj.AddComponent<Button>();
            TextMeshProUGUI txt = CreateTMP("Label", btnObj.transform, label, fontSize, FontStyles.Bold, Color.white);
            Stretch(txt.GetComponent<RectTransform>());
            txt.alignment = TextAlignmentOptions.Center;
            return btn;
        }

        private static GameObject CreateUI(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static TextMeshProUGUI CreateTMP(string name, Transform parent, string text, float size, FontStyles style, Color col)
        {
            GameObject go = CreateUI(name, parent);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = col;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
        }
    }
}
