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
    /// One-click Editor builder for the upgraded 《画中一刻：虹桥疑案》 2D/3D transition & mediation prototype.
    /// Protects unsaved scenes, persists replaceable art/audio inside QingmingDemoConfig.asset,
    /// builds all three Light-Silk Filter layers (Global Volume + Depth-Laplacian Ink Outline + True Multiply Silk),
    /// and wires every UI & runtime reference cleanly.
    /// </summary>
    public static class QingmingDemoSetup
    {
        private const string RootFolder = "Assets/QingmingTransitionDemo";
        private const string GeneratedFolder = RootFolder + "/Generated";
        private const string ConfigsFolder = GeneratedFolder + "/Configs";
        private const string ScenePath = GeneratedFolder + "/QingmingTransitionDemo.unity";
        private const string ConfigPath = GeneratedFolder + "/QingmingDemoConfig.asset";
        private const string VolumeProfilePath = GeneratedFolder + "/SilkScrollVolumeProfile.asset";

        private const float ScrollWidth = 4320f;
        private const float ScrollHeight = 1080f;

        // 19.0m clear span Rainbow Bridge (matches 18–20m target)
        private const float BridgeHalfSpan = 9.5f;
        private const float BridgeHalfWidth = 2.6f;
        private const float BankTopY = 1.2f;
        private const float BridgeRise = 2.75f;

        [MenuItem("Tools/Qingming Demo/Build Transition Demo Scene")]
        public static void BuildTransitionDemoScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            BuildInternal(forceRegeneratePlaceholders: false);
        }

        [MenuItem("Tools/Qingming Demo/Regenerate Procedural Placeholder Art")]
        public static void RegeneratePlaceholderArt()
        {
            if (!EditorUtility.DisplayDialog(
                "重新生成占位美术",
                "将使用程序化算法重新生成占位长卷图、平顺版补丁、真迹对照图与古绢纹理（不影响已拖入的音效与正式 FBX）。是否继续？",
                "继续生成",
                "取消"))
            {
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            BuildInternal(forceRegeneratePlaceholders: true);
        }

        private static void BuildInternal(bool forceRegeneratePlaceholders)
        {
            EnsureFolder(RootFolder);
            EnsureFolder(GeneratedFolder);
            EnsureFolder(ConfigsFolder);

            // 1. Load or create persistent config asset + 3 modular CrisisCaseConfig assets
            QingmingDemoConfig config = LoadOrCreateConfig(forceRegeneratePlaceholders);
            CrisisCaseConfig caseBoat = config.crisisCases[0];
            CrisisCaseConfig caseBridge = config.crisisCases[1];
            CrisisCaseConfig caseSlope = config.crisisCases[2];

            Sprite hotspotGlowSprite = EnsureSpriteAsset(
                GeneratedFolder + "/Hotspot_Glow.png",
                () => ProceduralArtGenerator.GenerateHotspotGlowTexture(128),
                maxSize: 256,
                useMipmaps: false,
                forceRegenerate: forceRegeneratePlaceholders);

            Sprite sealSprite = EnsureSpriteAsset(
                GeneratedFolder + "/Seal_An.png",
                () => ProceduralArtGenerator.GenerateSealTexture(128),
                maxSize: 256,
                useMipmaps: false,
                forceRegenerate: forceRegeneratePlaceholders);

            // 2. Materials: ink wash transition, ripple layer swap, true Multiply silk overlay, camera ink outline, matte 3D graybox
            Material inkMat = CreateOrUpdateMaterial(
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
                    m.SetFloat("_TimeCreep", 0.18f);
                    m.SetFloat("_SilkAnisotropy", 0.16f);
                });

            Material portalDissolveMat = CreateOrUpdateMaterial(
                GeneratedFolder + "/Mat_UI_InkPortalDissolve.mat",
                "UI/InkPortalDissolve",
                m =>
                {
                    m.SetVector("_SliceUVTransform", new Vector4(1f, 1f, 0f, 0f));
                    m.SetFloat("_ScrollAspect", ScrollWidth / ScrollHeight);
                    m.SetFloat("_ScreenAspect", 16f / 9f);
                    m.SetFloat("_PortalProgress", 0f);
                    m.SetVector("_PortalOriginUV", new Vector4(0.55f, 0.5f, 0f, 0f));
                    m.SetVector("_PortalOriginScreenUV", new Vector4(0.5f, 0.5f, 0f, 0f));
                    m.SetFloat("_DiveWarp", 0f);
                    m.SetColor("_MistVeilColor", HexColor("#F0E3C7"));
                    m.SetColor("_InkRimColor", HexColor("#332921"));
                    m.SetColor("_TeaHaloColor", HexColor("#C2A87A"));
                    m.SetFloat("_NoiseScale", 6.5f);
                    m.SetFloat("_RimSoftness", 0.28f);
                });

            Material rippleMat = CreateOrUpdateMaterial(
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

            Material silkMultiplyMat = CreateOrUpdateMaterial(
                GeneratedFolder + "/Mat_UI_SilkMultiply.mat",
                "UI/SilkMultiplyOverlay",
                m =>
                {
                    m.SetFloat("_Intensity", config.silkGrainIntensity);
                    m.SetColor("_WarmTint", new Color(0.98f, 0.93f, 0.82f, 1f));
                });

            Material inkOutlineMat = CreateOrUpdateMaterial(
                GeneratedFolder + "/Mat_3D_CameraInkOutline.mat",
                "Qingming/CameraInkOutline",
                m =>
                {
                    m.SetColor("_OutlineColor", HexColor("#3B3026"));
                    m.SetFloat("_OutlineOpacity", 0.42f);
                    m.SetFloat("_OutlineThickness", 0.95f);
                    m.SetFloat("_DepthSensitivity", 14.0f);
                    m.SetFloat("_FadeDistance", 55.0f);
                    m.SetFloat("_TransitionBlur", 0f);
                    m.SetFloat("_TransitionVeil", 0f);
                    m.SetFloat("_OutlineEmphasis", 0f);
                    m.SetColor("_VeilColor", HexColor("#EBDFC2"));
                    m.SetVector("_BlurCenterUV", new Vector4(0.5f, 0.5f, 0f, 0f));
                });

            Material skyDomeMat = CreateOrUpdateMaterial(
                GeneratedFolder + "/Mat_3D_SongSkyDome.mat",
                "Qingming/SongScrollSkyDome",
                m =>
                {
                    m.SetColor("_ZenithColor", HexColor("#AFC0BC"));
                    m.SetColor("_HorizonColor", HexColor("#E8DAC0"));
                    m.SetColor("_GroundColor", HexColor("#D4C5A8"));
                    m.SetColor("_SunGlowColor", HexColor("#FFF0CC"));
                    m.SetVector("_SunDirection", new Vector4(0.58f, 0.42f, 0.69f, 0f));
                    m.SetColor("_CloudColor", HexColor("#F2EBDC"));
                    m.SetFloat("_CloudOpacity", 0.30f);
                });

            Texture2D moteTex = EnsureTextureAsset(
                GeneratedFolder + "/SilkMote.png",
                CreateSoftMoteTexture,
                TextureWrapMode.Clamp,
                forceRegenerate: forceRegeneratePlaceholders);
            Material moteMat = CreateParticleMoteMaterial(GeneratedFolder + "/Mat_3D_SilkMote.mat", moteTex);

            Dictionary<string, Material> mats = CreateMatteGrayboxMaterials();
            VolumeProfile volumeProfile = CreateOrUpdateVolumeProfile(VolumeProfilePath);

            // 3. Create single scene containing both 2D Scroll UI and 3D Rainbow Bridge graybox
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Font builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            SetupLightingAndFog();

            GameObject volumeGO = new GameObject("GlobalVolume");
            volumeGO.layer = 0;
            Volume volume = volumeGO.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1f;
            volume.sharedProfile = volumeProfile;

            // 3D World Root
            GameObject worldRoot = new GameObject("World3D_Root");
            BuildSkyDomeAndDustMotes(worldRoot.transform, skyDomeMat, moteMat);
            Transform npcBoat, npcBridge, npcSlope;
            Transform vignetteBoat = null, vignetteBridge = null, vignetteSlope = null;
            Transform boatTransform = null;
            List<Transform> riverRipples = new List<Transform>();
            List<Transform> shopBanners = new List<Transform>();
            if (config.custom3DWorldPrefab != null)
            {
                PrefabUtility.InstantiatePrefab(config.custom3DWorldPrefab, worldRoot.transform);
                npcBoat = CreateMarker(worldRoot.transform, "NPC_BoatCaptain", new Vector3(10.2f, BankTopY, -8.2f));
                npcBridge = CreateMarker(worldRoot.transform, "NPC_SedanLeader", new Vector3(-0.2f, BridgeRise + BankTopY, 0.35f));
                npcSlope = CreateMarker(worldRoot.transform, "NPC_CartDriver", new Vector3(-5.8f, BridgeDeckY(-5.8f), 0.25f));
            }
            else
            {
                BuildRiverAndBanks(worldRoot.transform, mats, riverRipples);
                BuildRainbowBridge(worldRoot.transform, mats);
                BuildRiverfrontShopsAndTrees(worldRoot.transform, mats, shopBanners);
                BuildCrisisVignettesAndNPCs(worldRoot.transform, mats, out npcBoat, out npcBridge, out npcSlope, out boatTransform, out vignetteBoat, out vignetteBridge, out vignetteSlope);
                BuildDiegeticCrowdStallsAndBounds(worldRoot.transform, mats);
            }

            QingmingWorldAnimator worldAnimator = worldRoot.AddComponent<QingmingWorldAnimator>();
            WireSerialized(worldAnimator, so =>
            {
                SetRef(so, "boatTransform", boatTransform);
                SerializedProperty bannersProp = so.FindProperty("bannerTransforms");
                bannersProp.arraySize = shopBanners.Count;
                for (int i = 0; i < shopBanners.Count; i++)
                {
                    bannersProp.GetArrayElementAtIndex(i).objectReferenceValue = shopBanners[i];
                }
                SerializedProperty ripplesProp = so.FindProperty("riverRipples");
                ripplesProp.arraySize = riverRipples.Count;
                for (int i = 0; i < riverRipples.Count; i++)
                {
                    ripplesProp.GetArrayElementAtIndex(i).objectReferenceValue = riverRipples[i];
                }
            });

            // Spawn & Look Targets (Match-Cut South-to-North +Z framing so -X=Left, 0=Center, +X=Right matches 2D scroll!)
            Transform spawnsRoot = new GameObject("SpawnPoints").transform;
            spawnsRoot.SetParent(worldRoot.transform, false);

            Transform spawnBoat = CreateMarker(spawnsRoot, "Spawn_Boat", new Vector3(9.8f, BankTopY, -12.2f));
            Transform lookBoat = CreateMarker(spawnsRoot, "Look_Boat", new Vector3(3.4f, 2.35f, -3.4f));

            Transform spawnBridge = CreateMarker(spawnsRoot, "Spawn_BridgeTop", new Vector3(-3.8f, BridgeDeckY(-3.8f), -1.65f));
            Transform lookBridge = CreateMarker(spawnsRoot, "Look_BridgeTop", new Vector3(0.0f, BridgeRise + BankTopY + 1.05f, 0.35f));

            Transform spawnSlope = CreateMarker(spawnsRoot, "Spawn_SlopeCart", new Vector3(-11.2f, BankTopY, -3.1f));
            Transform lookSlope = CreateMarker(spawnsRoot, "Look_SlopeCart", new Vector3(-5.6f, BridgeDeckY(-5.6f) + 0.95f, 0.25f));

            // Player Rig
            GameObject playerRig = new GameObject("PlayerRig");
            playerRig.transform.position = spawnBridge.position;
            CharacterController cc = playerRig.AddComponent<CharacterController>();
            cc.height = 1.75f;
            cc.radius = 0.34f;
            cc.center = new Vector3(0f, 0.875f, 0f);
            cc.slopeLimit = 50f;
            cc.stepOffset = 0.45f;
            cc.skinWidth = 0.02f;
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
            camera3D.farClipPlane = 260f;
            camera3D.fieldOfView = 58f;
            UniversalAdditionalCameraData cam3DData = cam3DGO.AddComponent<UniversalAdditionalCameraData>();
            cam3DData.renderPostProcessing = true;
            cam3DData.requiresDepthTexture = true;
            cam3DData.requiresColorTexture = true;
            cam3DData.volumeLayerMask = ~0;
            cam3DData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            AudioListener listener3D = cam3DGO.AddComponent<AudioListener>();
            camera3D.enabled = false;
            listener3D.enabled = false;

            // Layer 2 of Light-Silk Filter: camera-parented ultra-fine depth-Laplacian ink outline quad (zero modification to PC_Renderer.asset!)
            GameObject outlineQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            outlineQuad.name = "InkOutlineQuad";
            Object.DestroyImmediate(outlineQuad.GetComponent<Collider>());
            outlineQuad.transform.SetParent(cam3DGO.transform, false);
            outlineQuad.transform.localPosition = new Vector3(0f, 0f, 0.20f);
            outlineQuad.transform.localScale = new Vector3(1.6f, 0.9f, 1f);
            Renderer outlineRenderer = outlineQuad.GetComponent<Renderer>();
            outlineRenderer.sharedMaterial = inkOutlineMat;
            outlineRenderer.shadowCastingMode = ShadowCastingMode.Off;
            outlineRenderer.receiveShadows = false;

            WireSerialized(fpsController, so =>
            {
                SetRef(so, "cameraPivot", cameraPivot.transform);
                SetRef(so, "playerCamera", camera3D);
            });

            // 2D Backdrop Camera
            GameObject cam2DGO = new GameObject("ScrollBackdropCamera");
            Camera scrollBackdropCam = cam2DGO.AddComponent<Camera>();
            scrollBackdropCam.clearFlags = CameraClearFlags.SolidColor;
            scrollBackdropCam.backgroundColor = HexColor("#DDD2BC");
            scrollBackdropCam.cullingMask = 0;
            scrollBackdropCam.depth = -10f;
            UniversalAdditionalCameraData cam2DData = cam2DGO.AddComponent<UniversalAdditionalCameraData>();
            cam2DData.renderPostProcessing = false;
            AudioListener listener2D = cam2DGO.AddComponent<AudioListener>();

            // Audio Root
            AudioCrossfadeController audioController = BuildAudioRoot(worldRoot.transform);

            // EventSystem (New Input System with explicit AssignDefaultActions)
            BuildEventSystem();

            // Layer 3 of Light-Silk Filter: True Multiply silk grain overlay unified across BOTH 2D scroll (10) & 3D scene (below HUD 20)
            Canvas silkGrainCanvas = CreateOverlayCanvas("SilkGrainCanvas", 15);
            GameObject grainGO = new GameObject("SilkGrainOverlay", typeof(RectTransform));
            grainGO.transform.SetParent(silkGrainCanvas.transform, false);
            StretchFull(grainGO.GetComponent<RectTransform>());
            UnityEngine.UI.RawImage silkGrainImage = grainGO.AddComponent<UnityEngine.UI.RawImage>();
            silkGrainImage.texture = config.silkGrainTexture;
            silkGrainImage.uvRect = new Rect(0f, 0f, 7.5f, 4.2f);
            silkGrainImage.material = silkMultiplyMat;
            silkGrainImage.color = Color.white;
            silkGrainImage.raycastTarget = false;

            // 2D Scroll Canvas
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
            scrollImage.sprite = config.scrollFullSprite;
            scrollImage.material = portalDissolveMat;
            scrollImage.preserveAspect = false;
            scrollImage.color = Color.white;
            scrollImage.raycastTarget = true;

            GameObject slicesGO = new GameObject("SlicesContainer", typeof(RectTransform));
            slicesGO.transform.SetParent(contentRT, false);
            RectTransform slicesRT = slicesGO.GetComponent<RectTransform>();
            StretchFull(slicesRT);

            WireSerialized(mapViewer, so =>
            {
                SetRef(so, "viewportRect", viewportRT);
                SetRef(so, "viewportBackdropImage", vpBg);
                SetRef(so, "contentRect", contentRT);
                SetRef(so, "scrollMapImage", scrollImage);
                SetRef(so, "slicesContainer", slicesRT);
            });

            // 3 Hotspots driven by standalone CrisisCaseConfig ScriptableObjects
            ScrollHotspotItem hsBoat = CreateHotspot(
                contentRT, builtinFont, hotspotGlowSprite, sealSprite, rippleMat,
                caseBoat, spawnBoat, lookBoat, npcBoat, vignetteBoat != null ? vignetteBoat.gameObject : null);

            ScrollHotspotItem hsBridge = CreateHotspot(
                contentRT, builtinFont, hotspotGlowSprite, sealSprite, rippleMat,
                caseBridge, spawnBridge, lookBridge, npcBridge, vignetteBridge != null ? vignetteBridge.gameObject : null);

            ScrollHotspotItem hsSlope = CreateHotspot(
                contentRT, builtinFont, hotspotGlowSprite, sealSprite, rippleMat,
                caseSlope, spawnSlope, lookSlope, npcSlope, vignetteSlope != null ? vignetteSlope.gameObject : null);

            // Classical header plaque & bottom hint bar wrapped in CanvasGroup so they fade out during Portal dive
            GameObject chromeGO = new GameObject("ScrollChromeGroup", typeof(RectTransform));
            chromeGO.transform.SetParent(scrollCanvas.transform, false);
            StretchFull(chromeGO.GetComponent<RectTransform>());
            CanvasGroup scrollChromeCG = chromeGO.AddComponent<CanvasGroup>();
            BuildScrollFrameUI(chromeGO.transform, builtinFont, out UnityEngine.UI.Button openColophonBtn, out UnityEngine.UI.Text openColophonLabel, out UnityEngine.UI.Image openColophonBg, out UnityEngine.UI.Text scrollStatusText);

            // Floating info card
            BuildFloatingInfoCard(
                scrollCanvas.transform, builtinFont,
                out GameObject infoCardRoot,
                out UnityEngine.UI.Text cardTitle,
                out UnityEngine.UI.Text cardSubtitle,
                out UnityEngine.UI.Text cardDesc,
                out UnityEngine.UI.Button enterBtn,
                out UnityEngine.UI.Button closeCardBtn);

            // 3D HUD Canvas
            Canvas hud3DCanvas = CreateOverlayCanvas("Hud3DCanvas", 20);
            BuildHud3DAndDialogue(
                hud3DCanvas.transform, builtinFont, sealSprite,
                out CanvasGroup captionGroup,
                out UnityEngine.UI.Text captionText,
                out UnityEngine.UI.Button resolveExitBtn,
                out UnityEngine.UI.Button exit2DBtn,
                out UnityEngine.UI.Text hudHintText,
                out GameObject interactPromptRoot,
                out UnityEngine.UI.Text interactPromptText,
                out GameObject refWinRoot,
                out UnityEngine.UI.Image refDetailImg,
                out UnityEngine.UI.Text refTitleText,
                out UnityEngine.UI.Text refTipText,
                out UnityEngine.UI.Button refToggleBtn,
                out GameObject dialogueRoot,
                out UnityEngine.UI.Text dlgNpcName,
                out UnityEngine.UI.Text dlgEmoState,
                out UnityEngine.UI.Text dlgRound,
                out UnityEngine.UI.Image dlgEmoFill,
                out UnityEngine.UI.Text dlgEmoVal,
                out UnityEngine.UI.Image dlgResFill,
                out UnityEngine.UI.Text dlgResVal,
                out UnityEngine.UI.Text dlgReply,
                out UnityEngine.UI.Text dlgDuplicateNotice,
                out UnityEngine.UI.Text dlgJsonDebug,
                out UnityEngine.UI.Button[] strategyBtns,
                out UnityEngine.UI.Text[] strategyLabels,
                out UnityEngine.UI.InputField inputField,
                out UnityEngine.UI.Button submitBtn,
                out UnityEngine.UI.Button voiceBtn,
                out UnityEngine.UI.Text voiceLabel,
                out UnityEngine.UI.Button closeDlgBtn);
            hud3DCanvas.gameObject.SetActive(false);

            // Staff Reset HUD Canvas (semi-transparent corner button visible in ALL states)
            Canvas staffHudCanvas = CreateOverlayCanvas("StaffHudCanvas", 95);
            UnityEngine.UI.Button staffResetBtn = CreateButton(
                staffHudCanvas.transform, "StaffResetButton", "重置演示 (F12)", builtinFont, 14,
                new Color(0.18f, 0.16f, 0.14f, 0.62f), new Color(0.95f, 0.90f, 0.80f, 0.88f),
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 16f), new Vector2(138f, 34f),
                customPivot: new Vector2(0f, 0f));

            // DemoController (ExperienceStateMachine + ScrollTransitionController + DialogueAndReferenceUIController + ColophonController + ChineseSafeFontApplier)
            GameObject controllerGO = new GameObject("DemoController");

            // Act 6: Tail Colophon Panel on ScrollCanvas (controller mounted on always-active DemoController)
            BuildColophonPanel(
                controllerGO,
                scrollCanvas.transform, builtinFont, sealSprite,
                chromeGO, staffResetBtn.gameObject,
                out ColophonController colophonController);

            // Ink Wash Transition Overlay Canvas (topmost)
            Canvas inkOverlayCanvas = CreateOverlayCanvas("InkOverlayCanvas", 100);
            GameObject inkGO = new GameObject("InkTransitionOverlay", typeof(RectTransform));
            inkGO.transform.SetParent(inkOverlayCanvas.transform, false);
            StretchFull(inkGO.GetComponent<RectTransform>());
            UnityEngine.UI.RawImage inkOverlayImage = inkGO.AddComponent<UnityEngine.UI.RawImage>();
            inkOverlayImage.texture = Texture2D.whiteTexture;
            inkOverlayImage.material = inkMat;
            inkOverlayImage.color = Color.white;
            inkOverlayImage.raycastTarget = false;

            ChineseSafeFontApplier fontApplier = controllerGO.AddComponent<ChineseSafeFontApplier>();
            WireSerialized(fontApplier, so =>
            {
                SetRef(so, "customChineseFont", config.customChineseFont);
                SerializedProperty rootsProp = so.FindProperty("targetRoots");
                rootsProp.arraySize = 4;
                rootsProp.GetArrayElementAtIndex(0).objectReferenceValue = scrollCanvas.gameObject;
                rootsProp.GetArrayElementAtIndex(1).objectReferenceValue = hud3DCanvas.gameObject;
                rootsProp.GetArrayElementAtIndex(2).objectReferenceValue = staffHudCanvas.gameObject;
                rootsProp.GetArrayElementAtIndex(3).objectReferenceValue = inkOverlayCanvas.gameObject;
            });

            ExperienceStateMachine stateMachine = controllerGO.AddComponent<ExperienceStateMachine>();
            UnityEngine.UI.GraphicRaycaster scrollRaycaster = scrollCanvas.GetComponent<UnityEngine.UI.GraphicRaycaster>();
            WireSerialized(stateMachine, so =>
            {
                SetRef(so, "scrollCanvasRaycaster", scrollRaycaster);
                SetRef(so, "playerController", fpsController);
                SetRef(so, "playerCharacterController", cc);
                SetRef(so, "worldAnimator", worldAnimator);
                SetRef(so, "audioController", audioController);
            });

            DialogueAndReferenceUIController dlgController = controllerGO.AddComponent<DialogueAndReferenceUIController>();
            WireSerialized(dlgController, so =>
            {
                SetRef(so, "interactPromptRoot", interactPromptRoot);
                SetRef(so, "interactPromptText", interactPromptText);
                SetRef(so, "referenceWindowRoot", refWinRoot);
                SetRef(so, "referenceDetailImage", refDetailImg);
                SetRef(so, "referenceTitleText", refTitleText);
                SetRef(so, "referenceTipText", refTipText);
                SetRef(so, "referenceToggleBtn", refToggleBtn);
                SetRef(so, "dialoguePanelRoot", dialogueRoot);
                SetRef(so, "dialogueNpcNameText", dlgNpcName);
                SetRef(so, "dialogueEmotionStateText", dlgEmoState);
                SetRef(so, "dialogueRoundText", dlgRound);
                SetRef(so, "emotionBarFill", dlgEmoFill);
                SetRef(so, "emotionValueText", dlgEmoVal);
                SetRef(so, "resolutionBarFill", dlgResFill);
                SetRef(so, "resolutionValueText", dlgResVal);
                SetRef(so, "dialogueReplyText", dlgReply);
                SetRef(so, "duplicateNoticeText", dlgDuplicateNotice);
                SetRef(so, "dialogueJsonDebugText", dlgJsonDebug);

                SerializedProperty sBtns = so.FindProperty("strategyButtons");
                sBtns.arraySize = strategyBtns.Length;
                SerializedProperty sLbls = so.FindProperty("strategyButtonLabels");
                sLbls.arraySize = strategyLabels.Length;
                for (int i = 0; i < strategyBtns.Length; i++)
                {
                    sBtns.GetArrayElementAtIndex(i).objectReferenceValue = strategyBtns[i];
                    sLbls.GetArrayElementAtIndex(i).objectReferenceValue = strategyLabels[i];
                }

                SetRef(so, "playerInputField", inputField);
                SetRef(so, "submitInputButton", submitBtn);
                SetRef(so, "voiceSimButton", voiceBtn);
                SetRef(so, "voiceSimLabel", voiceLabel);
                SetRef(so, "closeDialogueButton", closeDlgBtn);
            });

            ScrollTransitionController controller = controllerGO.AddComponent<ScrollTransitionController>();
            WireSerialized(controller, so =>
            {
                SetRef(so, "demoConfig", config);
                SetRef(so, "stateMachine", stateMachine);
                SetRef(so, "colophonController", colophonController);
                SetRef(so, "worldAnimator", worldAnimator);
                SetRef(so, "world3DRoot", worldRoot.transform);
                so.FindProperty("exhibitionMode").enumValueIndex = (int)config.exhibitionMode;

                SetRef(so, "scrollMapSprite", config.scrollFullSprite);
                SetRef(so, "silkGrainTexture", config.silkGrainTexture);
                so.FindProperty("silkGrainAlpha").floatValue = config.silkGrainIntensity;
                SetRef(so, "customChineseFont", config.customChineseFont);
                SetRef(so, "scrollBgmClip", config.scrollBgmClip);
                SetRef(so, "brushDipClip", config.brushDipClip);
                SetRef(so, "resolveSealClip", config.resolveSealClip);
                SetRef(so, "riverAmbience3DClip", config.riverAmbience3DClip);
                SetRef(so, "crowdAmbience3DClip", config.crowdAmbience3DClip);

                SetRef(so, "inkOutlineQuadRenderer", outlineRenderer);

                SetRef(so, "scrollMapViewer", mapViewer);
                SerializedProperty hsProp = so.FindProperty("hotspots");
                hsProp.arraySize = 3;
                hsProp.GetArrayElementAtIndex(0).objectReferenceValue = hsBoat;
                hsProp.GetArrayElementAtIndex(1).objectReferenceValue = hsBridge;
                hsProp.GetArrayElementAtIndex(2).objectReferenceValue = hsSlope;

                SetRef(so, "dialogueAndRefUI", dlgController);
                SetRef(so, "scrollCanvas", scrollCanvas);
                SetRef(so, "scrollChromeCanvasGroup", scrollChromeCG);
                SetRef(so, "hud3DCanvas", hud3DCanvas);
                SetRef(so, "inkOverlayCanvas", inkOverlayCanvas);
                SetRef(so, "inkOverlayImage", inkOverlayImage);
                SetRef(so, "inkMaterialTemplate", inkMat);
                SetRef(so, "portalDissolveMaterialTemplate", portalDissolveMat);
                SetRef(so, "silkGrainOverlayImage", silkGrainImage);
                SetRef(so, "silkMultiplyMaterialTemplate", silkMultiplyMat);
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
                SetRef(so, "openColophonButton", openColophonBtn);
                SetRef(so, "openColophonButtonLabel", openColophonLabel);
                SetRef(so, "openColophonButtonBg", openColophonBg);
                SetRef(so, "scrollStatusText", scrollStatusText);
                SetRef(so, "staffResetButton", staffResetBtn);

                SetRef(so, "arrivalCaptionGroup", captionGroup);
                SetRef(so, "arrivalCaptionText", captionText);
                SetRef(so, "resolveAndExitButton", resolveExitBtn);
                SetRef(so, "exitTo2DButton", exit2DBtn);
                SetRef(so, "hudHintText", hudHintText);
            });

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Object sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            Selection.activeObject = sceneAsset;
            EditorGUIUtility.PingObject(sceneAsset);

            Debug.Log(
                "[QingmingDemo] 《画中一刻：虹桥疑案》v1.1 架构升级场景搭建完成！\n" +
                $"场景：{ScenePath}  |  主配置：{ConfigPath}  |  案件配置：{ConfigsFolder}/Case_*.asset\n" +
                "• 7 状态机 + 2D 严格隔离 + UI 射线锁 + 3 处独立 CrisisCaseConfig（支持一键 isEnabled 开关）\n" +
                "• 双模式(SingleCaseQuickPlay/FullScrollMode) + 角落【重置演示】按钮 + 120s 智能待机（Dialogue 暂停）\n" +
                "• 9 字段 JSON 对话契约 + 重复句防刷分 + 确定性三维度计分与 PNG 区域裁剪导出纪念长图");
        }

        // -------------------------------------------------------------------------
        // Persistent Config & Procedural Asset Helpers
        // -------------------------------------------------------------------------

        private static QingmingDemoConfig LoadOrCreateConfig(bool forceRegenerate)
        {
            QingmingDemoConfig config = AssetDatabase.LoadAssetAtPath<QingmingDemoConfig>(ConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<QingmingDemoConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
            }

            if (config.peacefulSprites == null || config.peacefulSprites.Length < 3)
            {
                config.peacefulSprites = new Sprite[3];
            }
            if (config.originalDetailSprites == null || config.originalDetailSprites.Length < 3)
            {
                config.originalDetailSprites = new Sprite[3];
            }

            if (config.scrollFullSprite == null || forceRegenerate)
            {
                config.scrollFullSprite = EnsureSpriteAsset(
                    GeneratedFolder + "/PlaceholderScroll_4x1.png",
                    () => ProceduralArtGenerator.GeneratePlaceholderScrollTexture(4096, 1024),
                    maxSize: 4096,
                    useMipmaps: true,
                    forceRegenerate: forceRegenerate);
            }

            if (config.silkGrainTexture == null || forceRegenerate)
            {
                config.silkGrainTexture = EnsureTextureAsset(
                    GeneratedFolder + "/SilkGrain_Seamless.png",
                    () => ProceduralArtGenerator.GenerateSilkGrainTexture(256),
                    TextureWrapMode.Repeat,
                    forceRegenerate);
            }

            string[] peacefulNames = { "Peaceful_Boat", "Peaceful_BridgeTop", "Peaceful_SlopeCart" };
            string[] detailNames = { "DetailCrop_Boat", "DetailCrop_BridgeTop", "DetailCrop_SlopeCart" };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                if (config.peacefulSprites[i] == null || forceRegenerate)
                {
                    config.peacefulSprites[i] = EnsureSpriteAsset(
                        $"{GeneratedFolder}/{peacefulNames[i]}.png",
                        () => ProceduralArtGenerator.GeneratePeacefulPatchTexture(idx, 320),
                        maxSize: 512,
                        useMipmaps: true,
                        forceRegenerate: forceRegenerate);
                }
                if (config.originalDetailSprites[i] == null || forceRegenerate)
                {
                    config.originalDetailSprites[i] = EnsureSpriteAsset(
                        $"{GeneratedFolder}/{detailNames[i]}.png",
                        () => ProceduralArtGenerator.GenerateOriginalDetailCropTexture(idx, 320),
                        maxSize: 512,
                        useMipmaps: false,
                        forceRegenerate: forceRegenerate);
                }
            }

            config.crisisCases = new List<CrisisCaseConfig>
            {
                LoadOrCreateCrisisCase(
                    ConfigsFolder + "/Case_Boat.asset",
                    "Boat", "船桅危悬", "桥下右侧漕船",
                    "逆水漕船未及时放桅，眼看就要撞上虹桥拱顶。",
                    "船工齐力放倒高桅，漕船安然穿拱而过。",
                    "宋代漕运误期要罚扣银钱，但撞损官桥赔责更重；先抓抛缆稳住船身，再合力放倒高桅，方为上策。",
                    ProceduralArtGenerator.BoatUV,
                    config.peacefulSprites[0],
                    config.originalDetailSprites[0],
                    "Spawn_Boat", "Look_Boat", "Boat_Crisis", "NPC_BoatCaptain",
                    "焦急的船老大",
                    "哎哟！汴河水急，这船官粮误了申时交割东家非剥了我的皮不可……你站桥头嚷嚷什么，哪有工夫慢腾腾放桅！",
                    new[]
                    {
                        "风急浪高，我手下弟兄都在盯着缆绳，客官可有稳船之法？",
                        "您说的也有几分道理……若桥上真能抛缆帮一把，我便敢叫人缓放桅杆。",
                        "事不宜迟，大伙齐心先稳船身，再按一二三放倒高桅！"
                    },
                    forceRegenerate),
                LoadOrCreateCrisisCase(
                    ConfigsFolder + "/Case_BridgeTop.asset",
                    "BridgeTop", "桥顶争道", "桥顶中央",
                    "文官轿马迎面相逢，桥顶狭窄互不相让，险象环生。",
                    "行人各自退让半步，轿马秩序井然交错通行。",
                    "宋代官场最重体面，切忌硬喝；借“急公好义、腾出桥面救桥下危船”递台阶，反能保全双方风度。",
                    ProceduralArtGenerator.BridgeTopUV,
                    config.peacefulSprites[1],
                    config.originalDetailSprites[1],
                    "Spawn_BridgeTop", "Look_BridgeTop", "Top_Conflict", "NPC_SedanLeader",
                    "文官轿夫头领",
                    "休得无礼！我家大人奉差过桥，对面那武官马队仗着人多寸步不让，难道要我文官大轿先倒退丢了体面？",
                    new[]
                    {
                        "主家礼数不可轻废，客官若只想强压，怕是更难劝动。",
                        "倘若能保全府上体面，又不耽误桥下救急，我等倒愿听您一劝。",
                        "既是为救桥下危船、成全仁义美名，我等先退半步又何妨！"
                    },
                    forceRegenerate),
                LoadOrCreateCrisisCase(
                    ConfigsFolder + "/Case_SlopeCart.asset",
                    "SlopeCart", "陡坡惊车", "桥坡左侧",
                    "重载大车行至陡坡险些失控滑落，路人急忙拉拽。",
                    "众人合力稳住车辕与拉绳，货车平稳顺坡下行。",
                    "满载瓷器的货车在下坡时不可硬顶；先安抚脚夫“人安货才能保”，借木楔垫轮并招呼众人拉尾减重。",
                    ProceduralArtGenerator.SlopeCartUV,
                    config.peacefulSprites[2],
                    config.originalDetailSprites[2],
                    "Spawn_SlopeCart", "Look_SlopeCart", "Slope_Cart", "NPC_CartDriver",
                    "惊慌的拉车脚夫",
                    "糟了糟了！车上全是贵重瓷器，下坡太陡拽不住了！万一翻了车我一辈子也赔不起呀！",
                    new[]
                    {
                        "车太重了，我双腿发软，得先找东西垫住车轮才行！",
                        "有人帮着拉车尾减重，我这口气总算缓过来一点。",
                        "快拿木楔垫轮，大伙拉紧绳索，稳住车辕慢慢溜下坡！"
                    },
                    forceRegenerate)
            };

            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            return config;
        }

        private static CrisisCaseConfig LoadOrCreateCrisisCase(
            string assetPath,
            string caseId,
            string title,
            string subtitle,
            string briefPrompt,
            string peacefulDescription,
            string historicalTip,
            Vector2 normalizedPos,
            Sprite calmSprite,
            Sprite detailSprite,
            string spawnName,
            string lookName,
            string vignetteName,
            string npcObjName,
            string npcName,
            string openingLine,
            string[] fallbackLines,
            bool forceRegenerate)
        {
            CrisisCaseConfig cfg = AssetDatabase.LoadAssetAtPath<CrisisCaseConfig>(assetPath);
            bool isNew = cfg == null;
            if (isNew)
            {
                cfg = ScriptableObject.CreateInstance<CrisisCaseConfig>();
                cfg.isEnabled = true;
                cfg.calmLayerAnchoredRect = new Rect(0f, 0f, 340f, 340f);
                AssetDatabase.CreateAsset(cfg, assetPath);
            }

            if (isNew || forceRegenerate)
            {
                cfg.caseId = caseId;
                cfg.title = title;
                cfg.subtitle = subtitle;
                cfg.briefPrompt = briefPrompt;
                cfg.peacefulDescription = peacefulDescription;
                cfg.historicalTip = historicalTip;
                cfg.hotspotNormalizedPos = normalizedPos;
                cfg.spawnPointName = spawnName;
                cfg.lookTargetName = lookName;
                cfg.vignetteRootName = vignetteName;
                cfg.npcObjectName = npcObjName;
                cfg.npcName = npcName;
                cfg.openingLine = openingLine;
                cfg.fallbackScriptLines = fallbackLines;
                if (isNew)
                {
                    cfg.calmLayerAnchoredRect = new Rect(0f, 0f, 340f, 340f);
                }
            }

            if (cfg.calmLayerSprite == null || forceRegenerate)
            {
                cfg.calmLayerSprite = calmSprite;
            }
            if (cfg.originalDetailSprite == null || forceRegenerate)
            {
                cfg.originalDetailSprite = detailSprite;
            }

            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace("\\", "/");
            string leaf = Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        private static Texture2D EnsureTextureAsset(string assetPath, System.Func<Texture2D> factory, TextureWrapMode wrapMode, bool forceRegenerate)
        {
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (existing != null && !forceRegenerate) return existing;

            Texture2D generated = factory();
            File.WriteAllBytes(assetPath, generated.EncodeToPNG());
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

        private static Sprite EnsureSpriteAsset(string assetPath, System.Func<Texture2D> factory, int maxSize, bool useMipmaps, bool forceRegenerate)
        {
            Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (existing != null && !forceRegenerate) return existing;

            Texture2D generated = factory();
            File.WriteAllBytes(assetPath, generated.EncodeToPNG());
            Object.DestroyImmediate(generated);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = useMipmaps ? FilterMode.Trilinear : FilterMode.Bilinear;
                importer.mipmapEnabled = useMipmaps;
                importer.anisoLevel = useMipmaps ? 4 : 1;
                importer.maxTextureSize = maxSize;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static Material CreateOrUpdateMaterial(string path, string shaderName, System.Action<Material> configure)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogError($"[QingmingDemo] 未找到 Shader: {shaderName}，请确认 Shader 编译无误。");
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
            dict["FigureNpc"] = CreateLitMatte("Mat_3D_FigureNpc", "#9A4A36", 0.10f);
            dict["Cart"] = CreateLitMatte("Mat_3D_Cart", "#7E5D3D", 0.10f);
            return dict;
        }

        private static Material CreateLitMatte(string matName, string hex, float smoothness)
        {
            string path = $"{GeneratedFolder}/{matName}.mat";
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null) litShader = Shader.Find("Standard");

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
            colorAdj.postExposure.value = 0.14f;
            colorAdj.contrast.overrideState = true;
            colorAdj.contrast.value = 6f;
            colorAdj.saturation.overrideState = true;
            colorAdj.saturation.value = -14f;
            colorAdj.colorFilter.overrideState = true;
            colorAdj.colorFilter.value = HexColor("#FFF8E8");
            AssetDatabase.AddObjectToAsset(colorAdj, profile);

            WhiteBalance wb = profile.Add<WhiteBalance>(true);
            wb.temperature.overrideState = true;
            wb.temperature.value = 16f;
            wb.tint.overrideState = true;
            wb.tint.value = 2f;
            AssetDatabase.AddObjectToAsset(wb, profile);

            Bloom bloom = profile.Add<Bloom>(true);
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 0.88f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.30f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.72f;
            bloom.tint.overrideState = true;
            bloom.tint.value = HexColor("#FFECC4");
            AssetDatabase.AddObjectToAsset(bloom, profile);

            SplitToning splitToning = profile.Add<SplitToning>(true);
            splitToning.highlights.overrideState = true;
            splitToning.highlights.value = HexColor("#FFEED0");
            splitToning.shadows.overrideState = true;
            splitToning.shadows.value = HexColor("#5D6A68");
            splitToning.balance.overrideState = true;
            splitToning.balance.value = -12f;
            AssetDatabase.AddObjectToAsset(splitToning, profile);

            Vignette vignette = profile.Add<Vignette>(true);
            vignette.color.overrideState = true;
            vignette.color.value = HexColor("#2E251C");
            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0.22f;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = 0.52f;
            AssetDatabase.AddObjectToAsset(vignette, profile);

            FilmGrain filmGrain = profile.Add<FilmGrain>(true);
            filmGrain.type.overrideState = true;
            filmGrain.type.value = FilmGrainLookup.Thin1;
            filmGrain.intensity.overrideState = true;
            filmGrain.intensity.value = 0.12f;
            filmGrain.response.overrideState = true;
            filmGrain.response.value = 0.80f;
            AssetDatabase.AddObjectToAsset(filmGrain, profile);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        // -------------------------------------------------------------------------
        // 3D Graybox World Construction (19m Rainbow Bridge + NPCs + Diegetic Barriers)
        // -------------------------------------------------------------------------

        private static void SetupLightingAndFog()
        {
            // Golden low-afternoon key sun for sculpted Song-dynasty shadows
            GameObject sunGO = new GameObject("Directional Light");
            Light sun = sunGO.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = HexColor("#FFEDD0");
            sun.intensity = 1.65f;
            sun.shadows = LightShadows.Soft;
            sunGO.transform.rotation = Quaternion.Euler(32f, -38f, 0f);

            // Subtle cool celadon sky bounce rim light for painterly warm-vs-cool depth
            GameObject rimGO = new GameObject("CeladonSkyFillLight");
            Light rim = rimGO.AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.color = HexColor("#BFD4D0");
            rim.intensity = 0.42f;
            rim.shadows = LightShadows.None;
            rimGO.transform.rotation = Quaternion.Euler(24f, 148f, 0f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = HexColor("#DCE2DD");
            RenderSettings.ambientEquatorColor = HexColor("#D2C4A9");
            RenderSettings.ambientGroundColor = HexColor("#8E836E");

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = HexColor("#DFD3BC");
            RenderSettings.fogDensity = 0.0125f;
        }

        private static Texture2D CreateSoftMoteTexture()
        {
            int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (float)y / (size - 1) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / (size - 1) * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.Clamp01(Mathf.Exp(-r * r * 4.5f) * (1f - Mathf.Clamp01((r - 0.55f) / 0.45f)));
                    px[y * size + x] = new Color(1f, 0.96f, 0.86f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Material CreateParticleMoteMaterial(string path, Texture2D moteTex)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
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
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", moteTex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", moteTex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(1f, 0.93f, 0.78f, 0.42f));
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            mat.renderQueue = 3000;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void BuildSkyDomeAndDustMotes(Transform parent, Material skyDomeMat, Material moteMat)
        {
            // Gradient Song sky dome (celadon zenith + warm silk horizon + soft sun halo + drifting clouds)
            GameObject dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.name = "SongScrollSkyDome";
            Object.DestroyImmediate(dome.GetComponent<Collider>());
            dome.transform.SetParent(parent, false);
            dome.transform.localPosition = Vector3.zero;
            dome.transform.localScale = Vector3.one * 180f;
            Renderer dr = dome.GetComponent<Renderer>();
            dr.sharedMaterial = skyDomeMat;
            dr.shadowCastingMode = ShadowCastingMode.Off;
            dr.receiveShadows = false;

            // Drifting sunlit silk-dust & river-mist motes around the Rainbow Bridge
            GameObject psGO = new GameObject("SilkDustMotes");
            psGO.transform.SetParent(parent, false);
            psGO.transform.position = new Vector3(0f, 3.8f, -2.5f);
            ParticleSystem ps = psGO.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6.0f, 11.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.10f, 0.28f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.94f, 0.79f, 0.26f),
                new Color(0.95f, 0.89f, 0.76f, 0.48f));
            main.maxParticles = 140;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 16f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(32f, 9f, 30f);

            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = 0.12f;
            velocity.y = 0.05f;
            velocity.z = 0.18f;

            var colorOverLife = ps.colorOverLifetime;
            colorOverLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            colorOverLife.color = grad;

            ParticleSystemRenderer psr = psGO.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = moteMat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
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

        private static void BuildRiverAndBanks(Transform parent, Dictionary<string, Material> mats, List<Transform> riverRipplesOut)
        {
            Transform root = new GameObject("RiverAndBanks").transform;
            root.SetParent(parent, false);

            CreateBox(root, "RiverSurface", new Vector3(0f, -0.05f, 0f), new Vector3(21f, 0.1f, 140f), Vector3.zero, mats["Water"], withCollider: false);

            for (int i = -6; i <= 6; i++)
            {
                float z = i * 9f + (i % 2 == 0 ? 1.5f : -1.5f);
                float x = (i % 3 - 1) * 2.8f;
                GameObject rip = CreateBox(root, $"RiverRipple_{i + 6}", new Vector3(x, 0.015f, z), new Vector3(3.0f, 0.02f, 0.16f), Vector3.zero, mats["Ground"], withCollider: false);
                riverRipplesOut.Add(rip.transform);
            }

            CreateBox(root, "WestBankGround", new Vector3(-24.5f, BankTopY * 0.5f, 0f), new Vector3(30f, BankTopY, 140f), Vector3.zero, mats["Ground"], withCollider: true);
            CreateBox(root, "EastBankGround", new Vector3(24.5f, BankTopY * 0.5f, 0f), new Vector3(30f, BankTopY, 140f), Vector3.zero, mats["Ground"], withCollider: true);

            // Flush stone embankments matching BankTopY
            CreateBox(root, "WestEmbankment", new Vector3(-9.75f, BankTopY * 0.5f, 0f), new Vector3(0.6f, BankTopY, 140f), Vector3.zero, mats["Stone"], withCollider: true);
            CreateBox(root, "EastEmbankment", new Vector3(9.75f, BankTopY * 0.5f, 0f), new Vector3(0.6f, BankTopY, 140f), Vector3.zero, mats["Stone"], withCollider: true);

            // South-East quay for Match-Cut Boat_Crisis viewing & NPC_BoatCaptain
            CreateBox(root, "EastBoatViewingQuay", new Vector3(11.2f, BankTopY * 0.5f, -9.8f), new Vector3(4.8f, BankTopY, 8.4f), Vector3.zero, mats["Stone"], withCollider: true);
        }

        private static void BuildRainbowBridge(Transform parent, Dictionary<string, Material> mats)
        {
            Transform root = new GameObject("RainbowBridge_Graybox").transform;
            root.SetParent(parent, false);

            int segments = 20;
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

                CreateBox(
                    root,
                    $"DeckSegment_{i:00}",
                    new Vector3(xm, ym - 0.14f, 0f),
                    new Vector3(segLen, 0.28f, BridgeHalfWidth * 2f),
                    new Vector3(0f, 0f, angleZ),
                    mats["Deck"],
                    withCollider: true);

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

            int archSub = 16;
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

            for (int i = -4; i <= 4; i++)
            {
                float x = i * 2.0f;
                float y = BridgeDeckY(x) - 0.55f;
                CreateBox(root, $"CrossBeam_{i + 4}", new Vector3(x, y, 0f), new Vector3(0.26f, 0.26f, BridgeHalfWidth * 2f + 0.25f), Vector3.zero, mats["Timber"], withCollider: false);
            }

            // Flush stone abutments (top surface exact at BankTopY = 1.20m — no 0.3m bump!)
            CreateBox(root, "WestAbutment", new Vector3(-BridgeHalfSpan - 0.5f, BankTopY * 0.5f, 0f), new Vector3(1.6f, BankTopY, BridgeHalfWidth * 2f + 1.0f), Vector3.zero, mats["Stone"], withCollider: true);
            CreateBox(root, "EastAbutment", new Vector3(BridgeHalfSpan + 0.5f, BankTopY * 0.5f, 0f), new Vector3(1.6f, BankTopY, BridgeHalfWidth * 2f + 1.0f), Vector3.zero, mats["Stone"], withCollider: true);
        }

        private static void BuildRiverfrontShopsAndTrees(Transform parent, Dictionary<string, Material> mats, List<Transform> bannersOut)
        {
            Transform root = new GameObject("WaterfrontShopsAndTrees").transform;
            root.SetParent(parent, false);

            CreateShop(root, "Shop_WestNorth", new Vector3(-17.2f, BankTopY, 8.8f), new Vector3(6.5f, 4.4f, 8.2f), 90f, mats, hasBanner: true, bannersOut);
            CreateShop(root, "Shop_WestSouth", new Vector3(-18.2f, BankTopY, -9.2f), new Vector3(6.0f, 3.9f, 7.6f), 90f, mats, hasBanner: true, bannersOut);
            CreateShop(root, "Shop_EastNorth", new Vector3(17.8f, BankTopY, 7.4f), new Vector3(6.2f, 4.6f, 8.0f), -90f, mats, hasBanner: true, bannersOut);
            CreateShop(root, "Shop_EastSouth", new Vector3(18.0f, BankTopY, -10.5f), new Vector3(7.0f, 4.1f, 8.8f), -90f, mats, hasBanner: false, bannersOut);

            CreateTree(root, "Tree_W1", new Vector3(-12.8f, BankTopY, 13.8f), 1.0f, mats);
            CreateTree(root, "Tree_W2", new Vector3(-13.8f, BankTopY, -15.5f), 1.15f, mats);
            CreateTree(root, "Tree_E1", new Vector3(13.2f, BankTopY, 20.5f), 1.25f, mats);
            CreateTree(root, "Tree_E2", new Vector3(13.6f, BankTopY, -17.0f), 1.05f, mats);
        }

        private static void CreateShop(Transform parent, string name, Vector3 pos, Vector3 size, float yawDeg, Dictionary<string, Material> mats, bool hasBanner, List<Transform> bannersOut)
        {
            Transform shop = new GameObject(name).transform;
            shop.SetParent(parent, false);
            shop.position = pos;
            shop.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            CreateBox(shop, "Body", new Vector3(0f, size.y * 0.5f, 0f), size, Vector3.zero, mats["Wall"], withCollider: true);
            CreateBox(shop, "RoofFront", new Vector3(0f, size.y + 0.45f, size.z * 0.24f), new Vector3(size.x + 1.4f, 0.26f, size.z * 0.62f), new Vector3(14f, 0f, 0f), mats["Roof"], withCollider: false);
            CreateBox(shop, "RoofBack", new Vector3(0f, size.y + 0.45f, -size.z * 0.24f), new Vector3(size.x + 1.4f, 0.26f, size.z * 0.62f), new Vector3(-14f, 0f, 0f), mats["Roof"], withCollider: false);
            CreateBox(shop, "Ridge", new Vector3(0f, size.y + 1.05f, 0f), new Vector3(size.x + 1.5f, 0.20f, 0.28f), Vector3.zero, mats["TimberDark"], withCollider: false);
            CreateBox(shop, "Awning", new Vector3(0f, 2.35f, size.z * 0.56f), new Vector3(size.x * 0.86f, 0.14f, 1.35f), new Vector3(12f, 0f, 0f), mats["Timber"], withCollider: false);

            if (hasBanner)
            {
                CreateBox(shop, "ShopBannerPole", new Vector3(size.x * 0.46f, 2.9f, size.z * 0.68f), new Vector3(0.08f, 3.6f, 0.08f), Vector3.zero, mats["TimberDark"], withCollider: false);
                GameObject banner = CreateBox(shop, "ShopBanner", new Vector3(size.x * 0.46f, 3.55f, size.z * 0.68f + 0.35f), new Vector3(0.05f, 1.45f, 0.58f), Vector3.zero, mats["Banner"], withCollider: false);
                bannersOut.Add(banner.transform);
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

        private static void BuildCrisisVignettesAndNPCs(
            Transform parent,
            Dictionary<string, Material> mats,
            out Transform npcBoat,
            out Transform npcBridge,
            out Transform npcSlope,
            out Transform boatOut,
            out Transform vignetteBoatOut,
            out Transform vignetteBridgeOut,
            out Transform vignetteSlopeOut)
        {
            Transform vignettes = new GameObject("HotspotVignettes").transform;
            vignettes.SetParent(parent, false);

            // 1. Boat_Crisis (South-East river approaching arch NW, mast leaning up-left toward arch) + dockside NPC_BoatCaptain
            Transform boat = new GameObject("Boat_Crisis").transform;
            boatOut = boat;
            vignetteBoatOut = boat;
            boat.SetParent(vignettes, false);
            boat.position = new Vector3(4.8f, 0.12f, -6.8f);
            boat.rotation = Quaternion.Euler(0f, -24f, 0f);
            CreateBox(boat, "Hull", new Vector3(0f, 0.35f, 0f), new Vector3(2.4f, 0.72f, 7.2f), Vector3.zero, mats["Boat"], withCollider: false);
            CreateBox(boat, "Bow", new Vector3(0f, 0.68f, 3.9f), new Vector3(1.9f, 0.42f, 1.6f), new Vector3(-20f, 0f, 0f), mats["Boat"], withCollider: false);
            CreateBox(boat, "Stern", new Vector3(0f, 0.62f, -3.8f), new Vector3(1.8f, 0.45f, 1.4f), new Vector3(16f, 0f, 0f), mats["Boat"], withCollider: false);
            CreateBox(boat, "Cabin", new Vector3(0f, 1.15f, -0.7f), new Vector3(1.8f, 1.05f, 3.2f), Vector3.zero, mats["Timber"], withCollider: false);
            CreateBox(boat, "CabinRoof", new Vector3(0f, 1.72f, -0.7f), new Vector3(2.0f, 0.16f, 3.4f), Vector3.zero, mats["Roof"], withCollider: false);
            CreateBox(boat, "Mast_Leaning", new Vector3(0f, 3.35f, 1.45f), new Vector3(0.18f, 5.2f, 0.18f), new Vector3(28f, 0f, 0f), mats["TimberDark"], withCollider: false);
            CreateBox(boat, "Flag_Tip", new Vector3(0f, 5.55f, 2.55f), new Vector3(0.06f, 0.65f, 0.95f), Vector3.zero, mats["Banner"], withCollider: false);

            npcBoat = CreateFigure(vignettes, "NPC_BoatCaptain", new Vector3(10.2f, BankTopY, -8.2f), mats["FigureNpc"]);
            npcBoat.rotation = Quaternion.Euler(0f, -72f, 0f);

            // 2. Top_Conflict (with colliders so player can't walk through sedan/horse) + NPC_SedanLeader
            Transform conflict = new GameObject("Top_Conflict").transform;
            vignetteBridgeOut = conflict;
            conflict.SetParent(vignettes, false);
            conflict.position = new Vector3(-0.2f, BridgeRise + BankTopY, 0.35f);
            CreateBox(conflict, "SedanBody", new Vector3(-1.35f, 0.85f, 0f), new Vector3(1.05f, 1.25f, 0.95f), Vector3.zero, mats["FigureAccent"], withCollider: true);
            CreateBox(conflict, "SedanRoof", new Vector3(-1.35f, 1.56f, 0f), new Vector3(1.22f, 0.18f, 1.12f), Vector3.zero, mats["Roof"], withCollider: false);
            CreateBox(conflict, "SedanPoles", new Vector3(-1.35f, 0.72f, 0.48f), new Vector3(2.8f, 0.08f, 0.08f), Vector3.zero, mats["TimberDark"], withCollider: false);
            CreateBox(conflict, "SedanPoles2", new Vector3(-1.35f, 0.72f, -0.48f), new Vector3(2.8f, 0.08f, 0.08f), Vector3.zero, mats["TimberDark"], withCollider: false);
            npcBridge = CreateFigure(conflict, "NPC_SedanLeader", new Vector3(-0.15f, 0f, -0.25f), mats["FigureNpc"]);
            CreateBox(conflict, "HorseBody", new Vector3(1.35f, 0.95f, 0.45f), new Vector3(1.45f, 0.58f, 0.52f), Vector3.zero, mats["TimberDark"], withCollider: true);
            CreateBox(conflict, "HorseNeck", new Vector3(0.70f, 1.35f, 0.45f), new Vector3(0.32f, 0.65f, 0.28f), new Vector3(0f, 0f, 24f), mats["TimberDark"], withCollider: false);
            CreateFigure(conflict, "Rider", new Vector3(1.35f, 0.85f, 0.45f), mats["FigureDark"]);
            CreateFigure(conflict, "Onlooker_Left", new Vector3(0.25f, 0f, -1.45f), mats["FigureAccent"]);

            // 3. Slope_Cart (with collider on cart bed) + NPC_CartDriver
            Transform cart = new GameObject("Slope_Cart").transform;
            vignetteSlopeOut = cart;
            cart.SetParent(vignettes, false);
            float cartX = -5.8f;
            float cartY = BridgeDeckY(cartX);
            float cartSlopeDeg = BridgeSlopeRad(cartX) * Mathf.Rad2Deg;
            cart.position = new Vector3(cartX, cartY, 0.25f);
            cart.rotation = Quaternion.Euler(0f, 0f, cartSlopeDeg);
            CreateBox(cart, "CartBed", new Vector3(0f, 0.72f, 0f), new Vector3(2.2f, 0.28f, 1.35f), Vector3.zero, mats["Cart"], withCollider: true);
            CreateBox(cart, "CargoBundle_1", new Vector3(-0.35f, 1.20f, 0f), new Vector3(1.05f, 0.72f, 1.05f), Vector3.zero, mats["Ground"], withCollider: true);
            CreateBox(cart, "CargoBundle_2", new Vector3(0.55f, 1.12f, 0.08f), new Vector3(0.75f, 0.56f, 0.88f), Vector3.zero, mats["Timber"], withCollider: false);
            CreateBox(cart, "Wheel_L", new Vector3(0f, 0.48f, -0.78f), new Vector3(0.92f, 0.92f, 0.14f), Vector3.zero, mats["TimberDark"], withCollider: false);
            CreateBox(cart, "Wheel_R", new Vector3(0f, 0.48f, 0.78f), new Vector3(0.92f, 0.92f, 0.14f), Vector3.zero, mats["TimberDark"], withCollider: false);
            npcSlope = CreateFigure(cart, "NPC_CartDriver", new Vector3(-1.55f, 0f, 0.45f), mats["FigureNpc"]);
            CreateFigure(cart, "Bracer_East", new Vector3(1.45f, 0f, -0.25f), mats["FigureAccent"]);
        }

        private static Transform CreateFigure(Transform parent, string name, Vector3 localPos, Material mat)
        {
            Transform fig = new GameObject(name).transform;
            fig.SetParent(parent, false);
            fig.localPosition = localPos;
            CreateBox(fig, "Torso", new Vector3(0f, 0.82f, 0f), new Vector3(0.42f, 0.95f, 0.28f), Vector3.zero, mat, withCollider: false);
            CreateSphere(fig, "Head", new Vector3(0f, 1.50f, 0f), new Vector3(0.28f, 0.30f, 0.28f), mat);
            return fig;
        }

        private static void BuildDiegeticCrowdStallsAndBounds(Transform parent, Dictionary<string, Material> mats)
        {
            Transform root = new GameObject("DiegeticCrowdAndBounds").transform;
            root.SetParent(parent, false);

            // Diegetic market stalls & bystander clusters framing the bridge approaches (clear of Spawn_SlopeCart & EastBoatViewingQuay)
            CreateStall(root, "CrowdStall_WN", new Vector3(-11.2f, BankTopY, 4.4f), mats);
            CreateStall(root, "CrowdStall_WS", new Vector3(-13.2f, BankTopY, -6.2f), mats);
            CreateStall(root, "CrowdStall_EN", new Vector3(11.4f, BankTopY, 4.6f), mats);
            CreateStall(root, "CrowdStall_ES", new Vector3(12.2f, BankTopY, -4.4f), mats);

            // Stylized bystanders along the embankment edge as natural visual barriers
            float[] bystanderZ = { 6.6f, 7.6f, 14.5f, -6.4f, -7.8f };
            for (int i = 0; i < bystanderZ.Length; i++)
            {
                CreateFigure(root, $"Bystander_W_{i}", new Vector3(-10.1f, BankTopY, bystanderZ[i]), i % 2 == 0 ? mats["FigureDark"] : mats["FigureAccent"]);
                CreateFigure(root, $"Bystander_E_{i}", new Vector3(10.1f, BankTopY, bystanderZ[i]), i % 2 == 0 ? mats["FigureAccent"] : mats["FigureDark"]);
            }

            // Smooth safety colliders preventing falling off bridge or into river
            CreateInvisibleWall(root, "BridgeRailWall_N", new Vector3(0f, 3.6f, BridgeHalfWidth + 0.15f), new Vector3(BridgeHalfSpan * 2f + 1.2f, 5.0f, 0.25f));
            CreateInvisibleWall(root, "BridgeRailWall_S", new Vector3(0f, 3.6f, -BridgeHalfWidth - 0.15f), new Vector3(BridgeHalfSpan * 2f + 1.2f, 5.0f, 0.25f));

            CreateInvisibleWall(root, "WestBankWall_N", new Vector3(-9.5f, BankTopY + 1.5f, 18.0f), new Vector3(0.3f, 3.0f, 31.2f));
            CreateInvisibleWall(root, "WestBankWall_S", new Vector3(-9.5f, BankTopY + 1.5f, -18.0f), new Vector3(0.3f, 3.0f, 31.2f));
            CreateInvisibleWall(root, "EastBankWall_N", new Vector3(9.5f, BankTopY + 1.5f, 18.0f), new Vector3(0.3f, 3.0f, 31.2f));
            // Wrap EastBoatViewingQuay (x in [8.8, 13.6], z in [-14.0, -5.6]) seamlessly so player can stand at Spawn_Boat safely
            CreateInvisibleWall(root, "EastBankWall_S1", new Vector3(9.5f, BankTopY + 1.5f, -4.0f), new Vector3(0.3f, 3.0f, 3.2f));
            CreateInvisibleWall(root, "EastQuayGuard_W", new Vector3(8.85f, BankTopY + 1.5f, -9.8f), new Vector3(0.3f, 3.0f, 8.4f));
            CreateInvisibleWall(root, "EastQuayGuard_N", new Vector3(9.2f, BankTopY + 1.5f, -5.6f), new Vector3(0.9f, 3.0f, 0.3f));
            CreateInvisibleWall(root, "EastQuayGuard_S", new Vector3(9.2f, BankTopY + 1.5f, -14.0f), new Vector3(0.9f, 3.0f, 0.3f));
            CreateInvisibleWall(root, "EastBankWall_S2", new Vector3(9.5f, BankTopY + 1.5f, -22.0f), new Vector3(0.3f, 3.0f, 16.0f));

            CreateInvisibleWall(root, "Outer_W", new Vector3(-28f, 4f, 0f), new Vector3(0.5f, 8f, 65f));
            CreateInvisibleWall(root, "Outer_E", new Vector3(28f, 4f, 0f), new Vector3(0.5f, 8f, 65f));
            CreateInvisibleWall(root, "Outer_N", new Vector3(0f, 4f, 30f), new Vector3(60f, 8f, 0.5f));
            CreateInvisibleWall(root, "Outer_S", new Vector3(0f, 4f, -30f), new Vector3(60f, 8f, 0.5f));
        }

        private static void CreateStall(Transform parent, string name, Vector3 pos, Dictionary<string, Material> mats)
        {
            Transform stall = new GameObject(name).transform;
            stall.SetParent(parent, false);
            stall.position = pos;
            CreateBox(stall, "Counter", new Vector3(0f, 0.55f, 0f), new Vector3(2.2f, 1.1f, 1.2f), Vector3.zero, mats["Timber"], withCollider: true);
            CreateBox(stall, "Canopy", new Vector3(0f, 2.15f, 0f), new Vector3(2.6f, 0.14f, 1.8f), new Vector3(0f, 0f, 6f), mats["Ground"], withCollider: false);
            CreateBox(stall, "Pole_L", new Vector3(-1.0f, 1.1f, 0f), new Vector3(0.1f, 2.2f, 0.1f), Vector3.zero, mats["TimberDark"], withCollider: false);
            CreateBox(stall, "Pole_R", new Vector3(1.0f, 1.1f, 0f), new Vector3(0.1f, 2.2f, 0.1f), Vector3.zero, mats["TimberDark"], withCollider: false);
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
            if (!withCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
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
            AudioSource river = CreateAudioSourceChild(root.transform, "Audio_3D_RiverAmbience", new Vector3(4.2f, 0.4f, -5.5f), spatialBlend: 1f, loop: true);
            AudioSource crowd = CreateAudioSourceChild(root.transform, "Audio_3D_CrowdAmbience", new Vector3(0.0f, 5.2f, 0.0f), spatialBlend: 1f, loop: true);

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
            InputSystemUIInputModule uiModule = es.AddComponent<InputSystemUIInputModule>();
            uiModule.AssignDefaultActions();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
        }

        // -------------------------------------------------------------------------
        // uGUI Hierarchy Construction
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
            CrisisCaseConfig caseConfig,
            Transform spawnPoint,
            Transform lookAtTarget,
            Transform npcTarget,
            GameObject vignetteRoot)
        {
            string id = $"Hotspot_{caseConfig.caseId}";
            string title = caseConfig.title;
            string subtitle = caseConfig.subtitle;
            string npcName = caseConfig.npcName;
            string crisisDesc = caseConfig.briefPrompt;
            string peacefulDesc = caseConfig.peacefulDescription;
            string historicalTip = caseConfig.historicalTip;
            Vector2 uv = caseConfig.hotspotNormalizedPos;
            Sprite peacefulSprite = caseConfig.calmLayerSprite;
            Sprite detailSprite = caseConfig.originalDetailSprite;
            Rect calmRect = caseConfig.calmLayerAnchoredRect;

            GameObject root = new GameObject(id, typeof(RectTransform));
            root.transform.SetParent(scrollContent, false);
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(360f, 360f);
            rt.anchoredPosition = new Vector2((uv.x - 0.5f) * ScrollWidth, (uv.y - 0.5f) * ScrollHeight);

            // Peaceful layer scales 1:1 with the scroll painting and obeys calmLayerAnchoredRect
            GameObject patchGO = new GameObject("PeacefulLayerImage", typeof(RectTransform));
            patchGO.transform.SetParent(root.transform, false);
            RectTransform patchRT = patchGO.GetComponent<RectTransform>();
            patchRT.anchorMin = new Vector2(0.5f, 0.5f);
            patchRT.anchorMax = new Vector2(0.5f, 0.5f);
            patchRT.anchoredPosition = new Vector2(calmRect.x, calmRect.y);
            patchRT.sizeDelta = calmRect.width > 1f && calmRect.height > 1f
                ? new Vector2(calmRect.width, calmRect.height)
                : new Vector2(340f, 340f);
            UnityEngine.UI.Image patchImg = patchGO.AddComponent<UnityEngine.UI.Image>();
            patchImg.sprite = peacefulSprite;
            patchImg.material = rippleMat;
            patchImg.color = new Color(1f, 1f, 1f, 0f);
            patchImg.raycastTarget = false;

            // Marker overlay wrapper counter-scales during zoom so buttons/labels/seals stay crisp & compact
            GameObject markerGO = new GameObject("MarkerOverlayRoot", typeof(RectTransform));
            markerGO.transform.SetParent(root.transform, false);
            RectTransform markerRT = markerGO.GetComponent<RectTransform>();
            markerRT.anchorMin = new Vector2(0.5f, 0.5f);
            markerRT.anchorMax = new Vector2(0.5f, 0.5f);
            markerRT.sizeDelta = new Vector2(200f, 200f);
            CanvasGroup markerCG = markerGO.AddComponent<CanvasGroup>();

            GameObject btnGO = new GameObject("HotspotButton", typeof(RectTransform));
            btnGO.transform.SetParent(markerRT, false);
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

            GameObject labelBG = new GameObject("LabelPill", typeof(RectTransform));
            labelBG.transform.SetParent(markerRT, false);
            RectTransform lrt = labelBG.GetComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0.5f, 0.5f);
            lrt.anchorMax = new Vector2(0.5f, 0.5f);
            lrt.sizeDelta = new Vector2(158f, 38f);
            lrt.anchoredPosition = new Vector2(0f, -66f);
            UnityEngine.UI.Image lbgImg = labelBG.AddComponent<UnityEngine.UI.Image>();
            lbgImg.color = new Color(0.18f, 0.15f, 0.13f, 0.80f);
            lbgImg.raycastTarget = false;
            CreateText(labelBG.transform, "Title", title, font, 20, HexColor("#F3E8D0"), TextAnchor.MiddleCenter);

            GameObject sealGO = new GameObject("Seal_An", typeof(RectTransform));
            sealGO.transform.SetParent(markerRT, false);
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
                SetRef(so, "caseConfig", caseConfig);
                so.FindProperty("hotspotId").stringValue = id;
                so.FindProperty("title").stringValue = title;
                so.FindProperty("subtitle").stringValue = subtitle;
                so.FindProperty("npcDisplayName").stringValue = npcName;
                so.FindProperty("crisisDescription").stringValue = crisisDesc;
                so.FindProperty("peacefulDescription").stringValue = peacefulDesc;
                so.FindProperty("historicalTip").stringValue = historicalTip;
                so.FindProperty("normalizedScrollUV").vector2Value = uv;
                SetRef(so, "spawnPoint", spawnPoint);
                SetRef(so, "lookAtTarget", lookAtTarget);
                SetRef(so, "npcTarget", npcTarget);
                SetRef(so, "vignetteRoot", vignetteRoot);
                SetRef(so, "peacefulLayerSprite", peacefulSprite);
                SetRef(so, "originalDetailSprite", detailSprite);
                SetRef(so, "peacefulLayerImage", patchImg);
                SetRef(so, "rippleMaterialTemplate", rippleMat);
                SetRef(so, "markerOverlayRoot", markerRT);
                SetRef(so, "markerCanvasGroup", markerCG);
                SetRef(so, "hotspotButton", btn);
                SetRef(so, "glowImage", glowImg);
                SetRef(so, "sealBadgeRoot", sealGO);
                SetRef(so, "focusRect", rt);
            });
            return item;
        }

        private static void BuildScrollFrameUI(
            Transform canvasRoot,
            Font font,
            out UnityEngine.UI.Button openColophonBtn,
            out UnityEngine.UI.Text openColophonLabel,
            out UnityEngine.UI.Image openColophonBg,
            out UnityEngine.UI.Text statusText)
        {
            GameObject header = new GameObject("ScrollHeader", typeof(RectTransform));
            header.transform.SetParent(canvasRoot, false);
            RectTransform hrt = header.GetComponent<RectTransform>();
            hrt.anchorMin = new Vector2(0f, 1f);
            hrt.anchorMax = new Vector2(0f, 1f);
            hrt.pivot = new Vector2(0f, 1f);
            hrt.anchoredPosition = new Vector2(36f, -28f);
            hrt.sizeDelta = new Vector2(560f, 78f);
            UnityEngine.UI.Image hbg = header.AddComponent<UnityEngine.UI.Image>();
            hbg.color = new Color(0.18f, 0.16f, 0.14f, 0.74f);
            hbg.raycastTarget = false;
            CreateAnchoredText(header.transform, "HeaderText", "画中一刻：虹桥疑案", font, 24, HexColor("#F2E6CC"),
                new Vector2(22f, -12f), new Vector2(350f, 34f), TextAnchor.MiddleLeft);
            statusText = CreateAnchoredText(header.transform, "StatusText", "单案快玩 · 已平顺 0/3 处", font, 15, HexColor("#D7C39B"),
                new Vector2(22f, -48f), new Vector2(360f, 22f), TextAnchor.MiddleLeft);

            openColophonBtn = CreateButton(header.transform, "OpenColophonButton", "展阅卷尾题跋", font, 17,
                HexColor("#8C3A2B"), HexColor("#F7EFE0"),
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(154f, 44f));
            openColophonBg = openColophonBtn.GetComponent<UnityEngine.UI.Image>();
            openColophonLabel = openColophonBtn.GetComponentInChildren<UnityEngine.UI.Text>();

            GameObject hintBar = new GameObject("ScrollHintBar", typeof(RectTransform));
            hintBar.transform.SetParent(canvasRoot, false);
            RectTransform brt = hintBar.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.5f, 0f);
            brt.anchorMax = new Vector2(0.5f, 0f);
            brt.pivot = new Vector2(0.5f, 0f);
            brt.anchoredPosition = new Vector2(0f, 24f);
            brt.sizeDelta = new Vector2(820f, 44f);
            UnityEngine.UI.Image bbg = hintBar.AddComponent<UnityEngine.UI.Image>();
            bbg.color = new Color(0.18f, 0.16f, 0.14f, 0.66f);
            bbg.raycastTarget = false;
            CreateText(hintBar.transform, "HintText", "左键拖拽赏卷   ·   滚轮缩放   ·   点击朱砂热点入画   ·   卷尾可阅题跋   ·   F12 复位", font, 17, HexColor("#ECE0C6"), TextAnchor.MiddleCenter);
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
            rt.sizeDelta = new Vector2(580f, 206f);

            UnityEngine.UI.Image bg = cardRoot.AddComponent<UnityEngine.UI.Image>();
            bg.color = new Color(0.95f, 0.91f, 0.82f, 0.96f);
            bg.raycastTarget = true;

            UnityEngine.UI.Outline outline = cardRoot.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = HexColor("#6F583E");
            outline.effectDistance = new Vector2(2f, -2f);

            titleText = CreateAnchoredText(cardRoot.transform, "CardTitle", "船桅危悬", font, 30, HexColor("#2B2826"),
                new Vector2(28f, -20f), new Vector2(390f, 40f), TextAnchor.MiddleLeft);
            subtitleText = CreateAnchoredText(cardRoot.transform, "CardSubtitle", "桥下右侧漕船", font, 18, HexColor("#7A5D41"),
                new Vector2(28f, -62f), new Vector2(390f, 26f), TextAnchor.MiddleLeft);
            descText = CreateAnchoredText(cardRoot.transform, "CardDescription", "", font, 20, HexColor("#3F372E"),
                new Vector2(28f, -96f), new Vector2(395f, 84f), TextAnchor.UpperLeft);

            enterBtn = CreateButton(cardRoot.transform, "EnterButton", "入画", font, 24,
                HexColor("#A83024"), HexColor("#F7EFE0"),
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-28f, -14f), new Vector2(118f, 64f));

            closeBtn = CreateButton(cardRoot.transform, "CloseCardButton", "×", font, 24,
                new Color(0.28f, 0.24f, 0.20f, 0.22f), HexColor("#2B2826"),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -12f), new Vector2(36f, 36f));

            cardRoot.SetActive(false);
        }

        private static void BuildHud3DAndDialogue(
            Transform canvasRoot,
            Font font,
            Sprite sealSprite,
            out CanvasGroup captionGroup,
            out UnityEngine.UI.Text captionText,
            out UnityEngine.UI.Button resolveExitBtn,
            out UnityEngine.UI.Button exit2DBtn,
            out UnityEngine.UI.Text hudHintText,
            out GameObject interactPromptRoot,
            out UnityEngine.UI.Text interactPromptText,
            out GameObject refWinRoot,
            out UnityEngine.UI.Image refDetailImg,
            out UnityEngine.UI.Text refTitleText,
            out UnityEngine.UI.Text refTipText,
            out UnityEngine.UI.Button refToggleBtn,
            out GameObject dialogueRoot,
            out UnityEngine.UI.Text dlgNpcName,
            out UnityEngine.UI.Text dlgEmoState,
            out UnityEngine.UI.Text dlgRound,
            out UnityEngine.UI.Image dlgEmoFill,
            out UnityEngine.UI.Text dlgEmoVal,
            out UnityEngine.UI.Image dlgResFill,
            out UnityEngine.UI.Text dlgResVal,
            out UnityEngine.UI.Text dlgReply,
            out UnityEngine.UI.Text dlgDuplicateNotice,
            out UnityEngine.UI.Text dlgJsonDebug,
            out UnityEngine.UI.Button[] strategyBtns,
            out UnityEngine.UI.Text[] strategyLabels,
            out UnityEngine.UI.InputField inputField,
            out UnityEngine.UI.Button submitBtn,
            out UnityEngine.UI.Button voiceBtn,
            out UnityEngine.UI.Text voiceLabel,
            out UnityEngine.UI.Button closeDlgBtn)
        {
            // Top-center arrival caption
            GameObject captionGO = new GameObject("ArrivalCaptionPanel", typeof(RectTransform));
            captionGO.transform.SetParent(canvasRoot, false);
            RectTransform crt = captionGO.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.5f, 1f);
            crt.anchorMax = new Vector2(0.5f, 1f);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.anchoredPosition = new Vector2(0f, -32f);
            crt.sizeDelta = new Vector2(680f, 88f);
            UnityEngine.UI.Image cbg = captionGO.AddComponent<UnityEngine.UI.Image>();
            cbg.color = new Color(0.16f, 0.14f, 0.12f, 0.72f);
            cbg.raycastTarget = false;
            captionGroup = captionGO.AddComponent<CanvasGroup>();
            captionGroup.alpha = 0f;
            captionGroup.blocksRaycasts = false;
            captionText = CreateText(captionGO.transform, "CaptionText", "", font, 21, HexColor("#F3E8D0"), TextAnchor.MiddleCenter);

            // Top-right compact buttons
            refToggleBtn = CreateButton(canvasRoot, "ReferenceToggleButton", "原画对照 (Tab)", font, 17,
                new Color(0.24f, 0.21f, 0.17f, 0.82f), HexColor("#F2E6CC"),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -24f), new Vector2(218f, 40f));

            resolveExitBtn = CreateButton(canvasRoot, "ResolveAndExitButton", "快速化解退卷 (Shift+E)", font, 16,
                HexColor("#A83024"), HexColor("#F7EFE0"),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -72f), new Vector2(218f, 40f));

            exit2DBtn = CreateButton(canvasRoot, "ExitTo2DButton", "退回长卷 (Q)", font, 17,
                new Color(0.18f, 0.16f, 0.14f, 0.78f), HexColor("#F2E6CC"),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -120f), new Vector2(218f, 38f));

            // Collapsible Tab Original Painting Reference Window
            refWinRoot = new GameObject("ReferenceWindowPanel", typeof(RectTransform));
            refWinRoot.transform.SetParent(canvasRoot, false);
            RectTransform rrt = refWinRoot.GetComponent<RectTransform>();
            rrt.anchorMin = new Vector2(1f, 1f);
            rrt.anchorMax = new Vector2(1f, 1f);
            rrt.pivot = new Vector2(1f, 1f);
            rrt.anchoredPosition = new Vector2(-28f, -170f);
            rrt.sizeDelta = new Vector2(316f, 390f);
            UnityEngine.UI.Image rbg = refWinRoot.AddComponent<UnityEngine.UI.Image>();
            rbg.color = new Color(0.95f, 0.90f, 0.80f, 0.95f);
            rbg.raycastTarget = true;
            UnityEngine.UI.Outline routline = refWinRoot.AddComponent<UnityEngine.UI.Outline>();
            routline.effectColor = HexColor("#6F583E");
            routline.effectDistance = new Vector2(2f, -2f);

            refTitleText = CreateAnchoredText(refWinRoot.transform, "RefTitle", "真迹对照", font, 20, HexColor("#2B2826"),
                new Vector2(18f, -14f), new Vector2(280f, 30f), TextAnchor.MiddleLeft);
            GameObject refImgGO = new GameObject("RefDetailImage", typeof(RectTransform));
            refImgGO.transform.SetParent(refWinRoot.transform, false);
            RectTransform rirt = refImgGO.GetComponent<RectTransform>();
            rirt.anchorMin = new Vector2(0.5f, 1f);
            rirt.anchorMax = new Vector2(0.5f, 1f);
            rirt.pivot = new Vector2(0.5f, 1f);
            rirt.anchoredPosition = new Vector2(0f, -50f);
            rirt.sizeDelta = new Vector2(240f, 240f);
            refDetailImg = refImgGO.AddComponent<UnityEngine.UI.Image>();
            refDetailImg.preserveAspect = true;
            refDetailImg.raycastTarget = false;
            refTipText = CreateAnchoredText(refWinRoot.transform, "RefTip", "", font, 16, HexColor("#4A3D30"),
                new Vector2(18f, -300f), new Vector2(280f, 78f), TextAnchor.UpperLeft);
            refWinRoot.SetActive(false);

            // Proximity [E] prompt near NPC
            interactPromptRoot = new GameObject("InteractPrompt", typeof(RectTransform));
            interactPromptRoot.transform.SetParent(canvasRoot, false);
            RectTransform iprt = interactPromptRoot.GetComponent<RectTransform>();
            iprt.anchorMin = new Vector2(0.5f, 0f);
            iprt.anchorMax = new Vector2(0.5f, 0f);
            iprt.pivot = new Vector2(0.5f, 0f);
            iprt.anchoredPosition = new Vector2(0f, 88f);
            iprt.sizeDelta = new Vector2(360f, 48f);
            UnityEngine.UI.Image ipbg = interactPromptRoot.AddComponent<UnityEngine.UI.Image>();
            ipbg.color = new Color(0.18f, 0.14f, 0.11f, 0.86f);
            ipbg.raycastTarget = false;
            interactPromptText = CreateText(interactPromptRoot.transform, "PromptText", "[E] 当面调解", font, 20, HexColor("#F7E9C8"), TextAnchor.MiddleCenter);
            interactPromptRoot.SetActive(false);

            // High-Stakes Mediation Dialogue Panel (M1 vertical slice + future offline fallback)
            dialogueRoot = new GameObject("DialoguePanel", typeof(RectTransform));
            dialogueRoot.transform.SetParent(canvasRoot, false);
            RectTransform drt = dialogueRoot.GetComponent<RectTransform>();
            drt.anchorMin = new Vector2(0.5f, 0f);
            drt.anchorMax = new Vector2(0.5f, 0f);
            drt.pivot = new Vector2(0.5f, 0f);
            drt.anchoredPosition = new Vector2(0f, 68f);
            drt.sizeDelta = new Vector2(980f, 344f);
            UnityEngine.UI.Image dbg = dialogueRoot.AddComponent<UnityEngine.UI.Image>();
            dbg.color = new Color(0.95f, 0.90f, 0.80f, 0.96f);
            dbg.raycastTarget = true;
            UnityEngine.UI.Outline dOutline = dialogueRoot.AddComponent<UnityEngine.UI.Outline>();
            dOutline.effectColor = HexColor("#5C4733");
            dOutline.effectDistance = new Vector2(2f, -2f);

            dlgNpcName = CreateAnchoredText(dialogueRoot.transform, "NpcName", "焦急的船老大", font, 24, HexColor("#2B2826"),
                new Vector2(28f, -14f), new Vector2(460f, 32f), TextAnchor.MiddleLeft);
            dlgEmoState = CreateAnchoredText(dialogueRoot.transform, "EmotionState", "状态：anxious", font, 16, HexColor("#7A5D41"),
                new Vector2(500f, -18f), new Vector2(260f, 24f), TextAnchor.MiddleLeft);
            dlgRound = CreateAnchoredText(dialogueRoot.transform, "RoundText", "第 1/6 轮", font, 17, HexColor("#5E4833"),
                new Vector2(780f, -18f), new Vector2(130f, 24f), TextAnchor.MiddleRight);
            closeDlgBtn = CreateButton(dialogueRoot.transform, "CloseDialogueButton", "×", font, 22,
                new Color(0.28f, 0.24f, 0.20f, 0.20f), HexColor("#2B2826"),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -10f), new Vector2(34f, 34f));

            // Dual status bars: Emotion/Patience & Resolution Progress
            BuildBar(dialogueRoot.transform, font, "EmotionBar", "情绪 / 耐性", new Vector2(28f, -54f), HexColor("#C76B38"), out dlgEmoFill, out dlgEmoVal);
            BuildBar(dialogueRoot.transform, font, "ResolutionBar", "化解进度", new Vector2(496f, -54f), HexColor("#4A7A68"), out dlgResFill, out dlgResVal);

            // NPC speech reply box
            GameObject replyBG = new GameObject("ReplyBox", typeof(RectTransform));
            replyBG.transform.SetParent(dialogueRoot.transform, false);
            RectTransform repRT = replyBG.GetComponent<RectTransform>();
            repRT.anchorMin = new Vector2(0f, 1f);
            repRT.anchorMax = new Vector2(0f, 1f);
            repRT.pivot = new Vector2(0f, 1f);
            repRT.anchoredPosition = new Vector2(28f, -92f);
            repRT.sizeDelta = new Vector2(924f, 84f);
            UnityEngine.UI.Image repImg = replyBG.AddComponent<UnityEngine.UI.Image>();
            repImg.color = new Color(0.88f, 0.82f, 0.70f, 0.80f);
            repImg.raycastTarget = false;
            dlgReply = CreateAnchoredText(replyBG.transform, "ReplyText", "", font, 19, HexColor("#2B2826"),
                new Vector2(16f, -10f), new Vector2(892f, 64f), TextAnchor.MiddleLeft);

            // 3 clickable Strategy prompt bubbles
            strategyBtns = new UnityEngine.UI.Button[3];
            strategyLabels = new UnityEngine.UI.Text[3];
            for (int i = 0; i < 3; i++)
            {
                GameObject sGO = new GameObject($"StrategyBubble_{i}", typeof(RectTransform));
                sGO.transform.SetParent(dialogueRoot.transform, false);
                RectTransform srt = sGO.GetComponent<RectTransform>();
                srt.anchorMin = new Vector2(0f, 1f);
                srt.anchorMax = new Vector2(0f, 1f);
                srt.pivot = new Vector2(0f, 1f);
                srt.anchoredPosition = new Vector2(28f + i * 312f, -186f);
                srt.sizeDelta = new Vector2(300f, 76f);
                UnityEngine.UI.Image sImg = sGO.AddComponent<UnityEngine.UI.Image>();
                sImg.color = i == 0 ? HexColor("#E8D6CC") : (i == 1 ? HexColor("#E8DFCB") : HexColor("#DAE4DB"));
                sImg.raycastTarget = true;
                UnityEngine.UI.Button sBtn = sGO.AddComponent<UnityEngine.UI.Button>();
                sBtn.targetGraphic = sImg;
                UnityEngine.UI.Text sTxt = CreateAnchoredText(sGO.transform, "Label", "", font, 15, HexColor("#2B2826"),
                    new Vector2(10f, -6f), new Vector2(280f, 64f), TextAnchor.MiddleLeft);
                strategyBtns[i] = sBtn;
                strategyLabels[i] = sTxt;
            }

            // Text input + Submit + Hold-Space Voice Simulation
            GameObject inputGO = new GameObject("PlayerInputField", typeof(RectTransform));
            inputGO.transform.SetParent(dialogueRoot.transform, false);
            RectTransform irt = inputGO.GetComponent<RectTransform>();
            irt.anchorMin = new Vector2(0f, 1f);
            irt.anchorMax = new Vector2(0f, 1f);
            irt.pivot = new Vector2(0f, 1f);
            irt.anchoredPosition = new Vector2(28f, -274f);
            irt.sizeDelta = new Vector2(580f, 40f);
            UnityEngine.UI.Image inBg = inputGO.AddComponent<UnityEngine.UI.Image>();
            inBg.color = new Color(1f, 0.98f, 0.94f, 1f);
            UnityEngine.UI.Text placeholder = CreateAnchoredText(inputGO.transform, "Placeholder", "输入劝说台词（或点上方气泡 / 按住空格模拟语音）", font, 15, HexColor("#998C78"),
                new Vector2(12f, -4f), new Vector2(556f, 32f), TextAnchor.MiddleLeft);
            UnityEngine.UI.Text inputText = CreateAnchoredText(inputGO.transform, "Text", "", font, 16, HexColor("#2B2826"),
                new Vector2(12f, -4f), new Vector2(556f, 32f), TextAnchor.MiddleLeft);
            inputField = inputGO.AddComponent<UnityEngine.UI.InputField>();
            inputField.textComponent = inputText;
            inputField.placeholder = placeholder;
            inputField.targetGraphic = inBg;

            submitBtn = CreateButton(dialogueRoot.transform, "SubmitInputButton", "陈词", font, 18,
                HexColor("#5C4733"), HexColor("#F7EFE0"),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(618f, -274f), new Vector2(96f, 40f), customPivot: new Vector2(0f, 1f));

            voiceBtn = CreateButton(dialogueRoot.transform, "VoiceSimButton", "按住空格模拟语音", font, 16,
                HexColor("#A83024"), HexColor("#F7EFE0"),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(724f, -274f), new Vector2(228f, 40f), customPivot: new Vector2(0f, 1f));
            voiceLabel = voiceBtn.GetComponentInChildren<UnityEngine.UI.Text>();

            dlgJsonDebug = CreateAnchoredText(dialogueRoot.transform, "JsonDebugText", "", font, 13, HexColor("#7A6A55"),
                new Vector2(28f, -318f), new Vector2(540f, 20f), TextAnchor.MiddleLeft);
            dlgDuplicateNotice = CreateAnchoredText(dialogueRoot.transform, "DuplicateNoticeText", "", font, 13, HexColor("#B03628"),
                new Vector2(576f, -318f), new Vector2(376f, 20f), TextAnchor.MiddleRight);

            dialogueRoot.SetActive(false);

            // Bottom-center key hints
            GameObject hintGO = new GameObject("HudHintBar", typeof(RectTransform));
            hintGO.transform.SetParent(canvasRoot, false);
            RectTransform hrt = hintGO.GetComponent<RectTransform>();
            hrt.anchorMin = new Vector2(0.5f, 0f);
            hrt.anchorMax = new Vector2(0.5f, 0f);
            hrt.pivot = new Vector2(0.5f, 0f);
            hrt.anchoredPosition = new Vector2(0f, 20f);
            hrt.sizeDelta = new Vector2(1140f, 38f);
            UnityEngine.UI.Image hbg = hintGO.AddComponent<UnityEngine.UI.Image>();
            hbg.color = new Color(0.16f, 0.14f, 0.12f, 0.68f);
            hbg.raycastTarget = false;
            hudHintText = CreateText(hintGO.transform, "HudHintText",
                "WASD 漫步  |  鼠标 环顾 (按住Alt/按C解锁光标)  |  Tab 真迹对照  |  E 当面调解  |  Shift+E 快速化解  |  Q/Esc 退卷  |  F12 复位",
                font, 15, HexColor("#ECE0C6"), TextAnchor.MiddleCenter);
        }

        private static void BuildBar(Transform parent, Font font, string name, string label, Vector2 topLeft, Color fillColor, out UnityEngine.UI.Image fillImg, out UnityEngine.UI.Text valueText)
        {
            GameObject row = new GameObject(name, typeof(RectTransform));
            row.transform.SetParent(parent, false);
            RectTransform rt = row.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = topLeft;
            rt.sizeDelta = new Vector2(456f, 28f);

            CreateAnchoredText(row.transform, "Label", label, font, 15, HexColor("#4B3C2E"),
                new Vector2(0f, -2f), new Vector2(98f, 24f), TextAnchor.MiddleLeft);

            GameObject track = new GameObject("Track", typeof(RectTransform));
            track.transform.SetParent(row.transform, false);
            RectTransform trt = track.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0f, 0.5f);
            trt.anchorMax = new Vector2(0f, 0.5f);
            trt.pivot = new Vector2(0f, 0.5f);
            trt.anchoredPosition = new Vector2(102f, 0f);
            trt.sizeDelta = new Vector2(276f, 16f);
            UnityEngine.UI.Image trackImg = track.AddComponent<UnityEngine.UI.Image>();
            trackImg.color = new Color(0.25f, 0.21f, 0.17f, 0.20f);
            trackImg.raycastTarget = false;

            GameObject fill = new GameObject("Fill", typeof(RectTransform));
            fill.transform.SetParent(track.transform, false);
            StretchFull(fill.GetComponent<RectTransform>());
            fillImg = fill.AddComponent<UnityEngine.UI.Image>();
            fillImg.color = fillColor;
            fillImg.type = UnityEngine.UI.Image.Type.Filled;
            fillImg.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            fillImg.fillAmount = 0.4f;
            fillImg.raycastTarget = false;

            valueText = CreateAnchoredText(row.transform, "Value", "40/100", font, 15, HexColor("#4B3C2E"),
                new Vector2(386f, -2f), new Vector2(70f, 24f), TextAnchor.MiddleRight);
        }

        private static void BuildColophonPanel(
            GameObject hostControllerObj,
            Transform canvasRoot,
            Font font,
            Sprite sealSprite,
            GameObject scrollChromeObj,
            GameObject staffResetBtnObj,
            out ColophonController colophonController)
        {
            GameObject panelRoot = new GameObject("ColophonPanel", typeof(RectTransform));
            panelRoot.transform.SetParent(canvasRoot, false);
            RectTransform rt = panelRoot.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(820f, 640f);

            UnityEngine.UI.Image bg = panelRoot.AddComponent<UnityEngine.UI.Image>();
            bg.color = new Color(0.95f, 0.91f, 0.81f, 0.97f);
            bg.raycastTarget = true;

            UnityEngine.UI.Outline outline = panelRoot.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = HexColor("#7A5E41");
            outline.effectDistance = new Vector2(3f, -3f);

            CreateAnchoredText(panelRoot.transform, "Heading", "卷尾题跋  ·  鉴藏评定", font, 30, HexColor("#2B2826"),
                new Vector2(44f, -26f), new Vector2(520f, 40f), TextAnchor.MiddleLeft);

            UnityEngine.UI.Text scoresDetailText = CreateAnchoredText(panelRoot.transform, "ScoresDetailText",
                "宋代礼俗理解 0/10   ·   沟通策略 0/10   ·   化解效率 0/10   ·   总分 0/30",
                font, 18, HexColor("#7A5D41"),
                new Vector2(44f, -78f), new Vector2(732f, 30f), TextAnchor.MiddleLeft);

            UnityEngine.UI.Text caseOutcomesText = CreateAnchoredText(panelRoot.transform, "CaseOutcomesText",
                "", font, 16, HexColor("#5E4833"),
                new Vector2(44f, -112f), new Vector2(732f, 28f), TextAnchor.MiddleLeft);

            // Framed warm-paper prose box for 80–120 char semi-classical review quoting 1–2 player utterances
            GameObject proseBG = new GameObject("ProseBox", typeof(RectTransform));
            proseBG.transform.SetParent(panelRoot.transform, false);
            RectTransform pRT = proseBG.GetComponent<RectTransform>();
            pRT.anchorMin = new Vector2(0f, 1f);
            pRT.anchorMax = new Vector2(0f, 1f);
            pRT.pivot = new Vector2(0f, 1f);
            pRT.anchoredPosition = new Vector2(44f, -156f);
            pRT.sizeDelta = new Vector2(590f, 326f);
            UnityEngine.UI.Image pImg = proseBG.AddComponent<UnityEngine.UI.Image>();
            pImg.color = new Color(0.90f, 0.85f, 0.73f, 0.65f);
            pImg.raycastTarget = false;
            UnityEngine.UI.Outline pLine = proseBG.AddComponent<UnityEngine.UI.Outline>();
            pLine.effectColor = new Color(0.48f, 0.37f, 0.25f, 0.40f);
            pLine.effectDistance = new Vector2(1f, -1f);

            UnityEngine.UI.Text reviewText = CreateAnchoredText(proseBG.transform, "ColophonReviewText", "", font, 22, HexColor("#2F2721"),
                new Vector2(28f, -26f), new Vector2(534f, 274f), TextAnchor.MiddleLeft);
            reviewText.lineSpacing = 1.45f;

            // Large vermilion appraisal seal ("神品" / "妙品" / "逸品" / "待察")
            GameObject sealRoot = new GameObject("ColophonAppraisalSeal", typeof(RectTransform));
            sealRoot.transform.SetParent(panelRoot.transform, false);
            RectTransform srt = sealRoot.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(1f, 0.5f);
            srt.anchorMax = new Vector2(1f, 0.5f);
            srt.pivot = new Vector2(0.5f, 0.5f);
            srt.anchoredPosition = new Vector2(-106f, 0f);
            srt.sizeDelta = new Vector2(114f, 114f);
            UnityEngine.UI.Image sealImg = sealRoot.AddComponent<UnityEngine.UI.Image>();
            sealImg.sprite = sealSprite;
            sealImg.color = Color.white;
            sealImg.raycastTarget = false;
            UnityEngine.UI.Text sealCharText = CreateText(sealRoot.transform, "Rank", "待察", font, 32, HexColor("#F8EFE0"), TextAnchor.MiddleCenter);

            UnityEngine.UI.Text toastText = CreateAnchoredText(panelRoot.transform, "ToastText", "", font, 14, HexColor("#3F6A58"),
                new Vector2(44f, -498f), new Vector2(732f, 44f), TextAnchor.MiddleCenter);

            UnityEngine.UI.Button saveBtn = CreateButton(panelRoot.transform, "SaveSouvenirButton", "保存纪念长图", font, 18,
                HexColor("#A83024"), HexColor("#F7EFE0"),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-200f, 30f), new Vector2(184f, 44f), customPivot: new Vector2(0.5f, 0f));

            UnityEngine.UI.Button continueBtn = CreateButton(panelRoot.transform, "ContinueScrollButton", "继续赏卷", font, 18,
                HexColor("#5C4733"), HexColor("#F7EFE0"),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(154f, 44f), customPivot: new Vector2(0.5f, 0f));

            UnityEngine.UI.Button replayBtn = CreateButton(panelRoot.transform, "ReplayDemoButton", "重新展卷 (F12)", font, 18,
                new Color(0.24f, 0.21f, 0.18f, 0.85f), HexColor("#F2E6CC"),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(200f, 30f), new Vector2(180f, 44f), customPivot: new Vector2(0.5f, 0f));

            colophonController = hostControllerObj.AddComponent<ColophonController>();
            WireSerialized(colophonController, so =>
            {
                SetRef(so, "colophonPanelRoot", panelRoot);
                SetRef(so, "colophonCaptureRect", rt);
                SetRef(so, "scoresDetailText", scoresDetailText);
                SetRef(so, "caseOutcomesText", caseOutcomesText);
                SetRef(so, "colophonReviewText", reviewText);
                SetRef(so, "colophonSealRoot", sealRoot);
                SetRef(so, "colophonSealCharText", sealCharText);
                SetRef(so, "colophonToastText", toastText);
                SetRef(so, "saveSouvenirButton", saveBtn);
                SetRef(so, "continueScrollButton", continueBtn);
                SetRef(so, "replayDemoButton", replayBtn);

                SerializedProperty hiddenProp = so.FindProperty("hiddenDuringCaptureObjects");
                List<GameObject> toHide = new List<GameObject>
                {
                    saveBtn.gameObject,
                    continueBtn.gameObject,
                    replayBtn.gameObject,
                    toastText.gameObject
                };
                if (staffResetBtnObj != null) toHide.Add(staffResetBtnObj);
                if (scrollChromeObj != null) toHide.Add(scrollChromeObj);
                hiddenProp.arraySize = toHide.Count;
                for (int i = 0; i < toHide.Count; i++)
                {
                    hiddenProp.GetArrayElementAtIndex(i).objectReferenceValue = toHide[i];
                }
            });

            panelRoot.SetActive(false);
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
            Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size,
            Vector2? customPivot = null)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = customPivot ?? anchorMax;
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
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;
        }
    }
}
