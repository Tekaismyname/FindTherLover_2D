using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using FindTheLover.Environment;
using FindTheLover.UI;
using FindTheLover.UI.Data;

namespace FindTheLover.EditorTools
{
    /// <summary>
    /// Editor Tool: Bakes the complete MenuGame_Canvas directly as real Edit-Mode GameObjects in MenuGame.unity
    /// (with optimal raycastTarget culling and 9-slice rustic Wood-Brass assets) AND strips redundant leftovers
    /// (MainMenu_Root, legacy WoodCounter/InventoryHUD, inactive trees) from Game.unity!
    /// </summary>
    public static class SceneCleanupAndMenuBakerTool
    {
        private const string MenuScenePath = "Assets/05_Scenes/MenuGame.unity";
        private const string GameScenePath = "Assets/05_Scenes/Game.unity";
        private const string BgSpritePath = "Assets/03_Art/Sprites/UI/Cutscene/Cutscreen_02.png";
        private const string ThemeCatalogPath = "Assets/Resources/HUD_Theme_Catalog.asset";

        [MenuItem("Tools/Find The Lover/Bake Edit-Mode MenuGame_Canvas & Clean Game.unity")]
        public static void BakeMenuAndCleanGameScene()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== MENUGAME EDIT-MODE BAKER & GAME.UNITY CLEANUP ===");

            CleanGameScene(sb);
            BakeEditModeMenuScene(sb);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MenuScenePath, true),
                new EditorBuildSettingsScene(GameScenePath, true)
            };
            sb.AppendLine("Updated EditorBuildSettings -> [0: MenuGame.unity, 1: Game.unity].");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"<color=#55FFDD><b>[SceneCleanupAndMenuBakerTool]</b>\n{sb}</color>");
        }

        private static void CleanGameScene(StringBuilder sb)
        {
            var scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                sb.AppendLine($"  [WARN] Could not open {GameScenePath}");
                return;
            }

            int removedObjects = 0;

            // 1. Remove redundant MainMenu_Root (now lives exclusively in MenuGame.unity!)
            MainMenuModalUI[] oldMenus = UnityEngine.Object.FindObjectsByType<MainMenuModalUI>(FindObjectsInactive.Include);
            for (int i = 0; i < oldMenus.Length; i++)
            {
                if (oldMenus[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(oldMenus[i].gameObject);
                    removedObjects++;
                }
            }
            GameObject strayMainMenu = GameObject.Find("MainMenu_Root");
            if (strayMainMenu != null)
            {
                UnityEngine.Object.DestroyImmediate(strayMainMenu);
                removedObjects++;
            }

            // 2. Remove obsolete legacy HUD objects (WoodCounter / InventoryHUD)
            string[] legacyNames = { "WoodCounter", "InventoryHUD", "HUDInventory" };
            for (int i = 0; i < legacyNames.Length; i++)
            {
                GameObject leg = GameObject.Find(legacyNames[i]);
                if (leg != null)
                {
                    UnityEngine.Object.DestroyImmediate(leg);
                    removedObjects++;
                }
            }
            HUDInventoryView[] legacyViews = UnityEngine.Object.FindObjectsByType<HUDInventoryView>(FindObjectsInactive.Include);
            for (int i = 0; i < legacyViews.Length; i++)
            {
                if (legacyViews[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(legacyViews[i].gameObject);
                    removedObjects++;
                }
            }

            // 3. Permanently purge inactive clumped ResourceNode trees (saves scene file size & startup RAM!)
            int purgedTrees = 0;
            ResourceNode[] allNodes = UnityEngine.Object.FindObjectsByType<ResourceNode>(FindObjectsInactive.Include);
            for (int i = 0; i < allNodes.Length; i++)
            {
                if (allNodes[i] != null && !allNodes[i].gameObject.activeSelf)
                {
                    UnityEngine.Object.DestroyImmediate(allNodes[i].gameObject);
                    purgedTrees++;
                }
            }

            // 4. Ensure lightweight GameSceneEntryController exists to consume MenuGame launch intent
            GameSceneEntryController entry = UnityEngine.Object.FindAnyObjectByType<GameSceneEntryController>(FindObjectsInactive.Include);
            if (entry == null)
            {
                GameObject entryGo = new GameObject("GameSceneEntry_Controller");
                entryGo.AddComponent<GameSceneEntryController>();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            sb.AppendLine($"  [GAME.UNITY] Removed {removedObjects} redundant UI objects (MainMenu_Root & legacy HUD), purged {purgedTrees} inactive trees, ensured GameSceneEntry_Controller.");
        }

        private static void BakeEditModeMenuScene(StringBuilder sb)
        {
            var menuScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            HUDThemeCatalogSO theme = AssetDatabase.LoadAssetAtPath<HUDThemeCatalogSO>(ThemeCatalogPath);
            Sprite bgSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BgSpritePath);
            Color goldText = theme != null ? theme.warmGoldText : new Color(1f, 0.88f, 0.48f, 1f);

            // 1. Main Camera (lightweight 2D UI backdrop camera — zero unnecessary 3D rendering overhead)
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.05f, 0.04f, 1f);
            cam.cullingMask = 0; // MenuGame_Canvas is ScreenSpaceOverlay -> zero 3D scene draw calls!
            camGo.AddComponent<AudioListener>();

            // 2. EventSystem (New Input System)
            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            // 3. Real Edit-Mode MenuGame_Canvas (1920x1080 ScaleWithScreenSize, Match=0.5)
            GameObject canvasGo = new GameObject("MenuGame_Canvas", typeof(RectTransform));
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // 3a. Cutscreen_02.png Full-Screen Oil-Painted Background (raycastTarget=false!)
            GameObject bgGo = new GameObject("Cutscreen_Background", typeof(RectTransform));
            bgGo.transform.SetParent(canvasGo.transform, false);
            RectTransform bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            Image bgImg = bgGo.AddComponent<Image>();
            bgImg.sprite = bgSprite;
            bgImg.preserveAspect = false;
            bgImg.color = Color.white;
            bgImg.raycastTarget = false;

            // 3b. Subtle Right-Half Scrim (keeps Quene on left beach bright & crisp!)
            GameObject scrimGo = new GameObject("RightPanel_Scrim", typeof(RectTransform));
            scrimGo.transform.SetParent(canvasGo.transform, false);
            RectTransform scRt = scrimGo.GetComponent<RectTransform>();
            scRt.anchorMin = new Vector2(0.54f, 0f);
            scRt.anchorMax = Vector2.one;
            scRt.offsetMin = Vector2.zero;
            scRt.offsetMax = Vector2.zero;
            Image scImg = scrimGo.AddComponent<Image>();
            scImg.color = new Color(0.05f, 0.04f, 0.03f, 0.40f);
            scImg.raycastTarget = false;

            // 3c. Handcrafted Rustic Wood-Brass Menu Card (Docked Right)
            GameObject cardGo = new GameObject("MainMenu_WoodCard", typeof(RectTransform));
            cardGo.transform.SetParent(canvasGo.transform, false);
            RectTransform cardRt = cardGo.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(1f, 0.5f);
            cardRt.anchorMax = new Vector2(1f, 0.5f);
            cardRt.pivot = new Vector2(1f, 0.5f);
            cardRt.anchoredPosition = new Vector2(-108f, 0f);
            cardRt.sizeDelta = new Vector2(490f, 610f);
            Image cardImg = cardGo.AddComponent<Image>();
            ApplySliced(cardImg, theme != null ? theme.panelWoodFrame : null, new Color(1f, 1f, 1f, 0.96f), new Color(0.18f, 0.12f, 0.09f, 0.95f));
            cardImg.raycastTarget = false;

            CreateBakedText("GameTitle", cardGo.transform, "FIND THE LOVER", 40f, FontStyles.Bold, goldText,
                new Vector2(0f, 224f), new Vector2(430f, 56f), TextAlignmentOptions.Center);
            CreateBakedText("Subtitle", cardGo.transform, "2.5D Island Survival  •  v1.0", 15f, FontStyles.Italic,
                new Color(0.95f, 0.90f, 0.78f, 0.92f), new Vector2(0f, 178f), new Vector2(420f, 28f), TextAlignmentOptions.Center);

            // Seed Input Row
            CreateBakedText("SeedLabel", cardGo.transform, "WORLD SEED", 12.5f, FontStyles.Bold,
                new Color(0.95f, 0.86f, 0.64f, 0.95f), new Vector2(-132f, 122f), new Vector2(140f, 24f), TextAlignmentOptions.MidlineLeft);

            GameObject seedBox = new GameObject("SeedInput", typeof(RectTransform));
            seedBox.transform.SetParent(cardGo.transform, false);
            seedBox.GetComponent<RectTransform>().anchoredPosition = new Vector2(-42f, 86f);
            seedBox.GetComponent<RectTransform>().sizeDelta = new Vector2(316f, 44f);
            Image seedImg = seedBox.AddComponent<Image>();
            ApplySliced(seedImg, theme != null ? theme.slotCarvedWood : null, Color.white, new Color(0.16f, 0.11f, 0.08f, 0.96f));

            GameObject textArea = new GameObject("TextArea", typeof(RectTransform));
            textArea.transform.SetParent(seedBox.transform, false);
            RectTransform taRt = textArea.GetComponent<RectTransform>();
            taRt.anchorMin = Vector2.zero;
            taRt.anchorMax = Vector2.one;
            taRt.offsetMin = new Vector2(14f, 6f);
            taRt.offsetMax = new Vector2(-14f, -6f);

            GameObject inputTxtGo = new GameObject("Text", typeof(RectTransform));
            inputTxtGo.transform.SetParent(textArea.transform, false);
            RectTransform itRt = inputTxtGo.GetComponent<RectTransform>();
            itRt.anchorMin = Vector2.zero;
            itRt.anchorMax = Vector2.one;
            itRt.offsetMin = Vector2.zero;
            itRt.offsetMax = Vector2.zero;
            TextMeshProUGUI inputTmp = inputTxtGo.AddComponent<TextMeshProUGUI>();
            inputTmp.fontSize = 18f;
            inputTmp.fontStyle = FontStyles.Bold;
            inputTmp.color = new Color(1f, 0.96f, 0.86f, 1f);
            inputTmp.alignment = TextAlignmentOptions.MidlineLeft;
            inputTmp.raycastTarget = false;

            TMP_InputField seedInput = seedBox.AddComponent<TMP_InputField>();
            seedInput.textViewport = taRt;
            seedInput.textComponent = inputTmp;
            seedInput.text = "20261119";

            Button rndBtn = CreateBakedButton(cardGo.transform, "RndSeedBtn", "RND", new Vector2(162f, 86f), new Vector2(76f, 44f),
                theme, new Color(1f, 0.90f, 0.68f, 1f), out _);

            // 4 Primary Action Buttons
            Button newBtn = CreateBakedButton(cardGo.transform, "NewSurvivalBtn", "NEW SURVIVAL", new Vector2(0f, 12f), new Vector2(400f, 58f),
                theme, new Color(0.74f, 1.0f, 0.78f, 1f), out _);
            Button contBtn = CreateBakedButton(cardGo.transform, "ContinueBtn", "CONTINUE", new Vector2(0f, -62f), new Vector2(400f, 54f),
                theme, new Color(1.0f, 0.94f, 0.76f, 1f), out TextMeshProUGUI contLbl);
            Button setBtn = CreateBakedButton(cardGo.transform, "SettingsBtn", "SETTINGS", new Vector2(0f, -134f), new Vector2(400f, 52f),
                theme, new Color(0.84f, 0.92f, 1.0f, 1f), out _);
            Button quitBtn = CreateBakedButton(cardGo.transform, "QuitBtn", "QUIT", new Vector2(0f, -204f), new Vector2(400f, 48f),
                theme, new Color(1.0f, 0.74f, 0.70f, 1f), out _);

            TextMeshProUGUI statusTxt = CreateBakedText("FooterStatus", cardGo.transform, "Survive 20 Nights & Rekindle the Ancient Flames",
                12.5f, FontStyles.Normal, new Color(0.88f, 0.82f, 0.70f, 0.85f),
                new Vector2(0f, -262f), new Vector2(430f, 26f), TextAlignmentOptions.Center);

            // 4. Attach & Wire MenuGameSceneController directly onto MenuGame_Canvas!
            var ctrl = canvasGo.AddComponent<MenuGameSceneController>();
            SerializedObject so = new SerializedObject(ctrl);
            so.FindProperty("_gameplaySceneName").stringValue = "Game";
            so.FindProperty("_defaultWorldSeed").intValue = 20261119;
            so.FindProperty("_backgroundRect").objectReferenceValue = bgRt;
            so.FindProperty("_seedInput").objectReferenceValue = seedInput;
            so.FindProperty("_randomSeedButton").objectReferenceValue = rndBtn;
            so.FindProperty("_newSurvivalButton").objectReferenceValue = newBtn;
            so.FindProperty("_continueButton").objectReferenceValue = contBtn;
            so.FindProperty("_continueLabel").objectReferenceValue = contLbl;
            so.FindProperty("_settingsButton").objectReferenceValue = setBtn;
            so.FindProperty("_quitButton").objectReferenceValue = quitBtn;
            so.FindProperty("_statusText").objectReferenceValue = statusTxt;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(menuScene, MenuScenePath);
            sb.AppendLine($"  [MENUGAME.UNITY] Baked full Edit-Mode MenuGame_Canvas (cullingMask=0, optimal raycastTarget, serialized Inspector refs) -> {MenuScenePath}");
        }

        private static void ApplySliced(Image img, Sprite sp, Color spriteTint, Color fallbackTint)
        {
            if (sp != null)
            {
                img.sprite = sp;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1f;
                img.color = spriteTint;
            }
            else
            {
                img.color = fallbackTint;
            }
        }

        private static TextMeshProUGUI CreateBakedText(string name, Transform parent, string text, float size, FontStyles style, Color color, Vector2 pos, Vector2 dims, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = dims;
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static Button CreateBakedButton(Transform parent, string name, string label, Vector2 pos, Vector2 size, HUDThemeCatalogSO theme, Color tint, out TextMeshProUGUI labelOut)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Image img = go.AddComponent<Image>();
            ApplySliced(img, theme != null ? theme.buttonOakBrass : null, tint, tint * 0.45f);
            Button btn = go.AddComponent<Button>();
            labelOut = CreateBakedText("Label", go.transform, label, 17f, FontStyles.Bold, Color.white, Vector2.zero, size, TextAlignmentOptions.Center);
            return btn;
        }
    }
}
