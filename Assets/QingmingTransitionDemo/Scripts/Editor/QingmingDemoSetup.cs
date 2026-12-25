using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace QingmingTransitionDemo.EditorTools
{
    /// <summary>
    /// One-click Editor builder for the 《清明上河图·虹桥》 2D/3D bidirectional transition prototype.
    /// Menu: Tools / Qingming Demo / Build Transition Demo Scene
    /// </summary>
    public static class QingmingDemoSetup
    {
        private const string RootFolder = "Assets/QingmingTransitionDemo";
        private const string GeneratedFolder = RootFolder + "/Generated";
        private const string ScenePath = GeneratedFolder + "/QingmingTransitionDemo.unity";
        private const string VolumeProfilePath = GeneratedFolder + "/SilkScrollVolumeProfile.asset";

        private const float ScrollWidth = 4320f;
        private const float ScrollHeight = 1080f;

        private const float BridgeHalfSpan = 11.0f;
        private const float BridgeHalfWidth = 2.6f;
        private const float BankTopY = 1.2f;
        private const float BridgeRise = 3.0f;

        [MenuItem("Tools/Qingming Demo/Build Transition Demo Scene")]
        public static void BuildTransitionDemoScene()
        {
            EnsureFolder(RootFolder);
            EnsureFolder(GeneratedFolder);

            // 1. Generate and import procedural PNG assets
            Sprite scrollSprite = SaveAndImportSprite(
                ProceduralArtGenerator.GeneratePlaceholderScrollTexture(2048, 512),
                GeneratedFolder + "/PlaceholderScroll_4x1.png",
                maxSize: 4096);

            Texture2D silkGrainTex = SaveAndImportTexture(
                ProceduralArtGenerator.GenerateSilkGrainTexture(256),
                GeneratedFolder + "/SilkGrain_Seamless.png",
                wrapMode: TextureWrapMode.Repeat);

            Sprite peacefulBoatSprite = SaveAndImportSprite(
                ProceduralArtGenerator.GeneratePeacefulPatchTexture(0, 256),
                GeneratedFolder + "/Peaceful_Boat.png",
                maxSize: 512);
            Sprite peacefulBridgeSprite = SaveAndImportSprite(
                ProceduralArtGenerator.GeneratePeacefulPatchTexture(1, 256),
                GeneratedFolder + "/Peaceful_BridgeTop.png",
                maxSize: 512);
            Sprite peacefulSlopeSprite = SaveAndImportSprite(
                ProceduralArtGenerator.GeneratePeacefulPatchTexture(2, 256),
                GeneratedFolder + "/Peaceful_SlopeCart.png",
                maxSize: 512);

            Sprite hotspotGlowSprite = SaveAndImportSprite(
                ProceduralArtGenerator.GenerateHotspotGlowTexture(128),
                GeneratedFolder + "/Hotspot_Glow.png",
                maxSize: 256);

            Sprite sealSprite = SaveAndImportSprite(
                ProceduralArtGenerator.GenerateSealTexture(128),
                GeneratedFolder + "/Seal_An.png",
                maxSize: 256);

            // 2. Create and save UI Shader materials + matte URP graybox materials
            Material inkMat = CreateOrUpdateUIMaterial(
                GeneratedFolder + "/Mat_UI_InkWashTransition.mat",
                "UI/InkWashTransition",
                m =>
                {
                    m.SetFloat("_Progress", 0f);
                    m.SetVector("_OriginUV", new Vector4(0.5f, 0.5f, 0f, 0f));
                    m.SetColor("_InkColor", HexColor("#2B2826"));
                    m.SetColor("_EdgeColor", HexColor("#B8A37E"));
                    m.SetFloat("_NoiseScale", 6.5f);
                    m.SetFloat("_EdgeSoftness", 0.12f);
                    m.SetFloat("_AspectRatio", 16f / 9f);
                });

            Material rippleMat = CreateOrUpdateUIMaterial(
                GeneratedFolder + "/Mat_UI_RippleLayerSwap.mat",
                "UI/RippleLayerSwap",
                m =>
                {
                    m.SetFloat("_RevealProgress", 0f);
                    m.SetVector("_CenterUV", new Vector4(0.5f, 0.5f, 0f, 0f));
                    m.SetColor("_RippleColor", new Color(0.36f, 0.31f, 0.25f, 0.85f));
                    m.SetFloat("_RippleWidth", 0.10f);
                    m.SetFloat("_NoiseScale", 7.0f);
                    m.SetFloat("_Softness", 0.08f);
                });

            Dictionary<string, Material> mats = CreateMatteGrayboxMaterials();

            // 3. Create URP Global Volume Profile
            VolumeProfile volumeProfile = CreateOrUpdateVolumeProfile(VolumeProfilePath);

            // 4. Build empty single scene containing both 2D Scroll UI and 3D Rainbow Bridge graybox
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Font builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Lighting & silk-scroll atmospheric fog
            SetupLightingAndFog();

            // Global Volume (Layer 0 Default, isGlobal = true)
            GameObject volumeGO = new GameObject("GlobalVolume");
            volumeGO.layer = 0;
            Volume volume = volumeGO.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1f;
            volume.sharedProfile = volumeProfile;

            // 3D World Root (replaceable with formal FBX later)
            GameObject worldRoot = new GameObject("World3D_Root");
            BuildRiverAndBanks(worldRoot.transform, mats);
            BuildRainbowBridge(worldRoot.transform, mats);
            BuildRiverfrontShopsAndTrees(worldRoot.transform, mats);
            BuildCrisisVignettes(worldRoot.transform, mats);
            BuildBoundaryColliders(worldRoot.transform);

            // Spawn & Look Targets
            Transform spawnsRoot = new GameObject("SpawnPoints").transform;
            spawnsRoot.SetParent(worldRoot.transform, false);

            Transform spawnBoat = CreateMarker(spawnsRoot, "Spawn_Boat", new Vector3(13.0f, BankTopY, 12.2f));
            Transform lookBoat = CreateMarker(spawnsRoot, "Look_Boat", new Vector3(6.2f, 2.25f, 8.2f));

            Transform spawnBridge = CreateMarker(spawnsRoot, "Spawn_BridgeTop", new Vector3(4.4f, BridgeDeckY(4.4f), 0.0f));
            Transform lookBridge = CreateMarker(spawnsRoot, "Look_BridgeTop", new Vector3(-0.3f, BridgeRise + BankTopY + 1.15f, 0.0f));

            Transform spawnSlope = CreateMarker(spawnsRoot, "Spawn_SlopeCart", new Vector3(-13.2f, BankTopY, 0.6f));
            Transform lookSlope = CreateMarker(spawnsRoot, "Look_SlopeCart", new Vector3(-6.4f, BridgeDeckY(-6.4f) + 1.0f, -0.2f));

            // Player Rig (CharacterController + 3D Camera)
            GameObject playerRig = new GameObject("PlayerRig");
            playerRig.transform.position = spawnBridge.position;
            CharacterController cc = playerRig.AddComponent<CharacterController>();
            cc.height = 1.75f;
            cc.radius = 0.34f;
            cc.center = new Vector3(0f, 0.875f, 0f);
            cc.slopeLimit = 50f;
            cc.stepOffset = 0.45f;
            SimpleFirstPersonController fpsController = playerRig.AddComponent<SimpleFirstPersonController>();

            GameObject cameraPivot = new GameObject("CameraPivot");
            cameraPivot.transform.SetParent(playerRig.transform, false);
            cameraPivot.transform.localPosition = new Vector3(0f, 1.6f, 0f);

            GameObject cam3DGO = new GameObject("Main Camera");
            cam3DGO.tag = "MainCamera";
            cam3DGO.transform.SetParent(cameraPivot.transform, false);
            Camera camera3D = cam3DGO.AddComponent<Camera>();
            camera3D.clearFlags = CameraClearFlags.SolidColor;
            camera3D.backgroundColor = HexColor("#DED3BD");
            camera3D.nearClipPlane = 0.1f;
            camera3D.farClipPlane = 220f;
            camera3D.fieldOfView = 58f;
            UniversalAdditionalCameraData cam3DData = cam3DGO.AddComponent<UniversalAdditionalCameraData>();
            cam3DData.renderPostProcessing = true;
            cam3DData.volumeLayerMask = ~0;
            cam3DData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            AudioListener listener3D = cam3DGO.AddComponent<AudioListener>();
            camera3D.enabled = false;
            listener3D.enabled = false;

            WireSerialized(fpsController, so =>
            {
                SetRef(so, "cameraPivot", cameraPivot.transform);
                SetRef(so, "playerCamera", camera3D);
            });

            // 2D Backdrop Camera (so screen always clears cleanly to warm silk during 2D mode)
            GameObject cam2DGO = new GameObject("ScrollBackdropCamera");
            Camera scrollBackdropCam = cam2DGO.AddComponent<Camera>();
            scrollBackdropCam.clearFlags = CameraClearFlags.SolidColor;
            scrollBackdropCam.backgroundColor = HexColor("#DDD2BC");
            scrollBackdropCam.cullingMask = 0;
            scrollBackdropCam.depth = -10f;
            UniversalAdditionalCameraData cam2DData = cam2DGO.AddComponent<UniversalAdditionalCameraData>();
            cam2DData.renderPostProcessing = false;
            AudioListener listener2D = cam2DGO.AddComponent<AudioListener>();

            // Audio Root (all slots gracefully skip when AudioClips are null)
            AudioCrossfadeController audioController = BuildAudioRoot(worldRoot.transform);

            // EventSystem (compatible with New Input System activeInputHandler = 1)
            BuildEventSystem();

            // Layer A: Silk Grain Overlay Canvas (lowest full-screen subtle silk texture, non-blocking)
            Canvas silkGrainCanvas = CreateOverlayCanvas("SilkGrainCanvas", 5);
            GameObject grainGO = new GameObject("SilkGrainOverlay", typeof(RectTransform));
            grainGO.transform.SetParent(silkGrainCanvas.transform, false);
            RectTransform grainRT = grainGO.GetComponent<RectTransform>();
            StretchFull(grainRT);
            UnityEngine.UI.RawImage silkGrainImage = grainGO.AddComponent<UnityEngine.UI.RawImage>();
            silkGrainImage.texture = silkGrainTex;
            silkGrainImage.uvRect = new Rect(0f, 0f, 7.5f, 4.2f);
            silkGrainImage.color = new Color(1f, 1f, 1f, 0.08f);
            silkGrainImage.raycastTarget = false;

            // Layer B: 2D Scroll Canvas
            Canvas scrollCanvas = CreateOverlayCanvas("ScrollCanvas", 10);
            GameObject viewportGO = new GameObject("ScrollViewport", typeof(RectTransform));
            viewportGO.transform.SetParent(scrollCanvas.transform, false);
            RectTransform viewportRT = viewportGO.GetComponent<RectTransform>();
            StretchFull(viewportRT);
            UnityEngine.UI.Image vpBg = viewportGO.AddComponent<UnityEngine.UI.Image>();
            vpBg.color = HexColor("#D7CBB3");
            vpBg.raycastTarget = true;
            viewportGO.AddComponent<UnityEngine.UI.RectMask2D>();
            ScrollMapViewer mapViewer = viewportGO.AddComponent<ScrollMapViewer>();

            GameObject contentGO = new GameObject("ScrollContent", typeof(RectTransform));
            contentGO.transform.SetParent(viewportGO.transform, false);
            RectTransform contentRT = contentGO.GetComponent<RectTransform>();
            contentRT.anchorMin = new Vector2(0.5f, 0.5f);
            contentRT.anchorMax = new Vector2(0.5f, 0.5f);
            contentRT.pivot = new Vector2(0.5f, 0.5f);
            contentRT.sizeDelta = new Vector2(ScrollWidth, ScrollHeight);
            contentRT.anchoredPosition = Vector2.zero;
            UnityEngine.UI.Image scrollImage = contentGO.AddComponent<UnityEngine.UI.Image>();
            scrollImage.sprite = scrollSprite;
            scrollImage.preserveAspect = false;
            scrollImage.color = Color.white;
            scrollImage.raycastTarget = true;

            WireSerialized(mapViewer, so =>
            {
                SetRef(so, "viewportRect", viewportRT);
                SetRef(so, "contentRect", contentRT);
                SetRef(so, "scrollMapImage", scrollImage);
            });

            // 3 Hotspots mounted directly inside ScrollContent so they pan/zoom accurately with the painting
            ScrollHotspotItem hsBoat = CreateHotspot(
                contentRT, builtinFont, hotspotGlowSprite, sealSprite, rippleMat,
                "Hotspot_Boat", "船桅危悬", "桥下右侧漕船",
                "逆水漕船未及时放桅，眼看就要撞上虹桥拱顶。",
                "船工齐力放倒高桅，漕船安然穿拱而过。",
                ProceduralArtGenerator.BoatUV, peacefulBoatSprite, spawnBoat, lookBoat);

            ScrollHotspotItem hsBridge = CreateHotspot(
                contentRT, builtinFont, hotspotGlowSprite, sealSprite, rippleMat,
                "Hotspot_BridgeTop", "桥顶争道", "桥顶中央",
                "文官轿马迎面相逢，桥顶狭窄互不相让，险象环生。",
                "行人各自退让半步，轿马秩序井然交错通行。",
                ProceduralArtGenerator.BridgeTopUV, peacefulBridgeSprite, spawnBridge, lookBridge);

            ScrollHotspotItem hsSlope = CreateHotspot(
                contentRT, builtinFont, hotspotGlowSprite, sealSprite, rippleMat,
                "Hotspot_SlopeCart", "陡坡惊车", "桥坡左侧",
                "重载大车行至陡坡险些失控滑落，路人急忙拉拽。",
                "众人合力稳住车辕与拉绳，货车平稳顺坡下行。",
                ProceduralArtGenerator.SlopeCartUV, peacefulSlopeSprite, spawnSlope, lookSlope);

            // Classical title plaque & bottom interaction hint
            BuildScrollFrameUI(scrollCanvas.transform, builtinFont);

            // Floating classical info card (hidden by default)
            BuildFloatingInfoCard(
                scrollCanvas.transform, builtinFont,
                out GameObject infoCardRoot,
                out UnityEngine.UI.Text cardTitle,
                out UnityEngine.UI.Text cardSubtitle,
                out UnityEngine.UI.Text cardDesc,
                out UnityEngine.UI.Button enterBtn,
                out UnityEngine.UI.Button closeCardBtn);

            // Layer C: 3D HUD Canvas (inactive by default)
            Canvas hud3DCanvas = CreateOverlayCanvas("Hud3DCanvas", 20);
            BuildHud3D(
                hud3DCanvas.transform, builtinFont,
                out CanvasGroup captionGroup,
                out UnityEngine.UI.Text captionText,
                out UnityEngine.UI.Button resolveExitBtn,
                out UnityEngine.UI.Button exit2DBtn,
                out UnityEngine.UI.Text hudHintText);
            hud3DCanvas.gameObject.SetActive(false);

            // Layer D: Full-screen procedural ink-wash transition overlay (highest sorting order)
            Canvas inkOverlayCanvas = CreateOverlayCanvas("InkOverlayCanvas", 100);
            GameObject inkGO = new GameObject("InkTransitionOverlay", typeof(RectTransform));
            inkGO.transform.SetParent(inkOverlayCanvas.transform, false);
            StretchFull(inkGO.GetComponent<RectTransform>());
            UnityEngine.UI.RawImage inkOverlayImage = inkGO.AddComponent<UnityEngine.UI.RawImage>();
            inkOverlayImage.texture = Texture2D.whiteTexture;
            inkOverlayImage.material = inkMat;
            inkOverlayImage.color = Color.white;
            inkOverlayImage.raycastTarget = false;

            // DemoController (ScrollTransitionController + ChineseSafeFontApplier)
            GameObject controllerGO = new GameObject("DemoController");
            ChineseSafeFontApplier fontApplier = controllerGO.AddComponent<ChineseSafeFontApplier>();
            WireSerialized(fontApplier, so =>
            {
                SerializedProperty rootsProp = so.FindProperty("targetRoots");
                rootsProp.arraySize = 3;
                rootsProp.GetArrayElementAtIndex(0).objectReferenceValue = scrollCanvas.gameObject;
                rootsProp.GetArrayElementAtIndex(1).objectReferenceValue = hud3DCanvas.gameObject;
                rootsProp.GetArrayElementAtIndex(2).objectReferenceValue = inkOverlayCanvas.gameObject;
            });

            ScrollTransitionController controller = controllerGO.AddComponent<ScrollTransitionController>();
            WireSerialized(controller, so =>
            {
                SetRef(so, "scrollMapSprite", scrollSprite);
                SetRef(so, "silkGrainTexture", silkGrainTex);
                so.FindProperty("silkGrainAlpha").floatValue = 0.08f;

                SetRef(so, "scrollMapViewer", mapViewer);
                SerializedProperty hsProp = so.FindProperty("hotspots");
                hsProp.arraySize = 3;
                hsProp.GetArrayElementAtIndex(0).objectReferenceValue = hsBoat;
                hsProp.GetArrayElementAtIndex(1).objectReferenceValue = hsBridge;
                hsProp.GetArrayElementAtIndex(2).objectReferenceValue = hsSlope;

                SetRef(so, "scrollCanvas", scrollCanvas);
                SetRef(so, "hud3DCanvas", hud3DCanvas);
                SetRef(so, "inkOverlayCanvas", inkOverlayCanvas);
                SetRef(so, "inkOverlayImage", inkOverlayImage);
                SetRef(so, "inkMaterialTemplate", inkMat);
                SetRef(so, "silkGrainOverlayImage", silkGrainImage);
                SetRef(so, "camera3D", camera3D);
                SetRef(so, "listener3D", listener3D);
                SetRef(so, "scrollBackdropCamera", scrollBackdropCam);
                SetRef(so, "listener2D", listener2D);
                SetRef(so, "playerController", fpsController);
                SetRef(so, "audioController", audioController);
                SetRef(so, "fontApplier", fontApplier);

                SetRef(so, "infoCardRoot", infoCardRoot);
                SetRef(so, "cardTitleText", cardTitle);
                SetRef(so, "cardSubtitleText", cardSubtitle);
                SetRef(so, "cardDescText", cardDesc);
                SetRef(so, "enterButton", enterBtn);
                SetRef(so, "closeCardButton", closeCardBtn);

                SetRef(so, "arrivalCaptionGroup", captionGroup);
                SetRef(so, "arrivalCaptionText", captionText);
                SetRef(so, "resolveAndExitButton", resolveExitBtn);
                SetRef(so, "exitTo2DButton", exit2DBtn);
                SetRef(so, "hudHintText", hudHintText);
            });

            // Save assets and scene
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Object sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            Selection.activeObject = sceneAsset;
            EditorGUIUtility.PingObject(sceneAsset);

            Debug.Log(
                "[QingmingDemo] 《清明上河图·虹桥》一镜入画原型场景搭建完成！\n" +
                $"场景路径：{ScenePath}\n" +
                "请直接点击 Unity 顶部 Play 按钮体验：\n" +
                "• 2D 长卷：左键拖拽平移 / 滚轮围绕鼠标缩放 / 点击 3 处朱砂热点 → 【入画】\n" +
                "• 3D 虹桥：WASD 漫步 / 鼠标环顾 / E 模拟化解并退卷 / Q、Backspace、Esc 退回长卷 / Tab 解锁鼠标 / F12 一键复位\n" +
                "• 素材替换：在 DemoController 与各 Hotspot 节点 Inspector 中可直接替换为真实张择端原画切片、平顺版 PNG、3D FBX 与音效。");
        }

        // -------------------------------------------------------------------------
        // Asset Generation Helpers
        // -------------------------------------------------------------------------

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }
            string parent = Path.GetDirectoryName(path).Replace("\\", "/");
            string leaf = Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent))
            {
                EnsureFolder(parent);
            }
            AssetDatabase.CreateFolder(parent, leaf);
        }

        private static Texture2D SaveAndImportTexture(Texture2D generated, string assetPath, TextureWrapMode wrapMode)
        {
            byte[] png = generated.EncodeToPNG();
            File.WriteAllBytes(assetPath, png);
            Object.DestroyImmediate(generated);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.wrapMode = wrapMode;
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static Sprite SaveAndImportSprite(Texture2D generated, string assetPath, int maxSize)
        {
            byte[] png = generated.EncodeToPNG();
            File.WriteAllBytes(assetPath, png);
            Object.DestroyImmediate(generated);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = false;
                importer.maxTextureSize = maxSize;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static Material CreateOrUpdateUIMaterial(string path, string shaderName, System.Action<Material> configure)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogError($"[QingmingDemo] 未找到 Shader: {shaderName}，请确认 Shader 文件已无编译错误。");
                shader = Shader.Find("UI/Default");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }
            configure?.Invoke(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Dictionary<string, Material> CreateMatteGrayboxMaterials()
        {
            var dict = new Dictionary<string, Material>();
            dict["Timber"] = CreateLitMatte("Mat_3D_Timber", "#8F6A47", 0.12f);
            dict["TimberDark"] = CreateLitMatte("Mat_3D_TimberDark", "#5D4632", 0.10f);
            dict["Deck"] = CreateLitMatte("Mat_3D_BridgeDeck", "#A98963", 0.10f);
            dict["Water"] = CreateLitMatte("Mat_3D_RiverWater", "#6F837F", 0.15f);
            dict["Stone"] = CreateLitMatte("Mat_3D_StoneBank", "#9B9382", 0.08f);
            dict["Ground"] = CreateLitMatte("Mat_3D_Ground", "#C9BA9C", 0.08f);
            dict["Wall"] = CreateLitMatte("Mat_3D_ShopWall", "#D8C9AB", 0.08f);
            dict["Roof"] = CreateLitMatte("Mat_3D_ShopRoof", "#616665", 0.12f);
            dict["Foliage"] = CreateLitMatte("Mat_3D_Foliage", "#7F8E77", 0.08f);
            dict["Boat"] = CreateLitMatte("Mat_3D_BoatHull", "#7B5B3F", 0.12f);
            dict["Banner"] = CreateLitMatte("Mat_3D_Banner", "#B84735", 0.10f);
            dict["FigureDark"] = CreateLitMatte("Mat_3D_FigureDark", "#47413B", 0.10f);
            dict["FigureAccent"] = CreateLitMatte("Mat_3D_FigureAccent", "#8E6F4E", 0.10f);
            dict["Cart"] = CreateLitMatte("Mat_3D_Cart", "#7E5D3D", 0.10f);
            return dict;
        }

        private static Material CreateLitMatte(string matName, string hex, float smoothness)
        {
            string path = $"{GeneratedFolder}/{matName}.mat";
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null)
            {
                litShader = Shader.Find("Standard");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(litShader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = litShader;
            }

            Color c = HexColor(hex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static VolumeProfile CreateOrUpdateVolumeProfile(string path)
        {
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(path) != null)
            {
                AssetDatabase.DeleteAsset(path);
            }

            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "SilkScrollVolumeProfile";
            AssetDatabase.CreateAsset(profile, path);

            Tonemapping tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.overrideState = true;
            tonemapping.mode.value = TonemappingMode.Neutral;
            AssetDatabase.AddObjectToAsset(tonemapping, profile);

            ColorAdjustments colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.postExposure.overrideState = true;
            colorAdj.postExposure.value = 0.08f;
            colorAdj.contrast.overrideState = true;
            colorAdj.contrast.value = -6f;
            colorAdj.saturation.overrideState = true;
            colorAdj.saturation.value = -18f;
            colorAdj.colorFilter.overrideState = true;
            colorAdj.colorFilter.value = HexColor("#FFF9EB");
            AssetDatabase.AddObjectToAsset(colorAdj, profile);

            WhiteBalance wb = profile.Add<WhiteBalance>(true);
            wb.temperature.overrideState = true;
            wb.temperature.value = 14f;
            wb.tint.overrideState = true;
            wb.tint.value = 3f;
            AssetDatabase.AddObjectToAsset(wb, profile);

            Vignette vignette = profile.Add<Vignette>(true);
            vignette.color.overrideState = true;
            vignette.color.value = HexColor("#3B3126");
            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0.18f;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = 0.45f;
            AssetDatabase.AddObjectToAsset(vignette, profile);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        // -------------------------------------------------------------------------
        // 3D Graybox World Construction (Light Silk-Scroll Style)
        // -------------------------------------------------------------------------

        private static void SetupLightingAndFog()
        {
            GameObject sunGO = new GameObject("Directional Light");
            Light sun = sunGO.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = HexColor("#FFF2D8");
            sun.intensity = 1.45f;
            sun.shadows = LightShadows.Soft;
            sunGO.transform.rotation = Quaternion.Euler(42f, -34f, 0f);

            // Warm Song silk ambient lighting so shadows never crush to black
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = HexColor("#E5DAC4");
            RenderSettings.ambientEquatorColor = HexColor("#CFC2A8");
            RenderSettings.ambientGroundColor = HexColor("#9B907A");

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = HexColor("#D9CEB8");
            RenderSettings.fogDensity = 0.011f;
        }

        private static float BridgeDeckY(float x)
        {
            float t = Mathf.Clamp01((x + BridgeHalfSpan) / (BridgeHalfSpan * 2f));
            return BankTopY + BridgeRise * Mathf.Sin(t * Mathf.PI);
        }

        private static float BridgeSlopeRad(float x)
        {
            float t = Mathf.Clamp01((x + BridgeHalfSpan) / (BridgeHalfSpan * 2f));
            float dyDx = BridgeRise * (Mathf.PI / (BridgeHalfSpan * 2f)) * Mathf.Cos(t * Mathf.PI);
            return Mathf.Atan(dyDx);
        }

        private static void BuildRiverAndBanks(Transform parent, Dictionary<string, Material> mats)
        {
            Transform root = new GameObject("RiverAndBanks").transform;
            root.SetParent(parent, false);

            // Bian River surface
            CreateBox(root, "RiverSurface", new Vector3(0f, -0.05f, 0f), new Vector3(24f, 0.1f, 140f), Vector3.zero, mats["Water"], withCollider: false);

            // Subtle silk-ink ripple bars on river surface
            for (int i = -6; i <= 6; i++)
            {
                float z = i * 9f + (i % 2 == 0 ? 1.5f : -1.5f);
                float x = (i % 3 - 1) * 3.2f;
                CreateBox(root, $"RiverRipple_{i + 6}", new Vector3(x, 0.015f, z), new Vector3(3.2f, 0.02f, 0.16f), Vector3.zero, mats["Ground"], withCollider: false);
            }

            // Left & right riverfront promenades (top surface at y = BankTopY)
            CreateBox(root, "WestBankGround", new Vector3(-26f, BankTopY * 0.5f, 0f), new Vector3(30f, BankTopY, 140f), Vector3.zero, mats["Ground"], withCollider: true);
            CreateBox(root, "EastBankGround", new Vector3(26f, BankTopY * 0.5f, 0f), new Vector3(30f, BankTopY, 140f), Vector3.zero, mats["Ground"], withCollider: true);

            // Stone embankment coping edges
            CreateBox(root, "WestEmbankment", new Vector3(-11.15f, BankTopY * 0.5f + 0.04f, 0f), new Vector3(0.7f, BankTopY + 0.08f, 140f), Vector3.zero, mats["Stone"], withCollider: true);
            CreateBox(root, "EastEmbankment", new Vector3(11.15f, BankTopY * 0.5f + 0.04f, 0f), new Vector3(0.7f, BankTopY + 0.08f, 140f), Vector3.zero, mats["Stone"], withCollider: true);

            // Extended viewing terrace on East bank facing Boat_Crisis under right arch
            CreateBox(root, "EastBoatViewingQuay", new Vector3(12.8f, BankTopY * 0.5f, 12.2f), new Vector3(4.2f, BankTopY, 6.2f), Vector3.zero, mats["Stone"], withCollider: true);
        }

        private static void BuildRainbowBridge(Transform parent, Dictionary<string, Material> mats)
        {
            Transform root = new GameObject("RainbowBridge_Graybox").transform;
            root.SetParent(parent, false);

            int segments = 22;
            float span = BridgeHalfSpan * 2f;
            float stepX = span / segments;

            for (int i = 0; i < segments; i++)
            {
                float x0 = -BridgeHalfSpan + i * stepX;
                float x1 = x0 + stepX;
                float xm = (x0 + x1) * 0.5f;
                float y0 = BridgeDeckY(x0);
                float y1 = BridgeDeckY(x1);
                float ym = (y0 + y1) * 0.5f;
                float segLen = Mathf.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0)) + 0.16f;
                float angleZ = Mathf.Atan2(y1 - y0, x1 - x0) * Mathf.Rad2Deg;

                // Walkable bridge deck segment
                CreateBox(
                    root,
                    $"DeckSegment_{i:00}",
                    new Vector3(xm, ym - 0.14f, 0f),
                    new Vector3(segLen, 0.28f, BridgeHalfWidth * 2f),
                    new Vector3(0f, 0f, angleZ),
                    mats["Deck"],
                    withCollider: true);

                // Side railings (North & South)
                for (int side = -1; side <= 1; side += 2)
                {
                    float z = side * (BridgeHalfWidth - 0.10f);
                    CreateBox(
                        root,
                        $"Rail_{i:00}_{(side < 0 ? "S" : "N")}",
                        new Vector3(xm, ym + 0.90f, z),
                        new Vector3(segLen, 0.12f, 0.12f),
                        new Vector3(0f, 0f, angleZ),
                        mats["Timber"],
                        withCollider: false);

                    if (i % 2 == 0)
                    {
                        CreateBox(
                            root,
                            $"Post_{i:00}_{(side < 0 ? "S" : "N")}",
                            new Vector3(x0, y0 + 0.52f, z),
                            new Vector3(0.16f, 1.04f, 0.16f),
                            Vector3.zero,
                            mats["TimberDark"],
                            withCollider: false);
                    }
                }
            }

            // Columnless woven Song timber arch ribs underneath the deck (5 parallel ribs)
            int archSub = 18;
            for (int r = 0; r < 5; r++)
            {
                float z = Mathf.Lerp(-BridgeHalfWidth + 0.3f, BridgeHalfWidth - 0.3f, r / 4f);
                for (int i = 0; i < archSub; i++)
                {
                    float x0 = Mathf.Lerp(-BridgeHalfSpan, BridgeHalfSpan, i / (float)archSub);
                    float x1 = Mathf.Lerp(-BridgeHalfSpan, BridgeHalfSpan, (i + 1) / (float)archSub);
                    float xm = (x0 + x1) * 0.5f;
                    float y0 = BridgeDeckY(x0) - 0.62f;
                    float y1 = BridgeDeckY(x1) - 0.62f;
                    float ym = (y0 + y1) * 0.5f;
                    float segLen = Mathf.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0)) + 0.10f;
                    float angleZ = Mathf.Atan2(y1 - y0, x1 - x0) * Mathf.Rad2Deg;

                    CreateBox(
                        root,
                        $"ArchRib_{r}_{i:00}",
                        new Vector3(xm, ym, z),
                        new Vector3(segLen, 0.30f, 0.24f),
                        new Vector3(0f, 0f, angleZ),
                        mats["TimberDark"],
                        withCollider: false);
                }
            }

            // Cross-beam tie timbers under the arch
            for (int i = -4; i <= 4; i++)
            {
                float x = i * 2.2f;
                float y = BridgeDeckY(x) - 0.55f;
                CreateBox(root, $"CrossBeam_{i + 4}", new Vector3(x, y, 0f), new Vector3(0.26f, 0.26f, BridgeHalfWidth * 2f + 0.25f), Vector3.zero, mats["Timber"], withCollider: false);
            }

            // Stone abutments at both ends
            CreateBox(root, "WestAbutment", new Vector3(-BridgeHalfSpan - 0.4f, BankTopY * 0.5f + 0.15f, 0f), new Vector3(1.8f, BankTopY + 0.3f, BridgeHalfWidth * 2f + 1.0f), Vector3.zero, mats["Stone"], withCollider: true);
            CreateBox(root, "EastAbutment", new Vector3(BridgeHalfSpan + 0.4f, BankTopY * 0.5f + 0.15f, 0f), new Vector3(1.8f, BankTopY + 0.3f, BridgeHalfWidth * 2f + 1.0f), Vector3.zero, mats["Stone"], withCollider: true);
        }

        private static void BuildRiverfrontShopsAndTrees(Transform parent, Dictionary<string, Material> mats)
        {
            Transform root = new GameObject("WaterfrontShopsAndTrees").transform;
            root.SetParent(parent, false);

            // 4 hero Song-style flat-eave shops flanking the approaches
            CreateShop(root, "Shop_WestNorth", new Vector3(-18.5f, BankTopY, 8.8f), new Vector3(6.5f, 4.4f, 8.2f), 90f, mats, hasBanner: true);
            CreateShop(root, "Shop_WestSouth", new Vector3(-19.5f, BankTopY, -9.2f), new Vector3(6.0f, 3.9f, 7.6f), 90f, mats, hasBanner: true);
            CreateShop(root, "Shop_EastNorth", new Vector3(19.0f, BankTopY, 7.4f), new Vector3(6.2f, 4.6f, 8.0f), -90f, mats, hasBanner: true);
            CreateShop(root, "Shop_EastSouth", new Vector3(19.2f, BankTopY, -10.5f), new Vector3(7.0f, 4.1f, 8.8f), -90f, mats, hasBanner: false);

            // Stylized ink-wash foliage trees
            CreateTree(root, "Tree_W1", new Vector3(-14.2f, BankTopY, 13.8f), 1.0f, mats);
            CreateTree(root, "Tree_W2", new Vector3(-15.0f, BankTopY, -15.5f), 1.15f, mats);
            CreateTree(root, "Tree_E1", new Vector3(14.5f, BankTopY, 20.5f), 1.25f, mats);
            CreateTree(root, "Tree_E2", new Vector3(14.8f, BankTopY, -17.0f), 1.05f, mats);
        }

        private static void CreateShop(Transform parent, string name, Vector3 pos, Vector3 size, float yawDeg, Dictionary<string, Material> mats, bool hasBanner)
        {
            Transform shop = new GameObject(name).transform;
            shop.SetParent(parent, false);
            shop.position = pos;
            shop.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            CreateBox(shop, "Body", new Vector3(0f, size.y * 0.5f, 0f), size, Vector3.zero, mats["Wall"], withCollider: true);
            // Wide gentle pitched Song roof eaves (two shallow slabs)
            CreateBox(shop, "RoofFront", new Vector3(0f, size.y + 0.45f, size.z * 0.24f), new Vector3(size.x + 1.4f, 0.26f, size.z * 0.62f), new Vector3(14f, 0f, 0f), mats["Roof"], withCollider: false);
            CreateBox(shop, "RoofBack", new Vector3(0f, size.y + 0.45f, -size.z * 0.24f), new Vector3(size.x + 1.4f, 0.26f, size.z * 0.62f), new Vector3(-14f, 0f, 0f), mats["Roof"], withCollider: false);
            CreateBox(shop, "Ridge", new Vector3(0f, size.y + 1.05f, 0f), new Vector3(size.x + 1.5f, 0.20f, 0.28f), Vector3.zero, mats["TimberDark"], withCollider: false);
            CreateBox(shop, "Awning", new Vector3(0f, 2.35f, size.z * 0.56f), new Vector3(size.x * 0.86f, 0.14f, 1.35f), new Vector3(12f, 0f, 0f), mats["Timber"], withCollider: false);

            if (hasBanner)
            {
                CreateBox(shop, "ShopBannerPole", new Vector3(size.x * 0.46f, 2.9f, size.z * 0.68f), new Vector3(0.08f, 3.6f, 0.08f), Vector3.zero, mats["TimberDark"], withCollider: false);
                CreateBox(shop, "ShopBanner", new Vector3(size.x * 0.46f, 3.55f, size.z * 0.68f + 0.35f), new Vector3(0.05f, 1.45f, 0.58f), Vector3.zero, mats["Banner"], withCollider: false);
            }
        }

        private static void CreateTree(Transform parent, string name, Vector3 pos, float scale, Dictionary<string, Material> mats)
        {
            Transform tree = new GameObject(name).transform;
            tree.SetParent(parent, false);
            tree.position = pos;
            tree.localScale = Vector3.one * scale;

            GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "Trunk";
            trunk.transform.SetParent(tree, false);
            trunk.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            trunk.transform.localScale = new Vector3(0.32f, 1.6f, 0.32f);
            trunk.GetComponent<Renderer>().sharedMaterial = mats["TimberDark"];

            CreateSphere(tree, "Canopy_Main", new Vector3(0f, 3.9f, 0f), new Vector3(2.8f, 1.9f, 2.6f), mats["Foliage"]);
            CreateSphere(tree, "Canopy_Side", new Vector3(1.1f, 3.3f, 0.5f), new Vector3(1.9f, 1.4f, 1.8f), mats["Foliage"]);
        }

        private static void BuildCrisisVignettes(Transform parent, Dictionary<string, Material> mats)
        {
            Transform vignettes = new GameObject("HotspotVignettes").transform;
            vignettes.SetParent(parent, false);

            // 1. Boat_Crisis: grain barge approaching from right under the arch with tilted mast
            Transform boat = new GameObject("Boat_Crisis").transform;
            boat.SetParent(vignettes, false);
            boat.position = new Vector3(6.2f, 0.12f, 8.2f);
            boat.rotation = Quaternion.Euler(0f, 166f, 0f);
            CreateBox(boat, "Hull", new Vector3(0f, 0.35f, 0f), new Vector3(2.4f, 0.72f, 7.2f), Vector3.zero, mats["Boat"], withCollider: false);
            CreateBox(boat, "Bow", new Vector3(0f, 0.68f, 3.9f), new Vector3(1.9f, 0.42f, 1.6f), new Vector3(-20f, 0f, 0f), mats["Boat"], withCollider: false);
            CreateBox(boat, "Stern", new Vector3(0f, 0.62f, -3.8f), new Vector3(1.8f, 0.45f, 1.4f), new Vector3(16f, 0f, 0f), mats["Boat"], withCollider: false);
            CreateBox(boat, "Cabin", new Vector3(0f, 1.15f, -0.7f), new Vector3(1.8f, 1.05f, 3.2f), Vector3.zero, mats["Timber"], withCollider: false);
            CreateBox(boat, "CabinRoof", new Vector3(0f, 1.72f, -0.7f), new Vector3(2.0f, 0.16f, 3.4f), Vector3.zero, mats["Roof"], withCollider: false);
            // Tilted mast threatening the bridge arch
            CreateBox(boat, "Mast_Leaning", new Vector3(0f, 3.35f, 1.45f), new Vector3(0.18f, 5.2f, 0.18f), new Vector3(28f, 0f, 0f), mats["TimberDark"], withCollider: false);
            CreateBox(boat, "Flag_Tip", new Vector3(0f, 5.55f, 2.55f), new Vector3(0.06f, 0.65f, 0.95f), Vector3.zero, mats["Banner"], withCollider: false);

            // 2. Top_Conflict: sedan chair vs horseman standoff at bridge crest
            Transform conflict = new GameObject("Top_Conflict").transform;
            conflict.SetParent(vignettes, false);
            conflict.position = new Vector3(-0.3f, BridgeRise + BankTopY, 0.0f);
            // Sedan chair (west side facing east)
            CreateBox(conflict, "SedanBody", new Vector3(-1.35f, 0.85f, 0f), new Vector3(1.05f, 1.25f, 0.95f), Vector3.zero, mats["FigureAccent"], withCollider: false);
            CreateBox(conflict, "SedanRoof", new Vector3(-1.35f, 1.56f, 0f), new Vector3(1.22f, 0.18f, 1.12f), Vector3.zero, mats["Roof"], withCollider: false);
            CreateBox(conflict, "SedanPoles", new Vector3(-1.35f, 0.72f, 0.48f), new Vector3(2.8f, 0.08f, 0.08f), Vector3.zero, mats["TimberDark"], withCollider: false);
            CreateBox(conflict, "SedanPoles2", new Vector3(-1.35f, 0.72f, -0.48f), new Vector3(2.8f, 0.08f, 0.08f), Vector3.zero, mats["TimberDark"], withCollider: false);
            CreateFigure(conflict, "Bearer_Front", new Vector3(-0.15f, 0f, 0f), mats["FigureDark"]);
            // Horseman silhouette (east side facing west)
            CreateBox(conflict, "HorseBody", new Vector3(1.35f, 0.95f, 0.35f), new Vector3(1.45f, 0.58f, 0.52f), Vector3.zero, mats["TimberDark"], withCollider: false);
            CreateBox(conflict, "HorseNeck", new Vector3(0.70f, 1.35f, 0.35f), new Vector3(0.32f, 0.65f, 0.28f), new Vector3(0f, 0f, 24f), mats["TimberDark"], withCollider: false);
            CreateFigure(conflict, "Rider", new Vector3(1.35f, 0.85f, 0.35f), mats["FigureDark"]);
            CreateFigure(conflict, "Onlooker_Left", new Vector3(0.25f, 0f, -1.35f), mats["FigureAccent"]);

            // 3. Slope_Cart: cargo cart tilting on left ascending slope
            Transform cart = new GameObject("Slope_Cart").transform;
            cart.SetParent(vignettes, false);
            float cartX = -6.4f;
            float cartY = BridgeDeckY(cartX);
            float cartSlopeDeg = BridgeSlopeRad(cartX) * Mathf.Rad2Deg;
            cart.position = new Vector3(cartX, cartY, -0.2f);
            cart.rotation = Quaternion.Euler(0f, 0f, cartSlopeDeg);
            CreateBox(cart, "CartBed", new Vector3(0f, 0.72f, 0f), new Vector3(2.2f, 0.28f, 1.35f), Vector3.zero, mats["Cart"], withCollider: false);
            CreateBox(cart, "CargoBundle_1", new Vector3(-0.35f, 1.20f, 0f), new Vector3(1.05f, 0.72f, 1.05f), Vector3.zero, mats["Ground"], withCollider: false);
            CreateBox(cart, "CargoBundle_2", new Vector3(0.55f, 1.12f, 0.08f), new Vector3(0.75f, 0.56f, 0.88f), Vector3.zero, mats["Timber"], withCollider: false);
            CreateBox(cart, "Wheel_L", new Vector3(0f, 0.48f, -0.78f), new Vector3(0.92f, 0.92f, 0.14f), Vector3.zero, mats["TimberDark"], withCollider: false);
            CreateBox(cart, "Wheel_R", new Vector3(0f, 0.48f, 0.78f), new Vector3(0.92f, 0.92f, 0.14f), Vector3.zero, mats["TimberDark"], withCollider: false);
            CreateFigure(cart, "Bracer_West", new Vector3(-1.55f, 0f, 0.15f), mats["FigureDark"]);
            CreateFigure(cart, "Bracer_East", new Vector3(1.45f, 0f, -0.25f), mats["FigureAccent"]);
        }

        private static void CreateFigure(Transform parent, string name, Vector3 localPos, Material mat)
        {
            Transform fig = new GameObject(name).transform;
            fig.SetParent(parent, false);
            fig.localPosition = localPos;
            CreateBox(fig, "Torso", new Vector3(0f, 0.82f, 0f), new Vector3(0.42f, 0.95f, 0.28f), Vector3.zero, mat, withCollider: false);
            CreateSphere(fig, "Head", new Vector3(0f, 1.50f, 0f), new Vector3(0.28f, 0.30f, 0.28f), mat);
        }

        private static void BuildBoundaryColliders(Transform parent)
        {
            Transform root = new GameObject("BoundaryColliders").transform;
            root.SetParent(parent, false);

            // Prevent walking off bridge railings
            CreateInvisibleWall(root, "BridgeRailWall_N", new Vector3(0f, 3.6f, BridgeHalfWidth + 0.15f), new Vector3(BridgeHalfSpan * 2f + 1.2f, 5.0f, 0.25f));
            CreateInvisibleWall(root, "BridgeRailWall_S", new Vector3(0f, 3.6f, -BridgeHalfWidth - 0.15f), new Vector3(BridgeHalfSpan * 2f + 1.2f, 5.0f, 0.25f));

            // Riverfront invisible barriers leaving center bridge approach (z in [-2.4, 2.4]) open
            CreateInvisibleWall(root, "WestBankWall_N", new Vector3(-10.85f, BankTopY + 1.5f, 18.0f), new Vector3(0.3f, 3.0f, 31.2f));
            CreateInvisibleWall(root, "WestBankWall_S", new Vector3(-10.85f, BankTopY + 1.5f, -18.0f), new Vector3(0.3f, 3.0f, 31.2f));
            CreateInvisibleWall(root, "EastBankWall_N", new Vector3(10.85f, BankTopY + 1.5f, 18.0f), new Vector3(0.3f, 3.0f, 31.2f));
            CreateInvisibleWall(root, "EastBankWall_S", new Vector3(10.85f, BankTopY + 1.5f, -18.0f), new Vector3(0.3f, 3.0f, 31.2f));

            // Outer map bounds
            CreateInvisibleWall(root, "Outer_W", new Vector3(-30f, 4f, 0f), new Vector3(0.5f, 8f, 65f));
            CreateInvisibleWall(root, "Outer_E", new Vector3(30f, 4f, 0f), new Vector3(0.5f, 8f, 65f));
            CreateInvisibleWall(root, "Outer_N", new Vector3(0f, 4f, 30f), new Vector3(62f, 8f, 0.5f));
            CreateInvisibleWall(root, "Outer_S", new Vector3(0f, 4f, -30f), new Vector3(62f, 8f, 0.5f));
        }

        private static GameObject CreateBox(Transform parent, string name, Vector3 pos, Vector3 scale, Vector3 euler, Material mat, bool withCollider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!withCollider)
            {
                Object.DestroyImmediate(go.GetComponent<Collider>());
            }
            return go;
        }

        private static void CreateSphere(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>());
        }

        private static void CreateInvisibleWall(Transform parent, string name, Vector3 pos, Vector3 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = size;
        }

        private static Transform CreateMarker(Transform parent, string name, Vector3 pos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            return go.transform;
        }

        // -------------------------------------------------------------------------
        // Audio & EventSystem Setup
        // -------------------------------------------------------------------------

        private static AudioCrossfadeController BuildAudioRoot(Transform worldParent)
        {
            GameObject root = new GameObject("AudioRoot");
            AudioCrossfadeController ctrl = root.AddComponent<AudioCrossfadeController>();

            AudioSource bgm = CreateAudioSourceChild(root.transform, "Audio_2D_ScrollBGM", Vector3.zero, spatialBlend: 0f, loop: true);
            AudioSource brush = CreateAudioSourceChild(root.transform, "Audio_2D_BrushDipSFX", Vector3.zero, spatialBlend: 0f, loop: false);
            AudioSource seal = CreateAudioSourceChild(root.transform, "Audio_2D_ResolveSealSFX", Vector3.zero, spatialBlend: 0f, loop: false);
            AudioSource river = CreateAudioSourceChild(root.transform, "Audio_3D_RiverAmbience", new Vector3(4.5f, 0.4f, 6.0f), spatialBlend: 1f, loop: true);
            AudioSource crowd = CreateAudioSourceChild(root.transform, "Audio_3D_CrowdAmbience", new Vector3(0.0f, 5.2f, 0.0f), spatialBlend: 1f, loop: true);

            // Keep spatial sound anchors positioned near the Rainbow Bridge & Bian River
            river.transform.SetParent(worldParent, true);
            crowd.transform.SetParent(worldParent, true);

            WireSerialized(ctrl, so =>
            {
                SetRef(so, "scrollBgmSource", bgm);
                SetRef(so, "brushDipSfxSource", brush);
                SetRef(so, "resolveSealSfxSource", seal);
                SetRef(so, "riverAmbience3DSource", river);
                SetRef(so, "crowdAmbience3DSource", crowd);
            });
            return ctrl;
        }

        private static AudioSource CreateAudioSourceChild(Transform parent, string name, Vector3 pos, float spatialBlend, bool loop)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            AudioSource src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = spatialBlend;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 4f;
            src.maxDistance = 42f;
            return src;
        }

        private static void BuildEventSystem()
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            es.AddComponent<InputSystemUIInputModule>();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
        }

        // -------------------------------------------------------------------------
        // uGUI Canvas Construction
        // -------------------------------------------------------------------------

        private static Canvas CreateOverlayCanvas(string name, int sortingOrder)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            UnityEngine.UI.CanvasScaler scaler = go.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            go.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            return canvas;
        }

        private static ScrollHotspotItem CreateHotspot(
            RectTransform scrollContent,
            Font font,
            Sprite glowSprite,
            Sprite sealSprite,
            Material rippleMat,
            string id,
            string title,
            string subtitle,
            string crisisDesc,
            string peacefulDesc,
            Vector2 uv,
            Sprite peacefulSprite,
            Transform spawnPoint,
            Transform lookAtTarget)
        {
            GameObject root = new GameObject(id, typeof(RectTransform));
            root.transform.SetParent(scrollContent, false);
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(360f, 360f);
            rt.anchoredPosition = new Vector2((uv.x - 0.5f) * ScrollWidth, (uv.y - 0.5f) * ScrollHeight);

            // Peaceful replacement layer (default Alpha = 0, swaps in with UI/RippleLayerSwap)
            GameObject patchGO = new GameObject("PeacefulLayerImage", typeof(RectTransform));
            patchGO.transform.SetParent(root.transform, false);
            RectTransform patchRT = patchGO.GetComponent<RectTransform>();
            patchRT.anchorMin = new Vector2(0.5f, 0.5f);
            patchRT.anchorMax = new Vector2(0.5f, 0.5f);
            patchRT.sizeDelta = new Vector2(340f, 340f);
            UnityEngine.UI.Image patchImg = patchGO.AddComponent<UnityEngine.UI.Image>();
            patchImg.sprite = peacefulSprite;
            patchImg.material = rippleMat;
            patchImg.color = new Color(1f, 1f, 1f, 0f);
            patchImg.raycastTarget = false;

            // Pulsing vermilion glow button
            GameObject btnGO = new GameObject("HotspotButton", typeof(RectTransform));
            btnGO.transform.SetParent(root.transform, false);
            RectTransform btnRT = btnGO.GetComponent<RectTransform>();
            btnRT.anchorMin = new Vector2(0.5f, 0.5f);
            btnRT.anchorMax = new Vector2(0.5f, 0.5f);
            btnRT.sizeDelta = new Vector2(96f, 96f);
            UnityEngine.UI.Image glowImg = btnGO.AddComponent<UnityEngine.UI.Image>();
            glowImg.sprite = glowSprite;
            glowImg.color = Color.white;
            glowImg.raycastTarget = true;
            UnityEngine.UI.Button btn = btnGO.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = glowImg;

            // Compact classical label pill beneath button
            GameObject labelBG = new GameObject("LabelPill", typeof(RectTransform));
            labelBG.transform.SetParent(root.transform, false);
            RectTransform lrt = labelBG.GetComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0.5f, 0.5f);
            lrt.anchorMax = new Vector2(0.5f, 0.5f);
            lrt.sizeDelta = new Vector2(158f, 38f);
            lrt.anchoredPosition = new Vector2(0f, -66f);
            UnityEngine.UI.Image lbgImg = labelBG.AddComponent<UnityEngine.UI.Image>();
            lbgImg.color = new Color(0.18f, 0.15f, 0.13f, 0.78f);
            lbgImg.raycastTarget = false;
            CreateText(labelBG.transform, "Title", title, font, 20, HexColor("#F3E8D0"), TextAnchor.MiddleCenter);

            // Vermilion square seal stamp "安" (hidden until resolved)
            GameObject sealGO = new GameObject("Seal_An", typeof(RectTransform));
            sealGO.transform.SetParent(root.transform, false);
            RectTransform sealRT = sealGO.GetComponent<RectTransform>();
            sealRT.anchorMin = new Vector2(0.5f, 0.5f);
            sealRT.anchorMax = new Vector2(0.5f, 0.5f);
            sealRT.sizeDelta = new Vector2(58f, 58f);
            sealRT.anchoredPosition = new Vector2(68f, 52f);
            UnityEngine.UI.Image sealImg = sealGO.AddComponent<UnityEngine.UI.Image>();
            sealImg.sprite = sealSprite;
            sealImg.color = Color.white;
            sealImg.raycastTarget = false;
            CreateText(sealGO.transform, "Char", "安", font, 30, HexColor("#F8EFE0"), TextAnchor.MiddleCenter);
            sealGO.SetActive(false);

            ScrollHotspotItem item = root.AddComponent<ScrollHotspotItem>();
            WireSerialized(item, so =>
            {
                so.FindProperty("hotspotId").stringValue = id;
                so.FindProperty("title").stringValue = title;
                so.FindProperty("subtitle").stringValue = subtitle;
                so.FindProperty("crisisDescription").stringValue = crisisDesc;
                so.FindProperty("peacefulDescription").stringValue = peacefulDesc;
                so.FindProperty("normalizedScrollUV").vector2Value = uv;
                SetRef(so, "spawnPoint", spawnPoint);
                SetRef(so, "lookAtTarget", lookAtTarget);
                SetRef(so, "peacefulLayerSprite", peacefulSprite);
                SetRef(so, "peacefulLayerImage", patchImg);
                SetRef(so, "rippleMaterialTemplate", rippleMat);
                SetRef(so, "hotspotButton", btn);
                SetRef(so, "glowImage", glowImg);
                SetRef(so, "sealBadgeRoot", sealGO);
                SetRef(so, "focusRect", rt);
            });
            return item;
        }

        private static void BuildScrollFrameUI(Transform canvasRoot, Font font)
        {
            // Top-left minimal classical title plaque
            GameObject header = new GameObject("ScrollHeader", typeof(RectTransform));
            header.transform.SetParent(canvasRoot, false);
            RectTransform hrt = header.GetComponent<RectTransform>();
            hrt.anchorMin = new Vector2(0f, 1f);
            hrt.anchorMax = new Vector2(0f, 1f);
            hrt.pivot = new Vector2(0f, 1f);
            hrt.anchoredPosition = new Vector2(36f, -28f);
            hrt.sizeDelta = new Vector2(460f, 76f);
            UnityEngine.UI.Image hbg = header.AddComponent<UnityEngine.UI.Image>();
            hbg.color = new Color(0.18f, 0.16f, 0.14f, 0.72f);
            hbg.raycastTarget = false;
            CreateText(header.transform, "HeaderText", "清明上河图 · 虹桥   |   一镜入画原型", font, 24, HexColor("#F2E6CC"), TextAnchor.MiddleCenter);

            // Bottom subtle control hint bar
            GameObject hintBar = new GameObject("ScrollHintBar", typeof(RectTransform));
            hintBar.transform.SetParent(canvasRoot, false);
            RectTransform brt = hintBar.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.5f, 0f);
            brt.anchorMax = new Vector2(0.5f, 0f);
            brt.pivot = new Vector2(0.5f, 0f);
            brt.anchoredPosition = new Vector2(0f, 24f);
            brt.sizeDelta = new Vector2(780f, 44f);
            UnityEngine.UI.Image bbg = hintBar.AddComponent<UnityEngine.UI.Image>();
            bbg.color = new Color(0.18f, 0.16f, 0.14f, 0.64f);
            bbg.raycastTarget = false;
            CreateText(hintBar.transform, "HintText", "左键拖拽平移长卷   ·   滚轮缩放   ·   点击朱砂热点入画   ·   F12 复位", font, 18, HexColor("#ECE0C6"), TextAnchor.MiddleCenter);
        }

        private static void BuildFloatingInfoCard(
            Transform canvasRoot,
            Font font,
            out GameObject cardRoot,
            out UnityEngine.UI.Text titleText,
            out UnityEngine.UI.Text subtitleText,
            out UnityEngine.UI.Text descText,
            out UnityEngine.UI.Button enterBtn,
            out UnityEngine.UI.Button closeBtn)
        {
            cardRoot = new GameObject("FloatingInfoCard", typeof(RectTransform));
            cardRoot.transform.SetParent(canvasRoot, false);
            RectTransform rt = cardRoot.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.0f);
            rt.anchorMax = new Vector2(0.5f, 0.0f);
            rt.pivot = new Vector2(0.5f, 0.0f);
            rt.anchoredPosition = new Vector2(0f, 92f);
            rt.sizeDelta = new Vector2(560f, 200f);

            UnityEngine.UI.Image bg = cardRoot.AddComponent<UnityEngine.UI.Image>();
            bg.color = new Color(0.95f, 0.91f, 0.82f, 0.95f);
            bg.raycastTarget = true;

            UnityEngine.UI.Outline outline = cardRoot.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = HexColor("#6F583E");
            outline.effectDistance = new Vector2(2f, -2f);

            titleText = CreateAnchoredText(cardRoot.transform, "CardTitle", "船桅危悬", font, 30, HexColor("#2B2826"),
                new Vector2(28f, -20f), new Vector2(360f, 40f), TextAnchor.MiddleLeft);
            subtitleText = CreateAnchoredText(cardRoot.transform, "CardSubtitle", "桥下右侧漕船", font, 18, HexColor("#7A5D41"),
                new Vector2(28f, -60f), new Vector2(360f, 26f), TextAnchor.MiddleLeft);
            descText = CreateAnchoredText(cardRoot.transform, "CardDescription", "逆水漕船未及时放桅，眼看就要撞上虹桥拱顶。", font, 20, HexColor("#3F372E"),
                new Vector2(28f, -92f), new Vector2(380f, 84f), TextAnchor.UpperLeft);

            enterBtn = CreateButton(cardRoot.transform, "EnterButton", "入画", font, 24,
                HexColor("#A83024"), HexColor("#F7EFE0"),
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-28f, -18f), new Vector2(118f, 64f));

            closeBtn = CreateButton(cardRoot.transform, "CloseCardButton", "×", font, 24,
                new Color(0.28f, 0.24f, 0.20f, 0.25f), HexColor("#2B2826"),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -12f), new Vector2(36f, 36f));

            cardRoot.SetActive(false);
        }

        private static void BuildHud3D(
            Transform canvasRoot,
            Font font,
            out CanvasGroup captionGroup,
            out UnityEngine.UI.Text captionText,
            out UnityEngine.UI.Button resolveExitBtn,
            out UnityEngine.UI.Button exit2DBtn,
            out UnityEngine.UI.Text hudHintText)
        {
            // Top-center arrival caption
            GameObject captionGO = new GameObject("ArrivalCaptionPanel", typeof(RectTransform));
            captionGO.transform.SetParent(canvasRoot, false);
            RectTransform crt = captionGO.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.5f, 1f);
            crt.anchorMax = new Vector2(0.5f, 1f);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.anchoredPosition = new Vector2(0f, -36f);
            crt.sizeDelta = new Vector2(680f, 92f);
            UnityEngine.UI.Image cbg = captionGO.AddComponent<UnityEngine.UI.Image>();
            cbg.color = new Color(0.16f, 0.14f, 0.12f, 0.72f);
            cbg.raycastTarget = false;
            captionGroup = captionGO.AddComponent<CanvasGroup>();
            captionGroup.alpha = 0f;
            captionGroup.blocksRaycasts = false;
            captionText = CreateText(captionGO.transform, "CaptionText", "", font, 22, HexColor("#F3E8D0"), TextAnchor.MiddleCenter);

            // Top-right action buttons
            resolveExitBtn = CreateButton(canvasRoot, "ResolveAndExitButton", "模拟化解并退卷 (E)", font, 18,
                HexColor("#A83024"), HexColor("#F7EFE0"),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -26f), new Vector2(218f, 44f));

            exit2DBtn = CreateButton(canvasRoot, "ExitTo2DButton", "退回长卷 (Q)", font, 18,
                new Color(0.18f, 0.16f, 0.14f, 0.78f), HexColor("#F2E6CC"),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -78f), new Vector2(218f, 40f));

            // Bottom-center key hints
            GameObject hintGO = new GameObject("HudHintBar", typeof(RectTransform));
            hintGO.transform.SetParent(canvasRoot, false);
            RectTransform hrt = hintGO.GetComponent<RectTransform>();
            hrt.anchorMin = new Vector2(0.5f, 0f);
            hrt.anchorMax = new Vector2(0.5f, 0f);
            hrt.pivot = new Vector2(0.5f, 0f);
            hrt.anchoredPosition = new Vector2(0f, 22f);
            hrt.sizeDelta = new Vector2(960f, 40f);
            UnityEngine.UI.Image hbg = hintGO.AddComponent<UnityEngine.UI.Image>();
            hbg.color = new Color(0.16f, 0.14f, 0.12f, 0.65f);
            hbg.raycastTarget = false;
            hudHintText = CreateText(hintGO.transform, "HudHintText",
                "WASD 漫步  |  鼠标 环顾  |  E 模拟化解并退卷  |  Q / Backspace / Esc 退回长卷  |  Tab 解锁光标  |  F12 复位",
                font, 16, HexColor("#ECE0C6"), TextAnchor.MiddleCenter);
        }

        private static UnityEngine.UI.Text CreateText(Transform parent, string name, string content, Font font, int fontSize, Color color, TextAnchor align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            StretchFull(go.GetComponent<RectTransform>());
            UnityEngine.UI.Text txt = go.AddComponent<UnityEngine.UI.Text>();
            txt.text = content;
            txt.font = font;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.alignment = align;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            return txt;
        }

        private static UnityEngine.UI.Text CreateAnchoredText(Transform parent, string name, string content, Font font, int fontSize, Color color, Vector2 topLeftOffset, Vector2 size, TextAnchor align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = topLeftOffset;
            rt.sizeDelta = size;
            UnityEngine.UI.Text txt = go.AddComponent<UnityEngine.UI.Text>();
            txt.text = content;
            txt.font = font;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.alignment = align;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            return txt;
        }

        private static UnityEngine.UI.Button CreateButton(
            Transform parent, string name, string label, Font font, int fontSize,
            Color bgColor, Color textColor,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = anchorMax;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            UnityEngine.UI.Image img = go.AddComponent<UnityEngine.UI.Image>();
            img.color = bgColor;
            img.raycastTarget = true;

            UnityEngine.UI.Button btn = go.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;

            CreateText(go.transform, "Label", label, font, fontSize, textColor, TextAnchor.MiddleCenter);
            return btn;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void WireSerialized(Object target, System.Action<SerializedObject> edit)
        {
            SerializedObject so = new SerializedObject(target);
            edit(so);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetRef(SerializedObject so, string propName, Object value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop == null)
            {
                Debug.LogError($"[QingmingDemo] SerializedProperty '{propName}' not found on {so.targetObject.GetType().Name}");
                return;
            }
            prop.objectReferenceValue = value;
        }

        private static Color HexColor(string hex)
        {
            if (ColorUtility.TryParseHtmlString(hex, out Color c))
            {
                return c;
            }
            return Color.white;
        }
    }
}
