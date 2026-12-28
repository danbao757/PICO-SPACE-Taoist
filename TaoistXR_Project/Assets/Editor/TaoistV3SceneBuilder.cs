#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;
using UnityEngine.UI;
using UnityEngine.Video;
using Unity.Mathematics;
using Unity.XR.CoreUtils;
using TaoistMagicAcademy.Core;
using TaoistMagicAcademy.Intro;
using TaoistMagicAcademy.Level1_Charms;
using TaoistMagicAcademy.Level2;
using TaoistMagicAcademy.Level3;
using TaoistMagicAcademy.NPC;

namespace TaoistMagicAcademy.Editor
{
    /// <summary>
    /// Unity 6 (6000.7.0f1 URP) 一键场景生成器：
    /// 自动创建并完整连线 v3 全部 4 个可玩 VR 场景（Scene0 ~ Scene3），
    /// 自动加载 Poly Haven CC0 glTF 道具与 4K HDRI 天空球（未导入时优雅降级为高可读性白盒几何），
    /// 自动生成并配置预制体与 URP 材质，注册至 EditorBuildSettings。
    /// </summary>
    public static class TaoistV3SceneBuilder
    {
        private const string ScenesDir = "Assets/Scenes";
        private const string PrefabsDir = "Assets/Prefabs";
        private const string MaterialsDir = "Assets/Art/GeneratedMaterials";

        private const string Scene0Path = ScenesDir + "/Scene0_StaircaseHall.unity";
        private const string Scene1Path = ScenesDir + "/Scene1_CharmsClass.unity";
        private const string Scene2Path = ScenesDir + "/Scene2_DefenseDuel.unity";
        private const string Scene3Path = ScenesDir + "/Scene3_FlyingClass.unity";

        // D 段（黑魔法防御课）PICO Story 180° 4 连镜定稿视频 & 1440x1440 无损尾帧
        private const string DuelVideoRoot = "Assets/Art/PICO_Story_180/Level2_Duel";
        private const string DuelVidD01 = DuelVideoRoot + "/D01_DuelEstablish.mp4";
        private const string DuelVidD02 = DuelVideoRoot + "/D02_ReflectAndProfessorStepUp.mp4";
        private const string DuelVidD03 = DuelVideoRoot + "/D03_ThunderBreakDropWand.mp4";
        private const string DuelVidD04 = DuelVideoRoot + "/D04_ProfessorReceiveWandApplause.mp4";
        private const string DuelTailD01 = DuelVideoRoot + "/Anchors/D01_TailFrame.png";
        private const string DuelTailD02 = DuelVideoRoot + "/Anchors/D02_TailFrame.png";
        private const string DuelTailD03 = DuelVideoRoot + "/Anchors/D03_TailFrame.png";
        private const string DuelTailD04 = DuelVideoRoot + "/Anchors/D04_TailFrame.png";

        // 高清黑底像素对齐成绩单贴图（0=空白, 1=魔咒S, 2=防御S, 3=飞行S）
        private const string ReportCardUiRoot = "Assets/Art/UI/ReportCards";
        private const string ReportCardTex0 = ReportCardUiRoot + "/ReportCard_0_Empty.png";
        private const string ReportCardTex1 = ReportCardUiRoot + "/ReportCard_1_CharmsS.png";
        private const string ReportCardTex2 = ReportCardUiRoot + "/ReportCard_2_DefenseS.png";
        private const string ReportCardTex3 = ReportCardUiRoot + "/ReportCard_3_FlightS.png";

        private const string HdriDuskPath = "Assets/Art/HDRI/qwantani_dusk_2_puresky_4k.hdr";
        private const string HdriSunsetPath = "Assets/Art/HDRI/belfast_sunset_puresky_4k.hdr";

        private const string PolyHavenRoot = "Assets/Art/Props_Western/PolyHaven_CC0";
        private const string GltfFrameFancy01 = PolyHavenRoot + "/fancy_picture_frame_01/fancy_picture_frame_01_2k.gltf";
        private const string GltfFrameFancy02 = PolyHavenRoot + "/fancy_picture_frame_02/fancy_picture_frame_02_2k.gltf";
        private const string GltfChandelier = PolyHavenRoot + "/lantern_chandelier_01/lantern_chandelier_01_2k.gltf";
        private const string GltfCandleholders = PolyHavenRoot + "/brass_candleholders/brass_candleholders_2k.gltf";
        private const string GltfGoblets = PolyHavenRoot + "/brass_goblets/brass_goblets_2k.gltf";
        private const string GltfLantern01 = PolyHavenRoot + "/Lantern_01/Lantern_01_2k.gltf";
        private const string GltfDiyaLantern = PolyHavenRoot + "/brass_diya_lantern/brass_diya_lantern_2k.gltf";

        // Newly added 2K CC0 Realistic Furniture, Books & Gothic Decor
        private const string GltfWoodenTable02 = PolyHavenRoot + "/wooden_table_02/wooden_table_02_2k.gltf";
        private const string GltfClassicConsole01 = PolyHavenRoot + "/ClassicConsole_01/ClassicConsole_01_2k.gltf";
        private const string GltfGreenChair01 = PolyHavenRoot + "/GreenChair_01/GreenChair_01_2k.gltf";
        private const string GltfWoodenStool01 = PolyHavenRoot + "/wooden_stool_01/wooden_stool_01_2k.gltf";
        private const string GltfBinderNotebook = PolyHavenRoot + "/binder_notebook/binder_notebook_2k.gltf";
        private const string GltfBookEncyclopedia01 = PolyHavenRoot + "/book_encyclopedia_set_01/book_encyclopedia_set_01_2k.gltf";
        private const string GltfMantelClock01 = PolyHavenRoot + "/mantel_clock_01/mantel_clock_01_2k.gltf";
        private const string GltfGothicCabinet01 = PolyHavenRoot + "/GothicCabinet_01/GothicCabinet_01_2k.gltf";
        private const string GltfBookshelfWorn = PolyHavenRoot + "/wooden_bookshelf_worn/wooden_bookshelf_worn_2k.gltf";
        private const string GltfWoodenCrate01 = PolyHavenRoot + "/wooden_crate_01/wooden_crate_01_2k.gltf";
        private const string GltfGothicStatue = PolyHavenRoot + "/gothic_statue/gothic_statue_2k.gltf";

        // 2K CC0 Architectural PBR Textures (diff / nor_gl / rough)
        private const string PolyHavenTexRoot = "Assets/Art/Textures/PolyHaven_CC0";
        private const string TexStoneWallDiff = PolyHavenTexRoot + "/stone_brick_wall_001/stone_brick_wall_001_diff_2k.jpg";
        private const string TexStoneWallNor = PolyHavenTexRoot + "/stone_brick_wall_001/stone_brick_wall_001_nor_gl_2k.png";
        private const string TexStoneWallRough = PolyHavenTexRoot + "/stone_brick_wall_001/stone_brick_wall_001_rough_2k.jpg";

        private const string TexSlateFloorDiff = PolyHavenTexRoot + "/slate_floor_02/slate_floor_02_diff_2k.jpg";
        private const string TexSlateFloorNor = PolyHavenTexRoot + "/slate_floor_02/slate_floor_02_nor_gl_2k.png";
        private const string TexSlateFloorRough = PolyHavenTexRoot + "/slate_floor_02/slate_floor_02_rough_2k.jpg";

        private const string TexDarkWoodDiff = PolyHavenTexRoot + "/dark_wooden_planks/dark_wooden_planks_diff_2k.jpg";
        private const string TexDarkWoodNor = PolyHavenTexRoot + "/dark_wooden_planks/dark_wooden_planks_nor_gl_2k.png";
        private const string TexDarkWoodRough = PolyHavenTexRoot + "/dark_wooden_planks/dark_wooden_planks_rough_2k.jpg";

        // Story props and portrait frames (.glb)
        private const string AiPropsRoot = "Assets/Art/Props_StoryRuntime";
        private const string GlbGothicPortrait = AiPropsRoot + "/Gothic_Portrait.glb";
        private const string GlbCountStag = AiPropsRoot + "/Count_Stag.glb";
        private const string GlbElizabethSapphire = AiPropsRoot + "/Elizabeth_SapphireB.glb";
        private const string GlbFlyingSword = AiPropsRoot + "/flying_sword.glb";
        private const string GlbProfessorHat = AiPropsRoot + "/professor_hat.glb";
        private const string GlbGoldenOrb = AiPropsRoot + "/golden_orb.glb";
        private const string GlbMagicBroom = AiPropsRoot + "/magic_broom.glb";
        private const string GlbProfessorWand = AiPropsRoot + "/professor_wand.glb";

        private const string PrefabTalismanPath = PrefabsDir + "/TalismanProjectile.prefab";
        private const string PrefabWesternSpellPath = PrefabsDir + "/WesternSpellProjectile.prefab";
        private const string PrefabThunderBreakPath = PrefabsDir + "/ThunderBreakVfx.prefab";
        private const string PrefabSkyThunderBoltPath = PrefabsDir + "/SkyThunderBolt.prefab";

        private sealed class RigContext
        {
            public GameObject XrOriginGo;
            public Transform HeadCamera;
            public SmoothSpectatorCamera SpectatorCamera;
            public ShotTriggerBus TriggerBus;
            public TaoistHandPoseDetector HandDetector;
            public SGradeReportCard ReportCard;
            public PoseRecorder PoseRecorder;
            public PoseReplayer PoseReplayer;
            public TaoistVRHandHUD HandHud;
            public GameObject SystemsRoot;
        }

        // =====================================================================
        // Menu Items
        // =====================================================================

        [MenuItem("TaoistMagicAcademy/一键生成全部 4 个 v3 可玩场景", false, 1)]
        public static void BuildAllFourScenes()
        {
            EnsureOutputFolders();
            BuildScene0_StaircaseHallInternal(registerBuildSettings: false);
            BuildScene1_CharmsClassInternal(registerBuildSettings: false);
            BuildScene2_DefenseDuelInternal(registerBuildSettings: false);
            BuildScene3_FlyingClassInternal(registerBuildSettings: false);

            RegisterV3ScenesInBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorSceneManager.OpenScene(Scene0Path, OpenSceneMode.Single);
            Debug.Log("[TaoistV3SceneBuilder] 全部 4 个 v3 可玩场景已生成并注册到 Build Settings！当前已打开 Scene0_StaircaseHall。");
        }

        [MenuItem("TaoistMagicAcademy/生成 Scene 0：旋转楼梯大厅 (Scene0_StaircaseHall)", false, 20)]
        public static void BuildScene0_StaircaseHall()
        {
            EnsureOutputFolders();
            BuildScene0_StaircaseHallInternal(registerBuildSettings: true);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        [MenuItem("TaoistMagicAcademy/生成 Scene 1：魔咒课 (Scene1_CharmsClass)", false, 21)]
        public static void BuildScene1_CharmsClass()
        {
            EnsureOutputFolders();
            BuildScene1_CharmsClassInternal(registerBuildSettings: true);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        [MenuItem("TaoistMagicAcademy/生成 Scene 2：黑魔法防御课 (Scene2_DefenseDuel)", false, 22)]
        public static void BuildScene2_DefenseDuel()
        {
            EnsureOutputFolders();
            BuildScene2_DefenseDuelInternal(registerBuildSettings: true);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        [MenuItem("TaoistMagicAcademy/重建并验证 Scene 2（D段180°影游融合版）", false, 24)]
        public static void BuildAndVerifyScene2()
        {
            EnsureOutputFolders();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            BuildScene2_DefenseDuelInternal(registerBuildSettings: true);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            VerifyScene2StoryIntegration();
        }

        [MenuItem("TaoistMagicAcademy/生成 Scene 3：室外飞行课 (Scene3_FlyingClass)", false, 23)]
        public static void BuildScene3_FlyingClass()
        {
            EnsureOutputFolders();
            BuildScene3_FlyingClassInternal(registerBuildSettings: true);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        // =====================================================================
        // Scene 0: 旋转楼梯大厅 (Scene0_StaircaseHall)
        // =====================================================================

        private static void BuildScene0_StaircaseHallInternal(bool registerBuildSettings)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Skybox & Dusk Lighting
            ApplyHdriSkybox(HdriDuskPath, "Sky_QwantaniDusk.mat", new Color(0.14f, 0.16f, 0.28f), 1.0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.24f, 0.22f, 0.30f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.12f, 0.13f, 0.22f);
            RenderSettings.fogDensity = 0.018f;

            var lightingRoot = new GameObject("Lighting").transform;
            CreateDirectionalLight("DuskMoonLight", lightingRoot, new Vector3(38f, -35f, 0f), new Color(0.68f, 0.76f, 0.96f), 0.95f);
            CreatePointLight("TorchLight_Left", lightingRoot, new Vector3(-2.1f, 2.5f, 1.5f), new Color(1.0f, 0.68f, 0.32f), 6.5f, 10f);
            CreatePointLight("TorchLight_Right", lightingRoot, new Vector3(2.1f, 2.5f, 2.2f), new Color(1.0f, 0.68f, 0.32f), 6.5f, 10f);
            CreatePointLight("AtriumGlowLight", lightingRoot, new Vector3(0f, 5.2f, 8.8f), new Color(0.55f, 0.68f, 1.0f), 8.0f, 16f);

            // 2. Core XR Rig & Systems
            RigContext rig = CreateCoreXrRig(null, Vector3.zero, "Scene0_StaircaseHall");

            // 3. Architecture: Standing Platform + Atrium + Classroom Door + Movable Bridge
            var envRoot = new GameObject("Environment_StaircaseHall").transform;
            Material stoneMat = GetOrCreatePbrLitMaterial(
                "Mat_PBR_DarkSlateFloor_Stair.mat",
                TexSlateFloorDiff, TexSlateFloorNor, TexSlateFloorRough,
                texturedTint: new Color(0.76f, 0.78f, 0.86f),
                fallbackColor: new Color(0.32f, 0.31f, 0.35f),
                tiling: new Vector2(2.6f, 2.4f),
                bumpScale: 1.1f, metallic: 0.04f, smoothnessScale: 0.68f, fallbackSmoothness: 0.28f);
            Material darkStoneMat = GetOrCreatePbrLitMaterial(
                "Mat_PBR_GothicStone_Compact.mat",
                TexStoneWallDiff, TexStoneWallNor, TexStoneWallRough,
                texturedTint: new Color(0.74f, 0.74f, 0.82f),
                fallbackColor: new Color(0.20f, 0.20f, 0.24f),
                tiling: new Vector2(2.4f, 2.2f),
                bumpScale: 1.15f, metallic: 0.02f, smoothnessScale: 0.56f, fallbackSmoothness: 0.30f);
            Material pillarStoneMat = GetOrCreatePbrLitMaterial(
                "Mat_PBR_GothicStonePillar.mat",
                TexStoneWallDiff, TexStoneWallNor, TexStoneWallRough,
                texturedTint: new Color(0.70f, 0.71f, 0.80f),
                fallbackColor: new Color(0.20f, 0.20f, 0.24f),
                tiling: new Vector2(1.4f, 4.5f),
                bumpScale: 1.15f, metallic: 0.02f, smoothnessScale: 0.54f, fallbackSmoothness: 0.30f);
            Material woodMat = GetOrCreatePbrLitMaterial(
                "Mat_PBR_DarkWoodTimber.mat",
                TexDarkWoodDiff, TexDarkWoodNor, TexDarkWoodRough,
                texturedTint: new Color(0.84f, 0.74f, 0.64f),
                fallbackColor: new Color(0.30f, 0.19f, 0.11f),
                tiling: new Vector2(2.2f, 1.5f),
                bumpScale: 1.05f, metallic: 0.02f, smoothnessScale: 0.62f, fallbackSmoothness: 0.32f);
            Material brassMat = GetOrCreateLitMaterial("Mat_AntiqueBrass.mat", new Color(0.78f, 0.58f, 0.24f), 0.85f, 0.65f);
            Material goldGlowMat = GetOrCreateTransparentEmissiveMaterial("Mat_GoldHoloGuide.mat", new Color(1f, 0.82f, 0.28f, 0.36f), new Color(1f, 0.72f, 0.16f) * 2.2f);
            Material cyanGlowMat = GetOrCreateTransparentEmissiveMaterial("Mat_CyanGhostGuide.mat", new Color(0.28f, 0.90f, 1f, 0.34f), new Color(0.25f, 0.85f, 1f) * 2.0f);

            // Standing Platform (never rotates -> zero VR motion sickness)
            var platformRoot = new GameObject("StandingPlatform").transform;
            platformRoot.SetParent(envRoot);
            CreateBox("PlatformFloor", platformRoot, new Vector3(0f, -0.2f, 0.4f), new Vector3(5.2f, 0.4f, 4.6f), stoneMat);
            CreateBox("Wall_Left", platformRoot, new Vector3(-2.65f, 2.3f, 0.8f), new Vector3(0.3f, 5.0f, 5.4f), darkStoneMat);
            CreateBox("Wall_Right", platformRoot, new Vector3(2.65f, 2.3f, 0.8f), new Vector3(0.3f, 5.0f, 5.4f), darkStoneMat);
            CreateBox("Wall_Back", platformRoot, new Vector3(0f, 2.3f, -1.95f), new Vector3(5.6f, 5.0f, 0.3f), darkStoneMat);
            CreateBox("Balustrade_FrontLeft", platformRoot, new Vector3(-1.85f, 0.55f, 2.6f), new Vector3(1.5f, 0.95f, 0.22f), darkStoneMat);
            CreateBox("Balustrade_FrontRight", platformRoot, new Vector3(1.85f, 0.55f, 2.6f), new Vector3(1.5f, 0.95f, 0.22f), darkStoneMat);

            // Realistic Gothic Hall Props along back wall of StandingPlatform (clear of VR reach & tutorial area)
            var stairDecorRoot = new GameObject("StaircaseHall_RealisticProps").transform;
            stairDecorRoot.SetParent(platformRoot);
            InstantiateGltfOrFallback("HallBackConsole", GltfClassicConsole01, stairDecorRoot,
                new Vector3(0f, 0f, -1.45f), Quaternion.identity, Vector3.one,
                p => CreateBox("FallbackConsole", p, new Vector3(0f, 0.46f, 0f), new Vector3(1.5f, 0.92f, 0.55f), woodMat));
            InstantiateGltfOrFallback("HallConsole_Clock", GltfMantelClock01, stairDecorRoot,
                new Vector3(0f, 0.95f, -1.45f), Quaternion.identity, Vector3.one * 1.3f,
                p => CreateBox("FallbackClock", p, new Vector3(0f, 0.11f, 0f), new Vector3(0.38f, 0.22f, 0.14f), woodMat, withCollider: false));
            InstantiateGltfOrFallback("HallConsole_Candleholders", GltfCandleholders, stairDecorRoot,
                new Vector3(-0.54f, 0.95f, -1.45f), Quaternion.identity, Vector3.one * 0.95f,
                p => CreateCylinder("FallbackCandle", p, new Vector3(0f, 0.14f, 0f), new Vector3(0.08f, 0.14f, 0.08f), brassMat, withCollider: false));
            InstantiateGltfOrFallback("HallConsole_Books", GltfBookEncyclopedia01, stairDecorRoot,
                new Vector3(0.28f, 0.95f, -1.45f), Quaternion.Euler(0f, -12f, 0f), Vector3.one * 0.78f,
                p => CreateBox("FallbackBooks", p, new Vector3(0.2f, 0.11f, 0f), new Vector3(0.4f, 0.22f, 0.16f), woodMat, withCollider: false));
            InstantiateGltfOrFallback("HallCornerCrate_L", GltfWoodenCrate01, stairDecorRoot,
                new Vector3(-1.95f, 0f, -1.35f), Quaternion.Euler(0f, 18f, 0f), Vector3.one * 0.95f,
                p => CreateBox("FallbackCrate", p, new Vector3(0f, 0.18f, 0f), new Vector3(0.78f, 0.35f, 0.40f), woodMat));
            InstantiateGltfOrFallback("HallCornerStool_R", GltfWoodenStool01, stairDecorRoot,
                new Vector3(1.95f, 0f, -1.30f), Quaternion.Euler(0f, -22f, 0f), Vector3.one * 1.05f,
                p => CreateCylinder("FallbackStool", p, new Vector3(0f, 0.24f, 0f), new Vector3(0.42f, 0.24f, 0.42f), woodMat));

            // Distant Atrium Gothic Arches & Columns
            var atriumRoot = new GameObject("AtriumColumns").transform;
            atriumRoot.SetParent(envRoot);
            float[] colX = { -5.2f, 5.2f };
            float[] colZ = { 5.2f, 9.2f, 13.2f };
            for (int ix = 0; ix < colX.Length; ix++)
            {
                for (int iz = 0; iz < colZ.Length; iz++)
                {
                    CreateCylinder($"AtriumPillar_{ix}_{iz}", atriumRoot, new Vector3(colX[ix], 4.5f, colZ[iz]), new Vector3(0.75f, 7.5f, 0.75f), pillarStoneMat);
                }
            }
            CreateBox("AtriumArchBeam_1", atriumRoot, new Vector3(0f, 8.2f, 5.2f), new Vector3(11.2f, 0.65f, 0.65f), darkStoneMat);
            CreateBox("AtriumArchBeam_2", atriumRoot, new Vector3(0f, 8.2f, 9.2f), new Vector3(11.2f, 0.65f, 0.65f), darkStoneMat);

            // Poly Haven Lantern accents on balustrade corners
            InstantiateGltfOrFallback("BalustradeLantern_L", GltfLantern01, platformRoot, new Vector3(-1.25f, 1.05f, 2.55f), Quaternion.identity, Vector3.one * 0.75f,
                p => CreateCylinder("FallbackLantern", p, new Vector3(0f, 0.16f, 0f), new Vector3(0.16f, 0.16f, 0.16f), brassMat));
            InstantiateGltfOrFallback("BalustradeLantern_R", GltfDiyaLantern, platformRoot, new Vector3(1.25f, 1.05f, 2.55f), Quaternion.identity, Vector3.one * 0.85f,
                p => CreateCylinder("FallbackLantern", p, new Vector3(0f, 0.16f, 0f), new Vector3(0.16f, 0.16f, 0.16f), brassMat));

            // Classroom Landing & Door Glow Guide
            var landingRoot = new GameObject("ClassroomLanding").transform;
            landingRoot.SetParent(envRoot);
            CreateBox("LandingFloor", landingRoot, new Vector3(0f, 0.85f, 10.6f), new Vector3(5.6f, 0.4f, 4.6f), stoneMat);
            CreateBox("ClassroomArchWall", landingRoot, new Vector3(0f, 3.6f, 12.6f), new Vector3(6.4f, 5.6f, 0.4f), darkStoneMat);
            CreateBox("ClassroomDoorPanel", landingRoot, new Vector3(0f, 2.55f, 12.35f), new Vector3(2.1f, 3.1f, 0.16f), woodMat);
            CreateBox("ClassroomDoorFrameTop", landingRoot, new Vector3(0f, 4.2f, 12.3f), new Vector3(2.5f, 0.28f, 0.28f), brassMat);

            // Gothic Stone Statues flanking the Hogwarts classroom entrance on the landing (top of LandingFloor = 1.05f)
            InstantiateGltfOrFallback("DoorGuardianStatue_L", GltfGothicStatue, landingRoot,
                new Vector3(-2.05f, 1.05f, 11.45f), Quaternion.Euler(0f, 165f, 0f), Vector3.one * 0.78f,
                p => CreateCylinder("FallbackStatue_L", p, new Vector3(0f, 0.75f, 0f), new Vector3(0.55f, 0.75f, 0.55f), darkStoneMat, withCollider: false));
            InstantiateGltfOrFallback("DoorGuardianStatue_R", GltfGothicStatue, landingRoot,
                new Vector3(2.05f, 1.05f, 11.45f), Quaternion.Euler(0f, -165f, 0f), Vector3.one * 0.78f,
                p => CreateCylinder("FallbackStatue_R", p, new Vector3(0f, 0.75f, 0f), new Vector3(0.55f, 0.75f, 0.55f), darkStoneMat, withCollider: false));

            var doorGlowGuide = new GameObject("ClassroomDoorGlowGuide");
            doorGlowGuide.transform.SetParent(landingRoot);
            doorGlowGuide.transform.position = new Vector3(0f, 2.55f, 12.15f);
            CreateBox("DoorAuraPlane", doorGlowGuide.transform, Vector3.zero, new Vector3(2.35f, 3.35f, 0.08f), goldGlowMat, withCollider: false);
            CreatePointLight("DoorGlowPointLight", doorGlowGuide.transform, new Vector3(0f, 0.2f, -0.6f), new Color(1f, 0.82f, 0.35f), 8f, 8f);
            doorGlowGuide.SetActive(false);

            // Movable Disconnected Stone Staircase Bridge + StairDockedPose
            var stairDockedPose = new GameObject("StairDockedPose").transform;
            stairDockedPose.SetParent(envRoot);
            stairDockedPose.position = new Vector3(0f, 0f, 5.5f);
            stairDockedPose.rotation = Quaternion.identity;

            var movableStairBridge = new GameObject("MovableStairBridge").transform;
            movableStairBridge.SetParent(envRoot);
            // Initially disconnected off to the right and angled
            movableStairBridge.position = new Vector3(3.6f, 0.15f, 5.8f);
            movableStairBridge.rotation = Quaternion.Euler(0f, 36f, 0f);
            BuildStoneStairBridgeGeometry(movableStairBridge, stoneMat, darkStoneMat, brassMat);

            // 4. Picture frames and MagicPortraitController
            var portraitsRoot = new GameObject("MagicPortraits").transform;
            portraitsRoot.SetParent(envRoot);

            MagicPortraitController frameAPortrait = CreateMagicPortraitUnit(
                "FrameA_Portrait", GltfFrameFancy01, portraitsRoot,
                new Vector3(-2.46f, 1.85f, 0.45f), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 1.15f,
                new Color(0.28f, 0.22f, 0.34f));

            MagicPortraitController frameBPortrait = CreateMagicPortraitUnit(
                "FrameB_Portrait", GltfFrameFancy02, portraitsRoot,
                new Vector3(-2.46f, 1.85f, 2.05f), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 1.15f,
                new Color(0.22f, 0.28f, 0.36f));

            MagicPortraitController fatLadyPortrait = CreateMagicPortraitUnit(
                "FatLady_Portrait", GlbGothicPortrait, portraitsRoot,
                new Vector3(2.46f, 1.90f, 1.35f), Quaternion.Euler(0f, -90f, 0f), Vector3.one * 1.25f,
                new Color(0.42f, 0.24f, 0.26f), "Gothic_Portrait");

            // The Count uses the oval artwork mesh in the stag frame.
            InstantiateGltfOrFallback("DecorFrame_Hanging03", GlbCountStag, portraitsRoot,
                new Vector3(2.46f, 1.85f, -0.45f), Quaternion.Euler(0f, -90f, 0f), Vector3.one * 0.96f,
                p => CreateFallbackPictureFrame(p, brassMat, woodMat, new Color(0.25f, 0.28f, 0.24f)));

            // 5. Gesture Tutorial Props: Floor Prop + Tilted Painting Frame + Snap Target + Ghost Guide
            var tutorialRoot = new GameObject("TutorialInteractions").transform;
            tutorialRoot.SetParent(envRoot);

            // Small stone plinth + glowing tutorial floor prop (easy pinch reach)
            CreateCylinder("TutorialPropPedestal", tutorialRoot, new Vector3(-0.48f, 0.34f, 0.85f), new Vector3(0.32f, 0.34f, 0.32f), stoneMat);
            Material runeOrbMat = GetOrCreateLitMaterial("Mat_TutorialRuneOrb.mat", new Color(1f, 0.82f, 0.24f), 0.7f, 0.8f, new Color(1f, 0.65f, 0.1f) * 1.5f);
            GameObject tutorialFloorProp = CreateSphere("TutorialFloorProp", tutorialRoot, new Vector3(-0.48f, 0.76f, 0.85f), Vector3.one * 0.16f, runeOrbMat);

            // Elizabeth starts on the floor and hangs from the tutorial snap target.
            var tiltPaintingFrame = new GameObject("TiltPaintingFrame").transform;
            tiltPaintingFrame.SetParent(tutorialRoot);
            tiltPaintingFrame.position = new Vector3(0.55f, 1.18f, 0.95f);
            tiltPaintingFrame.rotation = Quaternion.Euler(0f, -24f, 22f);
            InstantiateGltfOrFallback("FrameModel", GlbElizabethSapphire, tiltPaintingFrame, Vector3.zero, Quaternion.identity, Vector3.one * 0.95f,
                p => CreateFallbackPictureFrame(p, brassMat, woodMat, new Color(0.45f, 0.35f, 0.22f), 0.42f, 0.54f));

            // Snap Target + Translucent Ghost Guide
            var paintingSnapTarget = new GameObject("PaintingSnapTarget").transform;
            paintingSnapTarget.SetParent(tutorialRoot);
            paintingSnapTarget.position = new Vector3(1.12f, 1.52f, 1.55f);
            paintingSnapTarget.rotation = Quaternion.Euler(0f, -42f, 0f);

            var paintingGhostGuide = new GameObject("PaintingGhostGuide");
            paintingGhostGuide.transform.SetParent(tutorialRoot);
            paintingGhostGuide.transform.SetPositionAndRotation(paintingSnapTarget.position, paintingSnapTarget.rotation);
            CreateBox("GhostFrameBacking", paintingGhostGuide.transform, Vector3.zero, new Vector3(0.46f, 0.58f, 0.04f), cyanGlowMat, withCollider: false);
            CreateBox("GhostBorderTop", paintingGhostGuide.transform, new Vector3(0f, 0.30f, 0f), new Vector3(0.52f, 0.04f, 0.06f), goldGlowMat, withCollider: false);
            CreateBox("GhostBorderBottom", paintingGhostGuide.transform, new Vector3(0f, -0.30f, 0f), new Vector3(0.52f, 0.04f, 0.06f), goldGlowMat, withCollider: false);

            // 6. Wire RotatingStaircaseHallController
            var controllerGo = new GameObject("RotatingStaircaseHallController");
            var sfxSource = controllerGo.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            var hallCtrl = controllerGo.AddComponent<RotatingStaircaseHallController>();

            var so = new SerializedObject(hallCtrl);
            SetObjRef(so, "triggerBus", rig.TriggerBus);
            SetObjRef(so, "handDetector", rig.HandDetector);
            SetObjRef(so, "reportCard", rig.ReportCard);
            SetObjRef(so, "frameAPortrait", frameAPortrait);
            SetObjRef(so, "frameBPortrait", frameBPortrait);
            SetObjRef(so, "fatLadyPortrait", fatLadyPortrait);
            SetObjRef(so, "tutorialFloorProp", tutorialFloorProp.transform);
            SetObjRef(so, "tiltPaintingFrame", tiltPaintingFrame);
            SetObjRef(so, "paintingSnapTarget", paintingSnapTarget);
            SetObjRef(so, "paintingGhostGuide", paintingGhostGuide);
            SetObjRef(so, "movableStairBridge", movableStairBridge);
            SetObjRef(so, "stairDockedPose", stairDockedPose);
            SetObjRef(so, "classroomDoorGlowGuide", doorGlowGuide);
            SetObjRef(so, "sfxSource", sfxSource);
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, Scene0Path);
            if (registerBuildSettings) RegisterV3ScenesInBuildSettings();
            Debug.Log($"[TaoistV3SceneBuilder] Scene 0 生成完成：{Scene0Path}");
        }

        // =====================================================================
        // Scene 1: 魔咒课 (Scene1_CharmsClass)
        // =====================================================================

        private static void BuildScene1_CharmsClassInternal(bool registerBuildSettings)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Warm Candlelit Gothic Hall Atmosphere
            ApplyHdriSkybox(HdriDuskPath, "Sky_QwantaniDusk.mat", new Color(0.18f, 0.12f, 0.08f), 0.55f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.32f, 0.24f, 0.17f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.19f, 0.13f, 0.09f);
            RenderSettings.fogDensity = 0.014f;

            var lightingRoot = new GameObject("Lighting").transform;
            CreateDirectionalLight("WarmGothicSunLight", lightingRoot, new Vector3(44f, -26f, 0f), new Color(1.0f, 0.82f, 0.56f), 1.25f);

            // 2. Core XR Rig
            RigContext rig = CreateCoreXrRig(null, new Vector3(0f, 0f, 0f), "Scene1_CharmsClass");

            // 3. Shared Gothic Hall Shell (Warm Candlelit Mode)
            var envRoot = new GameObject("Environment_GothicClassroom").transform;
            BuildGothicHallShell(envRoot, lightingRoot, warmCandleTheme: true, includeLectern: true);

            Material woodMat = GetOrCreateLitMaterial("Mat_AntiqueWood.mat", new Color(0.30f, 0.19f, 0.11f), 0.05f, 0.32f);
            Material brassMat = GetOrCreateLitMaterial("Mat_AntiqueBrass.mat", new Color(0.78f, 0.58f, 0.24f), 0.85f, 0.65f);
            Material bookRedMat = GetOrCreateLitMaterial("Mat_SpellbookCrimson.mat", new Color(0.56f, 0.12f, 0.14f), 0.1f, 0.4f);
            Material bookBlueMat = GetOrCreateLitMaterial("Mat_SpellbookIndigo.mat", new Color(0.14f, 0.22f, 0.48f), 0.1f, 0.4f);
            Material featherMat = GetOrCreateLitMaterial("Mat_DemoFeather.mat", new Color(0.96f, 0.95f, 0.92f), 0.05f, 0.35f, new Color(0.35f, 0.33f, 0.28f));
            Material ghostMat = GetOrCreateTransparentEmissiveMaterial("Mat_GoldHoloGuide.mat", new Color(1f, 0.82f, 0.28f, 0.36f), new Color(1f, 0.72f, 0.16f) * 2.2f);
            Material hatMat = GetOrCreateLitMaterial("Mat_WizardHatNavy.mat", new Color(0.10f, 0.13f, 0.28f), 0.12f, 0.38f);

            // Poly Haven props on Professor Lectern & Side Tables (ClassicConsole_01 tabletop sits at y = 1.35f on dais)
            InstantiateGltfOrFallback("Lectern_Candleholders", GltfCandleholders, envRoot, new Vector3(-0.55f, 1.35f, 5.15f), Quaternion.identity, Vector3.one,
                p => CreateCylinder("FallbackCandle", p, new Vector3(0f, 0.15f, 0f), new Vector3(0.08f, 0.15f, 0.08f), brassMat));
            InstantiateGltfOrFallback("Lectern_Goblets", GltfGoblets, envRoot, new Vector3(0.55f, 1.35f, 5.15f), Quaternion.identity, Vector3.one,
                p => CreateCylinder("FallbackGoblet", p, new Vector3(0f, 0.11f, 0f), new Vector3(0.09f, 0.11f, 0.09f), brassMat));
            InstantiateGltfOrFallback("Lectern_Grimoire", GltfBinderNotebook, envRoot, new Vector3(-0.08f, 1.35f, 5.12f), Quaternion.Euler(0f, 180f, 0f), Vector3.one * 0.92f,
                p => CreateBox("FallbackLecternBook", p, new Vector3(0f, 0.02f, 0f), new Vector3(0.32f, 0.04f, 0.22f), bookRedMat, withCollider: false));
            InstantiateGltfOrFallback("Lectern_Spellbooks", GltfBookEncyclopedia01, envRoot, new Vector3(0.18f, 1.35f, 5.26f), Quaternion.Euler(0f, 172f, 0f), Vector3.one * 0.65f,
                p => CreateBox("FallbackLecternStack", p, new Vector3(0.15f, 0.08f, 0f), new Vector3(0.32f, 0.16f, 0.14f), bookBlueMat, withCollider: false));

            // Realistic Gothic Classroom Furnishings along side walls & student seating (bookshelves, cabinets, chairs, crates)
            var classFurnRoot = new GameObject("ClassroomFurnishings_Realistic").transform;
            classFurnRoot.SetParent(envRoot);

            float[] shelfZ = { 0.2f, 7.2f };
            for (int i = 0; i < shelfZ.Length; i++)
            {
                float z = shelfZ[i];
                InstantiateGltfOrFallback($"ClassroomBookshelf_L{i + 1}", GltfBookshelfWorn, classFurnRoot,
                    new Vector3(-5.85f, 0f, z), Quaternion.Euler(0f, 90f, 0f), Vector3.one,
                    p => CreateBox("FallbackBookshelf", p, new Vector3(0f, 1.03f, 0f), new Vector3(1.36f, 2.06f, 0.56f), woodMat));
                InstantiateGltfOrFallback($"BookshelfRow_L{i + 1}", GltfBookEncyclopedia01, classFurnRoot,
                    new Vector3(-5.78f, 1.15f, z + 0.25f), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 0.95f,
                    p => CreateBox("FallbackShelfBooks", p, new Vector3(0.25f, 0.11f, 0f), new Vector3(0.50f, 0.22f, 0.16f), bookBlueMat, withCollider: false));

                InstantiateGltfOrFallback($"ClassroomBookshelf_R{i + 1}", GltfBookshelfWorn, classFurnRoot,
                    new Vector3(5.85f, 0f, z), Quaternion.Euler(0f, -90f, 0f), Vector3.one,
                    p => CreateBox("FallbackBookshelf", p, new Vector3(0f, 1.03f, 0f), new Vector3(1.36f, 2.06f, 0.56f), woodMat));
                InstantiateGltfOrFallback($"BookshelfRow_R{i + 1}", GltfBookEncyclopedia01, classFurnRoot,
                    new Vector3(5.78f, 1.15f, z - 0.25f), Quaternion.Euler(0f, -90f, 0f), Vector3.one * 0.95f,
                    p => CreateBox("FallbackShelfBooks", p, new Vector3(0.25f, 0.11f, 0f), new Vector3(0.50f, 0.22f, 0.16f), bookRedMat, withCollider: false));
            }

            InstantiateGltfOrFallback("ClassroomCabinet_L", GltfGothicCabinet01, classFurnRoot,
                new Vector3(-5.65f, 0f, 3.8f), Quaternion.Euler(0f, 90f, 0f), Vector3.one,
                p => CreateBox("FallbackCabinet", p, new Vector3(0f, 1.18f, 0f), new Vector3(1.68f, 2.36f, 0.90f), woodMat));
            InstantiateGltfOrFallback("ClassroomCabinet_R", GltfGothicCabinet01, classFurnRoot,
                new Vector3(5.65f, 0f, 3.8f), Quaternion.Euler(0f, -90f, 0f), Vector3.one,
                p => CreateBox("FallbackCabinet", p, new Vector3(0f, 1.18f, 0f), new Vector3(1.68f, 2.36f, 0.90f), woodMat));

            // Rear classroom vintage console + clock + crates + student chairs
            InstantiateGltfOrFallback("ClassroomBackConsole", GltfClassicConsole01, classFurnRoot,
                new Vector3(0f, 0f, -4.35f), Quaternion.identity, Vector3.one,
                p => CreateBox("FallbackConsole", p, new Vector3(0f, 0.46f, 0f), new Vector3(1.52f, 0.92f, 0.56f), woodMat));
            InstantiateGltfOrFallback("ClassroomBackClock", GltfMantelClock01, classFurnRoot,
                new Vector3(0f, 0.95f, -4.35f), Quaternion.identity, Vector3.one * 1.35f,
                p => CreateBox("FallbackClock", p, new Vector3(0f, 0.11f, 0f), new Vector3(0.38f, 0.22f, 0.14f), woodMat, withCollider: false));
            InstantiateGltfOrFallback("ClassroomCrate_L", GltfWoodenCrate01, classFurnRoot,
                new Vector3(-4.85f, 0f, -3.45f), Quaternion.Euler(0f, 20f, 0f), Vector3.one,
                p => CreateBox("FallbackCrate", p, new Vector3(0f, 0.18f, 0f), new Vector3(0.80f, 0.35f, 0.40f), woodMat));
            InstantiateGltfOrFallback("ClassroomCrate_R", GltfWoodenCrate01, classFurnRoot,
                new Vector3(4.85f, 0f, -3.45f), Quaternion.Euler(0f, -16f, 0f), Vector3.one,
                p => CreateBox("FallbackCrate", p, new Vector3(0f, 0.18f, 0f), new Vector3(0.80f, 0.35f, 0.40f), woodMat));

            Vector3[] chairCoords =
            {
                new Vector3(-2.35f, 0f, 1.65f),
                new Vector3(2.35f, 0f, 1.65f),
                new Vector3(-2.65f, 0f, 3.55f),
                new Vector3(2.65f, 0f, 3.55f)
            };
            for (int i = 0; i < chairCoords.Length; i++)
            {
                string seatGltf = (i % 2 == 0) ? GltfGreenChair01 : GltfWoodenStool01;
                Vector3 seatScale = (i % 2 == 0) ? Vector3.one * 0.90f : Vector3.one * 1.10f;
                Vector3 lookDir = (new Vector3(0f, 0f, 5.5f) - chairCoords[i]).normalized;
                InstantiateGltfOrFallback($"StudentSeat_{i + 1:00}", seatGltf, classFurnRoot,
                    chairCoords[i], Quaternion.LookRotation(lookDir, Vector3.up), seatScale,
                    p => CreateCylinder("FallbackSeat", p, new Vector3(0f, 0.25f, 0f), new Vector3(0.42f, 0.25f, 0.42f), woodMat));
            }

            // 4. Characters: 1 Classical Bearded+Glasses+Hat Professor + 4 Robed Students
            var npcsRoot = new GameObject("NPCs_CharmsClass").transform;
            NpcDirectorRig professorRig = CreateWhiteboxProfessor(
                "Professor_Charms", npcsRoot, new Vector3(0f, 0.35f, 5.65f), Quaternion.Euler(0f, 180f, 0f),
                rig.HeadCamera, new Color(0.24f, 0.12f, 0.18f), includeAttachedHat: false,
                out Transform hatSnapTargetOnHead, out _);

            NpcDirectorRig[] studentRigs = new NpcDirectorRig[4];
            Vector3[] studentPositions =
            {
                new Vector3(-2.35f, 0f, 2.55f),
                new Vector3(2.35f, 0f, 2.55f),
                new Vector3(-2.65f, 0f, 4.35f),
                new Vector3(2.65f, 0f, 4.35f)
            };
            Color[] scarfColors =
            {
                new Color(0.75f, 0.16f, 0.16f),
                new Color(0.14f, 0.52f, 0.26f),
                new Color(0.16f, 0.36f, 0.72f),
                new Color(0.85f, 0.65f, 0.15f)
            };
            for (int i = 0; i < 4; i++)
            {
                Vector3 lookDir = (new Vector3(0f, 0f, 5.5f) - studentPositions[i]).normalized;
                studentRigs[i] = CreateWhiteboxStudent(
                    $"Student_0{i + 1}", npcsRoot, studentPositions[i], Quaternion.LookRotation(lookDir, Vector3.up),
                    rig.HeadCamera, scarfColors[i], out _);
            }

            // 5. Demo Feather (vibrates while students cast) on realistic wooden desk
            var propsRoot = new GameObject("CharmsProps").transform;
            InstantiateGltfOrFallback("FrontDemoDesk", GltfWoodenTable02, propsRoot,
                new Vector3(-1.62f, 0f, 1.95f), Quaternion.identity, new Vector3(0.95f, 1.0f, 0.90f),
                p => CreateBox("FallbackDemoDesk", p, new Vector3(0f, 0.40f, 0f), new Vector3(1.1f, 0.80f, 0.62f), woodMat));
            InstantiateGltfOrFallback("DemoDesk_Grimoire", GltfBinderNotebook, propsRoot,
                new Vector3(-1.92f, 0.805f, 1.98f), Quaternion.Euler(0f, 16f, 0f), Vector3.one * 0.85f,
                p => CreateBox("FallbackDemoBook", p, new Vector3(0f, 0.015f, 0f), new Vector3(0.24f, 0.03f, 0.18f), bookBlueMat, withCollider: false));

            var demoFeather = new GameObject("DemoFeather").transform;
            demoFeather.SetParent(propsRoot);
            demoFeather.position = new Vector3(-1.55f, 0.84f, 1.95f);
            CreateBox("FeatherQuill", demoFeather, Vector3.zero, new Vector3(0.015f, 0.015f, 0.28f), featherMat, withCollider: false);
            CreateSphere("FeatherVane", demoFeather, new Vector3(0f, 0f, 0.04f), new Vector3(0.08f, 0.018f, 0.18f), featherMat, withCollider: false);

            // 6. Three IconicRestoreItems (Flying Book, Desk, Professor's Wizard Hat)
            var iconicRoot = new GameObject("IconicRestoreItems").transform;
            iconicRoot.SetParent(propsRoot);

            // Item 1: Flying Book (realistic Poly Haven hardcover spellbook set with whitebox fallback)
            InstantiateGltfOrFallback("BookTableBase", GltfWoodenTable02, propsRoot,
                new Vector3(-0.62f, 0f, 2.05f), Quaternion.identity, new Vector3(0.62f, 1.0f, 0.78f),
                p => CreateBox("FallbackBookTable", p, new Vector3(0f, 0.40f, 0f), new Vector3(0.68f, 0.80f, 0.56f), woodMat));
            var bookItem = new GameObject("Iconic_FlyingBook").transform;
            bookItem.SetParent(iconicRoot);
            bookItem.position = new Vector3(-0.62f, 0.81f, 2.05f);
            InstantiateGltfOrFallback("FlyingBook_RealisticModel", GltfBookEncyclopedia01, bookItem,
                new Vector3(-0.22f, 0f, -0.02f), Quaternion.identity, Vector3.one * 0.88f,
                p =>
                {
                    CreateBox("BookCover", p, new Vector3(0.22f, 0.04f, 0.02f), new Vector3(0.28f, 0.07f, 0.36f), bookRedMat);
                    CreateBox("BookGoldClasp", p, new Vector3(0.365f, 0.04f, 0.02f), new Vector3(0.02f, 0.08f, 0.12f), brassMat, withCollider: false);
                });

            var bookGhost = new GameObject("Ghost_FlyingBook");
            bookGhost.transform.SetParent(iconicRoot);
            bookGhost.transform.SetPositionAndRotation(bookItem.position, bookItem.rotation);
            CreateBox("GhostMesh", bookGhost.transform, new Vector3(0f, 0.11f, 0f), new Vector3(0.50f, 0.23f, 0.18f), ghostMat, withCollider: false);
            bookGhost.SetActive(false);

            // Item 2: Student Desk (realistic Poly Haven wooden_table_02 with whitebox fallback)
            var deskItem = new GameObject("Iconic_ClassDesk").transform;
            deskItem.SetParent(iconicRoot);
            deskItem.position = new Vector3(1.25f, 0f, 2.25f);
            InstantiateGltfOrFallback("ClassDesk_RealisticModel", GltfWoodenTable02, deskItem,
                Vector3.zero, Quaternion.identity, Vector3.one,
                p => BuildWoodenDeskGeometry(p, woodMat, brassMat));

            var deskGhost = new GameObject("Ghost_ClassDesk");
            deskGhost.transform.SetParent(iconicRoot);
            deskGhost.transform.SetPositionAndRotation(deskItem.position, deskItem.rotation);
            CreateBox("GhostTop", deskGhost.transform, new Vector3(0f, 0.78f, 0f), new Vector3(1.14f, 0.10f, 0.72f), ghostMat, withCollider: false);
            CreateBox("GhostBody", deskGhost.transform, new Vector3(0f, 0.38f, 0f), new Vector3(1.02f, 0.72f, 0.60f), ghostMat, withCollider: false);
            deskGhost.SetActive(false);

            // Item 3: Professor's Pointed Wizard Hat (starts on Professor's head, snaps back onto Professor's head)
            var hatItem = new GameObject("Iconic_ProfessorHat").transform;
            hatItem.SetParent(iconicRoot);
            hatItem.SetPositionAndRotation(hatSnapTargetOnHead.position, hatSnapTargetOnHead.rotation);
            if (!TryAttachNormalizedGlbProp(
                    GlbProfessorHat, hatItem, "ProfessorHat_AIModel",
                    targetMaxSize: 0.44f, desiredLongestAxis: Vector3.zero,
                    localOffset: Vector3.zero, extraEulerOffset: Vector3.zero,
                    alignBottomToOffset: true))
            {
                BuildWizardHatGeometry(hatItem, hatMat, brassMat);
            }

            var hatGhost = new GameObject("Ghost_ProfessorHat");
            hatGhost.transform.SetParent(hatSnapTargetOnHead);
            hatGhost.transform.localPosition = Vector3.zero;
            hatGhost.transform.localRotation = Quaternion.identity;
            CreateCylinder("GhostBrim", hatGhost.transform, new Vector3(0f, 0.02f, 0f), new Vector3(0.46f, 0.022f, 0.46f), ghostMat, withCollider: false);
            CreateCylinder("GhostCone", hatGhost.transform, new Vector3(0f, 0.21f, 0f), new Vector3(0.22f, 0.19f, 0.22f), ghostMat, withCollider: false);
            hatGhost.SetActive(false);

            // 7. Eight Ambient Floating Props (realistic Poly Haven desks, chair, stool, spellbooks, clock, brassware)
            var ambientRoot = new GameObject("AmbientFloatingProps").transform;
            ambientRoot.SetParent(propsRoot);
            var ambientList = new List<Transform>();

            Vector3[] ambientCoords =
            {
                new Vector3(-3.35f, 0f, 2.0f),
                new Vector3(3.35f, 0f, 2.0f),
                new Vector3(-3.55f, 0f, 3.85f),
                new Vector3(3.55f, 0f, 3.85f),
                new Vector3(-1.95f, 0.86f, 3.65f),
                new Vector3(1.95f, 0.86f, 3.65f),
                new Vector3(-1.55f, 0.86f, 4.75f),
                new Vector3(1.55f, 0.86f, 4.75f)
            };

            for (int i = 0; i < ambientCoords.Length; i++)
            {
                var prop = new GameObject($"AmbientProp_{i + 1:00}").transform;
                prop.SetParent(ambientRoot);
                prop.position = ambientCoords[i];

                if (i < 2)
                {
                    InstantiateGltfOrFallback("AmbientDeskModel", GltfWoodenTable02, prop,
                        Vector3.zero, Quaternion.identity, Vector3.one,
                        p => BuildWoodenDeskGeometry(p, woodMat, brassMat));
                }
                else if (i == 2)
                {
                    InstantiateGltfOrFallback("AmbientChairModel", GltfGreenChair01, prop,
                        Vector3.zero, Quaternion.Euler(0f, 28f, 0f), Vector3.one * 0.92f,
                        p =>
                        {
                            CreateCylinder("StoolSeat", p, new Vector3(0f, 0.50f, 0f), new Vector3(0.42f, 0.05f, 0.42f), woodMat);
                            CreateCylinder("StoolLeg", p, new Vector3(0f, 0.25f, 0f), new Vector3(0.12f, 0.25f, 0.12f), woodMat);
                        });
                }
                else if (i == 3)
                {
                    InstantiateGltfOrFallback("AmbientStoolModel", GltfWoodenStool01, prop,
                        Vector3.zero, Quaternion.Euler(0f, -18f, 0f), Vector3.one * 1.12f,
                        p =>
                        {
                            CreateCylinder("StoolSeat", p, new Vector3(0f, 0.50f, 0f), new Vector3(0.42f, 0.05f, 0.42f), woodMat);
                            CreateCylinder("StoolLeg", p, new Vector3(0f, 0.25f, 0f), new Vector3(0.12f, 0.25f, 0.12f), woodMat);
                        });
                }
                else if (i == 4)
                {
                    InstantiateGltfOrFallback("AmbientBookSetModel", GltfBookEncyclopedia01, prop,
                        new Vector3(-0.21f, 0f, -0.02f), Quaternion.identity, Vector3.one * 0.85f,
                        p =>
                        {
                            CreateBox("BookBottom", p, new Vector3(0.21f, 0.03f, 0.02f), new Vector3(0.28f, 0.06f, 0.34f), bookBlueMat);
                            CreateBox("BookTop", p, new Vector3(0.23f, 0.095f, 0.01f), new Vector3(0.25f, 0.055f, 0.31f), bookRedMat);
                        });
                }
                else if (i == 5)
                {
                    InstantiateGltfOrFallback("AmbientGrimoireModel", GltfBinderNotebook, prop,
                        new Vector3(-0.16f, 0f, 0f), Quaternion.Euler(0f, -20f, 0f), Vector3.one * 1.25f,
                        p =>
                        {
                            CreateBox("BookBottom", p, new Vector3(0.16f, 0.03f, 0f), new Vector3(0.28f, 0.06f, 0.34f), bookBlueMat);
                            CreateBox("BookTop", p, new Vector3(0.18f, 0.095f, -0.01f), new Vector3(0.25f, 0.055f, 0.31f), bookRedMat);
                        });
                }
                else if (i == 6)
                {
                    InstantiateGltfOrFallback("AmbientClockModel", GltfMantelClock01, prop,
                        Vector3.zero, Quaternion.identity, Vector3.one * 1.28f,
                        p => CreateCylinder("FallbackChalice", p, new Vector3(0f, 0.14f, 0f), new Vector3(0.12f, 0.14f, 0.12f), brassMat));
                }
                else
                {
                    InstantiateGltfOrFallback("AmbientBrassModel", GltfCandleholders, prop,
                        Vector3.zero, Quaternion.identity, Vector3.one,
                        p => CreateCylinder("FallbackChalice", p, new Vector3(0f, 0.14f, 0f), new Vector3(0.12f, 0.14f, 0.12f), brassMat));
                }

                ambientList.Add(prop);
            }

            // 8. Telekinesis Beam
            var vfxRoot = new GameObject("CharmsVFX").transform;
            var beamGo = new GameObject("TelekinesisBeam");
            beamGo.transform.SetParent(vfxRoot);
            var telekinesisBeam = beamGo.AddComponent<LineRenderer>();
            telekinesisBeam.positionCount = 2;
            telekinesisBeam.startWidth = 0.03f;
            telekinesisBeam.endWidth = 0.012f;
            telekinesisBeam.useWorldSpace = true;
            telekinesisBeam.sharedMaterial = GetOrCreateParticleMaterial("Mat_GoldBeam.mat", new Color(1f, 0.85f, 0.3f, 0.92f));
            telekinesisBeam.startColor = new Color(1f, 0.88f, 0.32f, 1f);
            telekinesisBeam.endColor = new Color(1f, 0.62f, 0.12f, 0.7f);
            telekinesisBeam.enabled = false;

            // 9. Wire CharmsClassController
            var controllerGo = new GameObject("CharmsClassController");
            var sfxSource = controllerGo.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            var charmsCtrl = controllerGo.AddComponent<CharmsClassController>();

            var so = new SerializedObject(charmsCtrl);
            SetObjRef(so, "triggerBus", rig.TriggerBus);
            SetObjRef(so, "handDetector", rig.HandDetector);
            SetObjRef(so, "gazeRayOrigin", rig.HeadCamera);
            SetObjRef(so, "reportCard", rig.ReportCard);
            SetObjRef(so, "professorRig", professorRig);

            SerializedProperty studentsProp = RequireProperty(so, "studentRigs");
            studentsProp.arraySize = studentRigs.Length;
            for (int i = 0; i < studentRigs.Length; i++)
            {
                studentsProp.GetArrayElementAtIndex(i).objectReferenceValue = studentRigs[i];
            }

            SetObjRef(so, "demoFeatherTransform", demoFeather);

            // Wire 3 IconicRestoreItems
            SerializedProperty iconicProp = RequireProperty(so, "iconicItems");
            iconicProp.arraySize = 3;
            ConfigureIconicItemElement(iconicProp.GetArrayElementAtIndex(0), "飞书", bookItem, null, bookGhost, 1.35f, 0.75f);
            ConfigureIconicItemElement(iconicProp.GetArrayElementAtIndex(1), "课桌", deskItem, null, deskGhost, 1.15f, 0.75f);
            ConfigureIconicItemElement(iconicProp.GetArrayElementAtIndex(2), "教授巫师帽", hatItem, hatSnapTargetOnHead, hatGhost, 1.05f, 0.75f);

            // Wire 8 Ambient Floating Props
            SerializedProperty ambientProp = RequireProperty(so, "ambientFloatObjects");
            ambientProp.arraySize = ambientList.Count;
            for (int i = 0; i < ambientList.Count; i++)
            {
                ambientProp.GetArrayElementAtIndex(i).objectReferenceValue = ambientList[i];
            }

            SetObjRef(so, "telekinesisBeam", telekinesisBeam);
            SetObjRef(so, "sfxSource", sfxSource);
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, Scene1Path);
            if (registerBuildSettings) RegisterV3ScenesInBuildSettings();
            Debug.Log($"[TaoistV3SceneBuilder] Scene 1 生成完成：{Scene1Path}");
        }

        // =====================================================================
        // Scene 2: 黑魔法防御课 (Scene2_DefenseDuel)
        // =====================================================================

        private static void BuildScene2_DefenseDuelInternal(bool registerBuildSettings)
        {
            // Ensure required Duel prefabs exist first
            GameObject thunderBreakPrefab = EnsureThunderBreakVfxPrefab();
            GameObject skyThunderBoltPrefab = EnsureSkyThunderBoltPrefab();
            GameObject talismanPrefab = EnsureTalismanProjectilePrefab(thunderBreakPrefab);
            GameObject westernSpellPrefab = EnsureWesternSpellProjectilePrefab(thunderBreakPrefab);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Cool Dark-Blue Gothic Dueling Hall Atmosphere
            ApplyHdriSkybox(HdriDuskPath, "Sky_QwantaniDusk.mat", new Color(0.06f, 0.10f, 0.22f), 0.45f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.11f, 0.16f, 0.28f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.06f, 0.09f, 0.18f);
            RenderSettings.fogDensity = 0.022f;

            var lightingRoot = new GameObject("Lighting").transform;
            Light hallDirLight = CreateDirectionalLight("HallAmbientDirectionalLight", lightingRoot, new Vector3(48f, -30f, 0f), new Color(0.48f, 0.64f, 0.98f), 1.05f);
            Light thunderFlashLight = CreatePointLight("ThunderFlashLight", lightingRoot, new Vector3(0f, 4.2f, 4.5f), new Color(0.72f, 0.80f, 1.0f), 0f, 28f);

            // 2. Shared Gothic Hall Shell (Cool Dark-Blue Mode, no classroom desks) + Dueling Stage
            var envRoot = new GameObject("Environment_DuelingHall").transform;
            BuildGothicHallShell(envRoot, lightingRoot, warmCandleTheme: false, includeLectern: false);

            Material stageSlateMat = GetOrCreatePbrLitMaterial(
                "Mat_PBR_DarkSlateFloor_Stage.mat",
                TexSlateFloorDiff, TexSlateFloorNor, TexSlateFloorRough,
                texturedTint: new Color(0.56f, 0.62f, 0.78f),
                fallbackColor: new Color(0.14f, 0.16f, 0.22f),
                tiling: new Vector2(2.0f, 6.0f),
                bumpScale: 1.15f, metallic: 0.06f, smoothnessScale: 0.76f, fallbackSmoothness: 0.55f);
            Material woodMat = GetOrCreateLitMaterial("Mat_AntiqueWood.mat", new Color(0.30f, 0.19f, 0.11f), 0.05f, 0.32f);
            Material brassMat = GetOrCreateLitMaterial("Mat_AntiqueBrass.mat", new Color(0.78f, 0.58f, 0.24f), 0.85f, 0.65f);
            Material goldEmitMat = GetOrCreateLitMaterial("Mat_GoldEmissive.mat", new Color(1f, 0.80f, 0.22f), 0.85f, 0.75f, new Color(1f, 0.72f, 0.15f) * 2.4f);
            Material barrierMat = GetOrCreateTransparentEmissiveMaterial("Mat_ProfessorBarrier.mat", new Color(0.24f, 0.68f, 1f, 0.34f), new Color(0.25f, 0.70f, 1f) * 2.2f);
            Material talismanGuideMat = GetOrCreateTransparentEmissiveMaterial("Mat_TalismanGuide.mat", new Color(1f, 0.84f, 0.25f, 0.38f), new Color(1f, 0.76f, 0.18f) * 2.2f);
            Material baguaDiscMat = GetOrCreateTransparentEmissiveMaterial("Mat_BaguaShieldDisc.mat", new Color(1f, 0.80f, 0.20f, 0.30f), new Color(1f, 0.72f, 0.15f) * 2.0f);
            Material wandWoodMat = GetOrCreateLitMaterial("Mat_ProfessorWand.mat", new Color(0.24f, 0.13f, 0.08f), 0.15f, 0.45f);

            var stageRoot = new GameObject("DuelingStage").transform;
            stageRoot.SetParent(envRoot);
            CreateBox("StageMainPlatform", stageRoot, new Vector3(0f, 0.175f, 3.6f), new Vector3(3.4f, 0.35f, 11.2f), stageSlateMat);
            CreateBox("StageTrim_Left", stageRoot, new Vector3(-1.72f, 0.36f, 3.6f), new Vector3(0.08f, 0.06f, 11.2f), brassMat);
            CreateBox("StageTrim_Right", stageRoot, new Vector3(1.72f, 0.36f, 3.6f), new Vector3(0.08f, 0.06f, 11.2f), brassMat);
            CreateBox("StageCenterLine", stageRoot, new Vector3(0f, 0.355f, 3.6f), new Vector3(0.06f, 0.01f, 9.6f), goldEmitMat, withCollider: false);

            // Realistic Gothic Dueling Hall Sideline Furnishings (safely outside central dueling stage)
            var duelDecorRoot = new GameObject("DuelingHall_RealisticProps").transform;
            duelDecorRoot.SetParent(envRoot);

            InstantiateGltfOrFallback("DuelCabinet_L", GltfGothicCabinet01, duelDecorRoot,
                new Vector3(-5.55f, 0f, 3.6f), Quaternion.Euler(0f, 90f, 0f), Vector3.one,
                p => CreateBox("FallbackCabinet", p, new Vector3(0f, 1.18f, 0f), new Vector3(1.68f, 2.36f, 0.90f), woodMat));
            InstantiateGltfOrFallback("DuelCabinet_R", GltfGothicCabinet01, duelDecorRoot,
                new Vector3(5.55f, 0f, 3.6f), Quaternion.Euler(0f, -90f, 0f), Vector3.one,
                p => CreateBox("FallbackCabinet", p, new Vector3(0f, 1.18f, 0f), new Vector3(1.68f, 2.36f, 0.90f), woodMat));

            float[] duelShelfZ = { 0.2f, 7.2f };
            for (int i = 0; i < duelShelfZ.Length; i++)
            {
                float z = duelShelfZ[i];
                InstantiateGltfOrFallback($"DuelBookshelf_L{i + 1}", GltfBookshelfWorn, duelDecorRoot,
                    new Vector3(-5.80f, 0f, z), Quaternion.Euler(0f, 90f, 0f), Vector3.one,
                    p => CreateBox("FallbackShelf", p, new Vector3(0f, 1.03f, 0f), new Vector3(1.36f, 2.06f, 0.56f), woodMat));
                InstantiateGltfOrFallback($"DuelBookshelf_R{i + 1}", GltfBookshelfWorn, duelDecorRoot,
                    new Vector3(5.80f, 0f, z), Quaternion.Euler(0f, -90f, 0f), Vector3.one,
                    p => CreateBox("FallbackShelf", p, new Vector3(0f, 1.03f, 0f), new Vector3(1.36f, 2.06f, 0.56f), woodMat));
            }

            // Flanking Console Tables with Candleholders, Goblets, Mantel Clock & Tomes
            InstantiateGltfOrFallback("DuelConsole_L", GltfClassicConsole01, duelDecorRoot,
                new Vector3(-5.25f, 0f, 9.8f), Quaternion.Euler(0f, 90f, 0f), Vector3.one,
                p => CreateBox("FallbackConsole", p, new Vector3(0f, 0.46f, 0f), new Vector3(1.52f, 0.92f, 0.56f), woodMat));
            InstantiateGltfOrFallback("DuelConsole_L_Candles", GltfCandleholders, duelDecorRoot,
                new Vector3(-5.25f, 0.95f, 9.35f), Quaternion.identity, Vector3.one,
                p => CreateCylinder("FallbackCandle", p, new Vector3(0f, 0.14f, 0f), new Vector3(0.08f, 0.14f, 0.08f), brassMat, withCollider: false));
            InstantiateGltfOrFallback("DuelConsole_L_Clock", GltfMantelClock01, duelDecorRoot,
                new Vector3(-5.25f, 0.95f, 9.85f), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 1.3f,
                p => CreateBox("FallbackClock", p, new Vector3(0f, 0.11f, 0f), new Vector3(0.36f, 0.22f, 0.14f), woodMat, withCollider: false));

            InstantiateGltfOrFallback("DuelConsole_R", GltfClassicConsole01, duelDecorRoot,
                new Vector3(5.25f, 0f, 9.8f), Quaternion.Euler(0f, -90f, 0f), Vector3.one,
                p => CreateBox("FallbackConsole", p, new Vector3(0f, 0.46f, 0f), new Vector3(1.52f, 0.92f, 0.56f), woodMat));
            InstantiateGltfOrFallback("DuelConsole_R_Goblets", GltfGoblets, duelDecorRoot,
                new Vector3(5.25f, 0.95f, 9.35f), Quaternion.identity, Vector3.one,
                p => CreateCylinder("FallbackGoblet", p, new Vector3(0f, 0.11f, 0f), new Vector3(0.09f, 0.11f, 0.09f), brassMat, withCollider: false));
            InstantiateGltfOrFallback("DuelConsole_R_Books", GltfBookEncyclopedia01, duelDecorRoot,
                new Vector3(5.25f, 0.95f, 10.05f), Quaternion.Euler(0f, -90f, 0f), Vector3.one * 0.85f,
                p => CreateBox("FallbackBooks", p, new Vector3(0.22f, 0.11f, 0f), new Vector3(0.45f, 0.22f, 0.16f), woodMat, withCollider: false));

            // Twin Gothic Stone Statues framing the far end of the Dueling Stage
            InstantiateGltfOrFallback("DuelSentinelStatue_L", GltfGothicStatue, duelDecorRoot,
                new Vector3(-2.95f, 0f, 9.65f), Quaternion.Euler(0f, 162f, 0f), Vector3.one * 0.92f,
                p => CreateCylinder("FallbackStatue", p, new Vector3(0f, 0.85f, 0f), new Vector3(0.60f, 0.85f, 0.60f), stageSlateMat, withCollider: false));
            InstantiateGltfOrFallback("DuelSentinelStatue_R", GltfGothicStatue, duelDecorRoot,
                new Vector3(2.95f, 0f, 9.65f), Quaternion.Euler(0f, -162f, 0f), Vector3.one * 0.92f,
                p => CreateCylinder("FallbackStatue", p, new Vector3(0f, 0.85f, 0f), new Vector3(0.60f, 0.85f, 0.60f), stageSlateMat, withCollider: false));

            // Spectator Chairs & Wooden Crates along the hall sidelines
            float[] specZ = { 1.6f, 5.4f };
            for (int i = 0; i < specZ.Length; i++)
            {
                InstantiateGltfOrFallback($"SpectatorChair_L{i + 1}", GltfGreenChair01, duelDecorRoot,
                    new Vector3(-4.05f, 0f, specZ[i]), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 0.95f,
                    p => CreateBox("FallbackChair", p, new Vector3(0f, 0.45f, 0f), new Vector3(0.60f, 0.90f, 0.60f), woodMat));
                InstantiateGltfOrFallback($"SpectatorChair_R{i + 1}", GltfGreenChair01, duelDecorRoot,
                    new Vector3(4.05f, 0f, specZ[i]), Quaternion.Euler(0f, -90f, 0f), Vector3.one * 0.95f,
                    p => CreateBox("FallbackChair", p, new Vector3(0f, 0.45f, 0f), new Vector3(0.60f, 0.90f, 0.60f), woodMat));
            }
            InstantiateGltfOrFallback("DuelCrate_L", GltfWoodenCrate01, duelDecorRoot,
                new Vector3(-4.85f, 0f, -3.2f), Quaternion.Euler(0f, 15f, 0f), Vector3.one,
                p => CreateBox("FallbackCrate", p, new Vector3(0f, 0.18f, 0f), new Vector3(0.80f, 0.35f, 0.40f), woodMat));
            InstantiateGltfOrFallback("DuelCrate_R", GltfWoodenCrate01, duelDecorRoot,
                new Vector3(4.85f, 0f, -3.2f), Quaternion.Euler(0f, -18f, 0f), Vector3.one,
                p => CreateBox("FallbackCrate", p, new Vector3(0f, 0.18f, 0f), new Vector3(0.80f, 0.35f, 0.40f), woodMat));

            // 3. Core XR Rig standing on the near end of the Dueling Stage
            RigContext rig = CreateCoreXrRig(null, new Vector3(0f, 0.35f, 0f), "Scene2_DefenseDuel");

            // 4. Characters: Blond Classmate Rival + Defense Professor
            var npcsRoot = new GameObject("NPCs_DefenseDuel").transform;

            NpcDirectorRig classmateRig = CreateWhiteboxStudent(
                "Classmate_Duelist", npcsRoot, new Vector3(-0.75f, 0.35f, 4.9f), Quaternion.Euler(0f, 172f, 0f),
                rig.HeadCamera, new Color(0.12f, 0.56f, 0.30f), out Transform classmateWandTip, blondHair: true);

            NpcDirectorRig professorRig = CreateWhiteboxProfessor(
                "Professor_Defense", npcsRoot, new Vector3(0.45f, 0.35f, 3.55f), Quaternion.Euler(0f, 188f, 0f),
                rig.HeadCamera, new Color(0.12f, 0.13f, 0.19f), includeAttachedHat: true,
                out _, out Transform professorRightHandAnchor);

            // Professor Barrier Shield (initially inactive; activated in Round 2)
            var professorBarrierShield = new GameObject("ProfessorBarrierShield");
            professorBarrierShield.transform.SetParent(professorRig.transform);
            professorBarrierShield.transform.localPosition = new Vector3(0f, 1.15f, 0.85f);
            CreateSphere("BarrierDome", professorBarrierShield.transform, Vector3.zero, new Vector3(1.55f, 1.95f, 0.42f), barrierMat, withCollider: false);
            professorBarrierShield.SetActive(false);

            // Professor Hand Receive Target (generous return zone at front of professor)
            var professorHandReceiveTarget = new GameObject("ProfessorHandReceiveTarget").transform;
            professorHandReceiveTarget.SetParent(npcsRoot);
            professorHandReceiveTarget.position = professorRightHandAnchor != null
                ? professorRightHandAnchor.position + new Vector3(-0.15f, 0f, -0.55f)
                : new Vector3(0.25f, 1.45f, 2.55f);
            CreateSphere("HandReceiveHintGlow", professorHandReceiveTarget, Vector3.zero, Vector3.one * 0.12f, barrierMat, withCollider: false);

            // Dropped Professor Wand + Landing Spot
            var wandDropLandingSpot = new GameObject("WandDropLandingSpot").transform;
            wandDropLandingSpot.SetParent(envRoot);
            wandDropLandingSpot.position = new Vector3(0f, 0.88f, 1.05f);

            var droppedWand = new GameObject("DroppedProfessorWand").transform;
            droppedWand.SetParent(envRoot);
            droppedWand.position = wandDropLandingSpot.position;
            if (!TryAttachNormalizedGlbProp(
                    GlbProfessorWand, droppedWand, "ProfessorWand_AIModel",
                    targetMaxSize: 0.38f, desiredLongestAxis: Vector3.forward,
                    localOffset: Vector3.zero, extraEulerOffset: Vector3.zero))
            {
                CreateCylinder("WandShaft", droppedWand, Vector3.zero, new Vector3(0.025f, 0.22f, 0.025f), wandWoodMat);
                CreateSphere("WandCrystalTip", droppedWand, new Vector3(0f, 0.23f, 0f), Vector3.one * 0.048f, goldEmitMat, withCollider: false);
                droppedWand.rotation = Quaternion.Euler(0f, 0f, 90f);
            }
            droppedWand.gameObject.SetActive(false);

            // 5. Rotating Golden 3D Bagua Defense Shield + Burst VFX
            var duelVfxRoot = new GameObject("DuelVFX").transform;
            GameObject baguaShieldVisual = CreateBagua3DShieldVisual("BaguaShieldVisual", duelVfxRoot, baguaDiscMat, goldEmitMat);
            baguaShieldVisual.SetActive(false);

            ParticleSystem baguaReflectBurstVfx = CreateBurstParticleSystem(
                "BaguaReflectBurstVfx", baguaShieldVisual.transform, Vector3.zero,
                new Color(1f, 0.82f, 0.24f, 1f), burstCount: 75, startSpeed: 5.5f, startSize: 0.14f, lifetime: 0.9f, radius: 0.45f);

            // 6. Air Talisman Drawer Visuals (Brush Trail + Translucent Talisman Guide Overlay)
            var brushTrailGo = new GameObject("TalismanBrushTrail");
            brushTrailGo.transform.SetParent(duelVfxRoot);
            var brushTrail = brushTrailGo.AddComponent<TrailRenderer>();
            brushTrail.time = 0.7f;
            brushTrail.startWidth = 0.045f;
            brushTrail.endWidth = 0.005f;
            brushTrail.minVertexDistance = 0.015f;
            brushTrail.emitting = false;
            brushTrail.sharedMaterial = GetOrCreateParticleMaterial("Mat_TalismanTrail.mat", new Color(1f, 0.84f, 0.22f, 0.95f));
            brushTrail.startColor = new Color(1f, 0.92f, 0.35f, 1f);
            brushTrail.endColor = new Color(1f, 0.55f, 0.08f, 0f);

            var talismanGuideOverlay = new GameObject("TalismanGuideOverlay");
            talismanGuideOverlay.transform.SetParent(duelVfxRoot);
            talismanGuideOverlay.transform.position = new Vector3(0f, 1.75f, 1.25f);
            CreateBox("GuideCardOutline", talismanGuideOverlay.transform, Vector3.zero, new Vector3(0.32f, 0.56f, 0.012f), talismanGuideMat, withCollider: false);
            CreateBox("GuideStroke_1", talismanGuideOverlay.transform, new Vector3(0f, 0.14f, -0.01f), new Vector3(0.18f, 0.025f, 0.01f), goldEmitMat, withCollider: false);
            var strokeDiag = CreateBox("GuideStroke_2", talismanGuideOverlay.transform, new Vector3(0f, 0f, -0.01f), new Vector3(0.025f, 0.24f, 0.01f), goldEmitMat, withCollider: false);
            strokeDiag.transform.localRotation = Quaternion.Euler(0f, 0f, 28f);
            CreateBox("GuideStroke_3", talismanGuideOverlay.transform, new Vector3(0f, -0.14f, -0.01f), new Vector3(0.18f, 0.025f, 0.01f), goldEmitMat, withCollider: false);
            talismanGuideOverlay.SetActive(false);

            // 7. SkyThunderStrike Visuals (Bagua Reticle Decal + Hand Lightning Charge VFX)
            GameObject baguaReticleDecal = CreateBaguaGroundReticle("BaguaReticleDecal", duelVfxRoot, baguaDiscMat, goldEmitMat, radius: 1.05f);
            baguaReticleDecal.transform.position = classmateRig.transform.position + Vector3.up * 0.03f;
            baguaReticleDecal.SetActive(false);

            ParticleSystem handChargeLightningVfx = CreateLoopingParticleSystem(
                "HandChargeLightningVfx", duelVfxRoot, new Vector3(0f, 1.75f, 0.5f),
                new Color(0.68f, 0.76f, 1f, 0.95f), rateOverTime: 40f, startSpeed: 1.1f, startSize: 0.08f, lifetime: 0.35f, radius: 0.14f);

            // 8. Wire Level 2 Controllers
            var controllersRoot = new GameObject("DefenseDuelSystems");
            var sharedSfx = controllersRoot.AddComponent<AudioSource>();
            sharedSfx.playOnAwake = false;

            var talismanDrawer = controllersRoot.AddComponent<AirTalismanDrawer>();
            var soDrawer = new SerializedObject(talismanDrawer);
            SetObjRef(soDrawer, "triggerBus", rig.TriggerBus);
            SetObjRef(soDrawer, "handDetector", rig.HandDetector);
            SetObjRef(soDrawer, "headCamera", rig.HeadCamera);
            SetObjRef(soDrawer, "brushTrail", brushTrail);
            SetObjRef(soDrawer, "talismanGuideOverlay", talismanGuideOverlay);
            SetObjRef(soDrawer, "talismanProjectilePrefab", talismanPrefab);
            SetBool(soDrawer, "allowPinchReleaseLaunch", true);
            SetObjRef(soDrawer, "sfxSource", sharedSfx);
            soDrawer.ApplyModifiedPropertiesWithoutUndo();

            var enemyCaster = controllersRoot.AddComponent<EnemyDuelCaster>();
            var soCaster = new SerializedObject(enemyCaster);
            SetObjRef(soCaster, "triggerBus", rig.TriggerBus);
            SetObjRef(soCaster, "enemyNpcRig", classmateRig);
            SetObjRef(soCaster, "wandTipPoint", classmateWandTip);
            SetObjRef(soCaster, "playerHeadTarget", rig.HeadCamera);
            SetObjRef(soCaster, "westernSpellPrefab", westernSpellPrefab);
            SetFloat(soCaster, "projectileSpeed", 3.2f);
            SetBool(soCaster, "enableAutoCast", false);
            soCaster.ApplyModifiedPropertiesWithoutUndo();

            var thunderStrike = controllersRoot.AddComponent<SkyThunderStrike>();
            var soThunder = new SerializedObject(thunderStrike);
            SetObjRef(soThunder, "triggerBus", rig.TriggerBus);
            SetObjRef(soThunder, "handDetector", rig.HandDetector);
            SetObjRef(soThunder, "gazeRayOrigin", rig.HeadCamera);
            SetObjRef(soThunder, "spectatorCamera", rig.SpectatorCamera);
            SetObjRef(soThunder, "enemyTargetRoot", classmateRig.transform);
            SetObjRef(soThunder, "enemyNpcRig", classmateRig);
            SetObjRef(soThunder, "baguaReticleDecal", baguaReticleDecal.transform);
            SetObjRef(soThunder, "handChargeLightningVfx", handChargeLightningVfx);
            SetObjRef(soThunder, "skyThunderBoltPrefab", skyThunderBoltPrefab);
            SetObjRef(soThunder, "hallAmbientDirectionalLight", hallDirLight);
            SetObjRef(soThunder, "thunderFlashLight", thunderFlashLight);
            SetObjRef(soThunder, "sfxSource", sharedSfx);
            soThunder.ApplyModifiedPropertiesWithoutUndo();

            var duelCtrl = controllersRoot.AddComponent<DefenseDuelController>();
            var soDuel = new SerializedObject(duelCtrl);
            SetObjRef(soDuel, "triggerBus", rig.TriggerBus);
            SetObjRef(soDuel, "handDetector", rig.HandDetector);
            SetObjRef(soDuel, "headCamera", rig.HeadCamera);
            SetObjRef(soDuel, "spectatorCamera", rig.SpectatorCamera);
            SetObjRef(soDuel, "reportCard", rig.ReportCard);
            SetObjRef(soDuel, "classmateRig", classmateRig);
            SetObjRef(soDuel, "baguaShieldVisual", baguaShieldVisual);
            SetObjRef(soDuel, "baguaReflectBurstVfx", baguaReflectBurstVfx);
            SetObjRef(soDuel, "talismanDrawer", talismanDrawer);
            SetObjRef(soDuel, "professorRig", professorRig);
            SetObjRef(soDuel, "professorBarrierShield", professorBarrierShield);
            SetObjRef(soDuel, "thunderBreakVfxPrefab", thunderBreakPrefab);
            SetObjRef(soDuel, "droppedWandTransform", droppedWand);
            SetObjRef(soDuel, "wandDropLandingSpot", wandDropLandingSpot);
            SetObjRef(soDuel, "professorHandReceiveTarget", professorHandReceiveTarget);
            SetObjRef(soDuel, "sfxSource", sharedSfx);

            // 9. D 段 180° PICO Story 影游融合接入（若 4 条定稿视频就位则自动启用并校准球面 3D 锚点）
            VideoClip d01Clip = AssetDatabase.LoadAssetAtPath<VideoClip>(DuelVidD01);
            VideoClip d02Clip = AssetDatabase.LoadAssetAtPath<VideoClip>(DuelVidD02);
            VideoClip d03Clip = AssetDatabase.LoadAssetAtPath<VideoClip>(DuelVidD03);
            VideoClip d04Clip = AssetDatabase.LoadAssetAtPath<VideoClip>(DuelVidD04);
            Texture2D d01Tail = AssetDatabase.LoadAssetAtPath<Texture2D>(DuelTailD01);
            Texture2D d02Tail = AssetDatabase.LoadAssetAtPath<Texture2D>(DuelTailD02);
            Texture2D d03Tail = AssetDatabase.LoadAssetAtPath<Texture2D>(DuelTailD03);
            Texture2D d04Tail = AssetDatabase.LoadAssetAtPath<Texture2D>(DuelTailD04);

            bool hasStoryAssets = d01Clip != null && d02Clip != null && d03Clip != null && d04Clip != null;
            if (hasStoryAssets)
            {
                // 精准对齐 D01/D02/D03 1440x1440 VR180 球面像素测算坐标（玩家眼位世界坐标 0, 1.95, 0）
                Vector3 eyeWorld = new Vector3(0f, 1.95f, 0f);
                classmateRig.transform.position = new Vector3(-1.86f, 0.35f, 3.31f);
                if (classmateWandTip != null)
                {
                    classmateWandTip.position = new Vector3(-1.86f, 2.05f, 3.31f);
                }

                // D02 教授身前亮青蓝 3D 护盾对准右侧教授胸前并正朝玩家眼位
                professorRig.transform.position = new Vector3(2.36f, 0.35f, 1.50f);
                professorBarrierShield.transform.SetParent(duelVfxRoot, true);
                professorBarrierShield.transform.position = new Vector3(2.36f, 1.86f, 1.50f);
                professorBarrierShield.transform.rotation = Quaternion.LookRotation((eyeWorld - professorBarrierShield.transform.position).normalized, Vector3.up);
                SetObjRef(soThunder, "enemyTargetRoot", professorBarrierShield.transform);
                soThunder.ApplyModifiedPropertiesWithoutUndo();

                // D03 红绒布长台中央掉落木棒（沿 180° 视线射线上 0.95m 可伸手裸手抓取位置）
                wandDropLandingSpot.position = new Vector3(0.13f, 1.46f, 0.81f);
                wandDropLandingSpot.rotation = Quaternion.Euler(0f, 9f, 90f);
                droppedWand.position = wandDropLandingSpot.position;
                droppedWand.rotation = wandDropLandingSpot.rotation;

                // D03 教授右手侧递还接收区（沿教授右手视线 1.15m 舒适伸手范围）
                professorHandReceiveTarget.position = new Vector3(0.84f, 1.60f, 0.70f);
                professorHandReceiveTarget.gameObject.SetActive(false);

                SetBool(soDuel, "storyDrivenMode", true);
                SetFloat(soDuel, "wandGrabRadius", 0.30f);
                SetFloat(soDuel, "wandReturnRadius", 0.48f);

                var storyDirector = controllersRoot.AddComponent<DefenseDuelStoryDirector>();
                var soStory = new SerializedObject(storyDirector);
                SetObjRef(soStory, "triggerBus", rig.TriggerBus);
                SetObjRef(soStory, "headCamera", rig.HeadCamera);
                SetObjRef(soStory, "duelController", duelCtrl);
                SetObjRef(soStory, "enemyCaster", enemyCaster);
                SetObjRef(soStory, "reportCard", rig.ReportCard);
                SetObjRef(soStory, "clipD01Intro", d01Clip);
                SetObjRef(soStory, "clipD02ReflectStepUp", d02Clip);
                SetObjRef(soStory, "clipD03DropWand", d03Clip);
                SetObjRef(soStory, "clipD04Applause", d04Clip);
                SetObjRef(soStory, "tailD01", d01Tail);
                SetObjRef(soStory, "tailD02", d02Tail);
                SetObjRef(soStory, "tailD03", d03Tail);
                SetObjRef(soStory, "tailD04", d04Tail);
                SetBool(soStory, "hideLegacyGeometryOnStart", true);

                SerializedProperty legacyProp = RequireProperty(soStory, "legacyGeometryRoots");
                legacyProp.arraySize = 2;
                legacyProp.GetArrayElementAtIndex(0).objectReferenceValue = envRoot.gameObject;
                legacyProp.GetArrayElementAtIndex(1).objectReferenceValue = npcsRoot.gameObject;
                soStory.ApplyModifiedPropertiesWithoutUndo();

                Debug.Log("[TaoistV3SceneBuilder] Scene 2 已自动接入 D01–D04 180° 双缓冲影游融合导演与球面 3D 坐标对齐！");
            }

            soDuel.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, Scene2Path);
            if (registerBuildSettings) RegisterV3ScenesInBuildSettings();
            Debug.Log($"[TaoistV3SceneBuilder] Scene 2 生成完成：{Scene2Path}");
        }

        private static void VerifyScene2StoryIntegration()
        {
            Scene opened = EditorSceneManager.OpenScene(Scene2Path, OpenSceneMode.Single);
            if (!opened.IsValid()) throw new Exception("[VerifyScene2] 无法打开 Scene2_DefenseDuel.unity");

            var director = UnityEngine.Object.FindAnyObjectByType<DefenseDuelStoryDirector>();
            var duelCtrl = UnityEngine.Object.FindAnyObjectByType<DefenseDuelController>();
            var caster = UnityEngine.Object.FindAnyObjectByType<EnemyDuelCaster>();
            var drawer = UnityEngine.Object.FindAnyObjectByType<AirTalismanDrawer>();
            var reportCard = UnityEngine.Object.FindAnyObjectByType<SGradeReportCard>();

            if (director == null) throw new Exception("[VerifyScene2] 缺少 DefenseDuelStoryDirector 组件！");
            if (duelCtrl == null) throw new Exception("[VerifyScene2] 缺少 DefenseDuelController 组件！");
            if (caster == null) throw new Exception("[VerifyScene2] 缺少 EnemyDuelCaster 组件！");
            if (drawer == null) throw new Exception("[VerifyScene2] 缺少 AirTalismanDrawer 组件！");
            if (reportCard == null) throw new Exception("[VerifyScene2] 缺少 SGradeReportCard 组件！");

            var soStory = new SerializedObject(director);
            string[] reqStoryProps = {
                "triggerBus", "headCamera", "duelController", "enemyCaster", "reportCard",
                "clipD01Intro", "clipD02ReflectStepUp", "clipD03DropWand", "clipD04Applause",
                "tailD01", "tailD02", "tailD03", "tailD04"
            };
            foreach (string propName in reqStoryProps)
            {
                var p = soStory.FindProperty(propName);
                if (p == null || p.objectReferenceValue == null)
                    throw new Exception($"[VerifyScene2] DefenseDuelStoryDirector.{propName} 引用为空！");
            }

            var soDuel = new SerializedObject(duelCtrl);
            if (!soDuel.FindProperty("storyDrivenMode").boolValue)
                throw new Exception("[VerifyScene2] DefenseDuelController.storyDrivenMode 未开启！");

            var soCard = new SerializedObject(reportCard);
            var hdRendererProp = soCard.FindProperty("hdCardRenderer");
            var hdTexProp = soCard.FindProperty("hdCardTextures");
            if (hdRendererProp == null || hdRendererProp.objectReferenceValue == null)
                throw new Exception("[VerifyScene2] SGradeReportCard.hdCardRenderer 为空！");
            if (hdTexProp == null || hdTexProp.arraySize < 4 || hdTexProp.GetArrayElementAtIndex(2).objectReferenceValue == null)
                throw new Exception("[VerifyScene2] SGradeReportCard.hdCardTextures 缺少黑魔法防御课成绩单贴图！");

            // 验证 180° 内翻半球 Mesh 几何与法线朝向
            Mesh dome = DefenseDuelStoryDirector.CreateInwardHemisphereMesh(18f, 32, 24, isFront: true);
            if (dome.vertexCount != 33 * 25 || dome.triangles.Length != 32 * 24 * 6)
                throw new Exception("[VerifyScene2] VR180 半球网格拓扑数量异常！");
            Vector3 centerVert = dome.vertices[12 * 33 + 16]; // u=0.5, v=0.5 应精确对准 +Z
            if (Vector3.Distance(centerVert.normalized, Vector3.forward) > 0.001f)
                throw new Exception($"[VerifyScene2] VR180 半球中心未对准 +Z，实际={centerVert.normalized}");
            Vector3 centerNorm = dome.normals[12 * 33 + 16];
            if (Vector3.Dot(centerNorm, Vector3.back) < 0.99f)
                throw new Exception($"[VerifyScene2] VR180 半球法线未朝内，实际={centerNorm}");
            UnityEngine.Object.DestroyImmediate(dome);

            // 校验两个投射物 Prefab 的 SpellProjectile 脚本引用非空（防止 Missing Script）
            var westernPf = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabWesternSpellPath);
            var talismanPf = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabTalismanPath);
            if (westernPf == null || westernPf.GetComponent<SpellProjectile>() == null)
                throw new Exception("[VerifyScene2] WesternSpellProjectile.prefab 缺少有效 SpellProjectile 组件！");
            if (talismanPf == null || talismanPf.GetComponent<SpellProjectile>() == null)
                throw new Exception("[VerifyScene2] TalismanProjectile.prefab 缺少有效 SpellProjectile 组件！");

            Debug.Log("[VerifyScene2] ALL CHECKS PASSED: D01-D04 VideoClips, 4 TailFrames, HD ReportCards, Prefab SpellProjectiles, VR180 Dome Geometry & Normals, and Controller Wiring 100% Verified!");
        }

        // =====================================================================
        // Scene 3: 室外飞行课 (Scene3_FlyingClass)
        // =====================================================================

        private static void BuildScene3_FlyingClassInternal(bool registerBuildSettings)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Sunset Skybox (belfast_sunset_puresky_4k.hdr) & Golden Hour Lighting
            ApplyHdriSkybox(HdriSunsetPath, "Sky_BelfastSunset.mat", new Color(0.58f, 0.34f, 0.24f), 1.15f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.30f, 0.24f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.76f, 0.49f, 0.38f);
            RenderSettings.fogDensity = 0.0042f;

            var lightingRoot = new GameObject("Lighting").transform;
            CreateDirectionalLight("SunsetKeyLight", lightingRoot, new Vector3(18f, -42f, 0f), new Color(1.0f, 0.78f, 0.56f), 1.85f);

            // 2. FlyingSwordSplineRig Root (XR Rig MUST be parented under this so the whole rig rides the spline!)
            var flightRigGo = new GameObject("FlyingSwordSplineRig");
            flightRigGo.transform.position = Vector3.zero;
            var flightAudioSource = flightRigGo.AddComponent<AudioSource>();
            flightAudioSource.playOnAwake = false;
            var flightCtrl = flightRigGo.AddComponent<FlyingSwordSplineRig>();

            RigContext rig = CreateCoreXrRig(flightRigGo.transform, Vector3.zero, "Scene3_FlyingClass");

            // 3. Flying Sword Visual at Player Feet + Sword Qi Trail + Speed Lines VFX
            Material ironBladeMat = GetOrCreateLitMaterial("Mat_XuanIronBlade.mat", new Color(0.18f, 0.22f, 0.28f), 0.90f, 0.80f);
            Material jadeQiMat = GetOrCreateLitMaterial("Mat_SwordQiCyan.mat", new Color(0.24f, 0.94f, 0.88f), 0.4f, 0.8f, new Color(0.20f, 0.90f, 0.85f) * 2.5f);
            Material brassMat = GetOrCreateLitMaterial("Mat_AntiqueBrass.mat", new Color(0.78f, 0.58f, 0.24f), 0.85f, 0.65f);
            Material formationMat = GetOrCreateTransparentEmissiveMaterial("Mat_SwordFormationCircle.mat", new Color(0.22f, 0.92f, 0.88f, 0.35f), new Color(0.20f, 0.92f, 0.88f) * 2.4f);

            var flyingSwordVisual = new GameObject("FlyingSwordVisual").transform;
            flyingSwordVisual.SetParent(flightRigGo.transform);
            flyingSwordVisual.localPosition = new Vector3(0f, 0.14f, 0.25f);
            if (!TryAttachNormalizedGlbProp(
                    GlbFlyingSword, flyingSwordVisual, "FlyingSword_AIModel",
                    targetMaxSize: 1.65f, desiredLongestAxis: Vector3.forward,
                    localOffset: Vector3.zero, extraEulerOffset: Vector3.zero,
                    alignBottomToOffset: false, flattenSecondaryAxisToX: true))
            {
                BuildXuanIronSwordGeometry(flyingSwordVisual, ironBladeMat, jadeQiMat, brassMat);
            }
            flyingSwordVisual.gameObject.SetActive(false);

            ParticleSystem swordTrailVfx = CreateLoopingParticleSystem(
                "SwordTrailVfx", flyingSwordVisual, new Vector3(0f, 0f, -0.78f),
                new Color(0.25f, 0.95f, 0.90f, 0.85f), rateOverTime: 55f, startSpeed: 2.2f, startSize: 0.16f, lifetime: 0.75f, radius: 0.14f);

            ParticleSystem speedLinesVfx = CreateLoopingParticleSystem(
                "SpeedLinesVfx", flightRigGo.transform, new Vector3(0f, 1.55f, 5.5f),
                new Color(0.65f, 0.98f, 1f, 0.75f), rateOverTime: 90f, startSpeed: 18f, startSize: 0.08f, lifetime: 0.45f, radius: 2.4f);
            speedLinesVfx.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            // 4. Outdoor Courtyard + Procedural Gothic Castle Towers + Archways + Clouds
            var envRoot = new GameObject("Environment_CastleFlightCourse").transform;
            BuildOutdoorCastleFlightEnvironment(envRoot);

            // 5. Ground Sword Formation Circle (step 1 step forward to take off safely)
            GameObject groundSwordFormationCircle = CreateBaguaGroundReticle("GroundSwordFormationCircle", envRoot, formationMat, jadeQiMat, radius: 0.62f);
            groundSwordFormationCircle.transform.position = new Vector3(0f, 0.04f, 0.95f);
            groundSwordFormationCircle.SetActive(false);

            // 6. Smooth 40s Aerial Player Flight Spline + Parallel Broom Rival Spline
            var splinesRoot = new GameObject("FlightSplines").transform;
            Vector3[] playerWaypoints =
            {
                new Vector3(0f, 0.2f, 1.5f),
                new Vector3(0f, 7.5f, 24f),
                new Vector3(11f, 15.5f, 56f),
                new Vector3(-10f, 21.5f, 94f),
                new Vector3(14f, 17.0f, 134f),
                new Vector3(-7f, 24.5f, 174f),
                new Vector3(4f, 20.5f, 212f),
                new Vector3(0f, 18.5f, 246f)
            };
            SplineContainer playerFlightSpline = CreateSmoothSpline("PlayerFlightSpline", splinesRoot, playerWaypoints);

            Vector3[] rivalWaypoints = new Vector3[playerWaypoints.Length];
            for (int i = 0; i < playerWaypoints.Length; i++)
            {
                float sideOffset = (i % 2 == 0) ? -4.2f : -3.4f;
                rivalWaypoints[i] = playerWaypoints[i] + new Vector3(sideOffset, 1.2f, 0f);
            }
            SplineContainer broomRivalSpline = CreateSmoothSpline("BroomRivalSpline", splinesRoot, rivalWaypoints);

            // 7. Golden Winged Orb (Golden Snitch) + Caught Burst VFX
            Material snitchGoldMat = GetOrCreateLitMaterial("Mat_GoldenSnitchOrb.mat", new Color(1f, 0.82f, 0.18f), 0.95f, 0.92f, new Color(1f, 0.74f, 0.12f) * 1.4f);
            Material snitchWingMat = GetOrCreateTransparentEmissiveMaterial("Mat_GoldenSnitchWings.mat", new Color(1f, 0.96f, 0.78f, 0.62f), new Color(1f, 0.92f, 0.65f) * 1.6f);

            var goldenSnitch = new GameObject("GoldenWingedOrb").transform;
            goldenSnitch.position = playerWaypoints[1] + new Vector3(0f, 1.2f, 3f);
            if (!TryAttachNormalizedGlbProp(
                    GlbGoldenOrb, goldenSnitch, "GoldenOrb_AIModel",
                    targetMaxSize: 0.24f, desiredLongestAxis: Vector3.zero,
                    localOffset: Vector3.zero, extraEulerOffset: Vector3.zero))
            {
                CreateSphere("OrbBody", goldenSnitch, Vector3.zero, Vector3.one * 0.15f, snitchGoldMat, withCollider: false);
                var wingL = CreateBox("Wing_Left", goldenSnitch, new Vector3(-0.14f, 0.04f, -0.02f), new Vector3(0.24f, 0.015f, 0.09f), snitchWingMat, withCollider: false);
                wingL.transform.localRotation = Quaternion.Euler(0f, 14f, 22f);
                var wingR = CreateBox("Wing_Right", goldenSnitch, new Vector3(0.14f, 0.04f, -0.02f), new Vector3(0.24f, 0.015f, 0.09f), snitchWingMat, withCollider: false);
                wingR.transform.localRotation = Quaternion.Euler(0f, -14f, -22f);
            }
            CreatePointLight("GoldenOrbGlowLight", goldenSnitch, Vector3.zero, new Color(1f, 0.84f, 0.28f), 3.6f, 3.0f);

            ParticleSystem snitchCaughtBurstVfx = CreateBurstParticleSystem(
                "SnitchCaughtBurstVfx", envRoot, goldenSnitch.position,
                new Color(1f, 0.86f, 0.24f, 1f), burstCount: 95, startSpeed: 5.0f, startSize: 0.14f, lifetime: 1.1f, radius: 0.25f);

            // 8. Broom Rival Student + Flight Professor
            var npcsRoot = new GameObject("NPCs_FlyingClass").transform;

            NpcDirectorRig broomRivalRig = CreateWhiteboxBroomRival(
                "BroomRival_Student", npcsRoot, rivalWaypoints[0] + new Vector3(0f, 1.5f, 6f), Quaternion.identity, rig.HeadCamera);

            NpcDirectorRig flightProfessorRig = CreateWhiteboxProfessor(
                "Flight_Professor", npcsRoot, new Vector3(-2.6f, 0f, 4.2f), Quaternion.Euler(0f, 150f, 0f),
                rig.HeadCamera, new Color(0.18f, 0.26f, 0.20f), includeAttachedHat: true,
                out _, out _);

            // 9. Wire FlyingSwordSplineRig
            var so = new SerializedObject(flightCtrl);
            SetObjRef(so, "triggerBus", rig.TriggerBus);
            SetObjRef(so, "handDetector", rig.HandDetector);
            SetObjRef(so, "headCamera", rig.HeadCamera);
            SetObjRef(so, "spectatorCamera", rig.SpectatorCamera);
            SetObjRef(so, "reportCard", rig.ReportCard);
            SetBool(so, "startDirectlyInFlight", false);
            SetObjRef(so, "groundSwordFormationCircle", groundSwordFormationCircle);
            SetObjRef(so, "playerFlightSpline", playerFlightSpline);
            SetFloat(so, "totalFlightDuration", 40f);
            SetObjRef(so, "flyingSwordVisual", flyingSwordVisual);
            SetObjRef(so, "swordTrailVfx", swordTrailVfx);
            SetObjRef(so, "speedLinesVfx", speedLinesVfx);
            SetObjRef(so, "flightAudioSource", flightAudioSource);
            SetObjRef(so, "goldenSnitchTransform", goldenSnitch);
            SetObjRef(so, "snitchCaughtBurstVfx", snitchCaughtBurstVfx);
            SetObjRef(so, "broomRivalSpline", broomRivalSpline);
            SetObjRef(so, "broomRivalTransform", broomRivalRig.transform);
            SetObjRef(so, "broomRivalRig", broomRivalRig);
            SetObjRef(so, "flightProfessorRig", flightProfessorRig);
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, Scene3Path);
            if (registerBuildSettings) RegisterV3ScenesInBuildSettings();
            Debug.Log($"[TaoistV3SceneBuilder] Scene 3 生成完成：{Scene3Path}");
        }

        // =====================================================================
        // Core XR Rig + Report Card + Sync Slate Canvas
        // =====================================================================

        private static RigContext CreateCoreXrRig(Transform xrOriginParent, Vector3 localRootPos, string takePrefix)
        {
            var ctx = new RigContext();

            // 1. XR Origin (VR) -> Camera Offset -> Main Camera
            var xrOriginGo = new GameObject("XR Origin (VR)");
            if (xrOriginParent != null) xrOriginGo.transform.SetParent(xrOriginParent, false);
            xrOriginGo.transform.localPosition = localRootPos;
            xrOriginGo.transform.localRotation = Quaternion.identity;

            var cameraOffsetGo = new GameObject("Camera Offset");
            cameraOffsetGo.transform.SetParent(xrOriginGo.transform, false);
            cameraOffsetGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);

            var mainCamGo = new GameObject("Main Camera");
            mainCamGo.tag = "MainCamera";
            mainCamGo.transform.SetParent(cameraOffsetGo.transform, false);
            mainCamGo.transform.localPosition = Vector3.zero;
            mainCamGo.transform.localRotation = Quaternion.identity;

            var mainCam = mainCamGo.AddComponent<Camera>();
            mainCam.clearFlags = CameraClearFlags.SolidColor;
            mainCam.backgroundColor = Color.clear;
            mainCam.nearClipPlane = 0.05f;
            mainCam.farClipPlane = 600f;
            mainCam.depth = 0f;
            mainCamGo.AddComponent<UniversalAdditionalCameraData>();
            mainCamGo.AddComponent<AudioListener>();

            var tpd = mainCamGo.AddComponent<TrackedPoseDriver>();
            tpd.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
            tpd.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
            tpd.positionInput = new InputActionProperty(new InputAction(
                name: "Position",
                type: InputActionType.Value,
                binding: "<XRHMD>/centerEyePosition",
                expectedControlType: "Vector3"));
            tpd.rotationInput = new InputActionProperty(new InputAction(
                name: "Rotation",
                type: InputActionType.Value,
                binding: "<XRHMD>/centerEyeRotation",
                expectedControlType: "Quaternion"));
            tpd.trackingStateInput = new InputActionProperty(new InputAction(
                name: "Tracking State",
                type: InputActionType.Value,
                binding: "<XRHMD>/trackingState",
                expectedControlType: "Integer"));

            var xrOrigin = xrOriginGo.AddComponent<XROrigin>();
            var soOrigin = new SerializedObject(xrOrigin);
            SetObjRef(soOrigin, "m_OriginBaseGameObject", xrOriginGo);
            SetObjRef(soOrigin, "m_CameraFloorOffsetObject", cameraOffsetGo);
            SetObjRef(soOrigin, "m_Camera", mainCam);
            SetInt(soOrigin, "m_RequestedTrackingOriginMode", (int)XROrigin.TrackingOriginMode.Floor);
            SetFloat(soOrigin, "m_CameraYOffset", 1.6f);
            soOrigin.ApplyModifiedPropertiesWithoutUndo();

            ctx.XrOriginGo = xrOriginGo;
            ctx.HeadCamera = mainCamGo.transform;

            // 2. Smooth Spectator Camera (at Scene root so world-space smoothing has zero parent jitter)
            var specGo = new GameObject("SmoothSpectatorCamera");
            specGo.transform.position = mainCamGo.transform.position;
            specGo.transform.rotation = mainCamGo.transform.rotation;
            var specCam = specGo.AddComponent<Camera>();
            specCam.stereoTargetEye = StereoTargetEyeMask.None;
            specCam.depth = 10f;
            specCam.fieldOfView = 86f;
            specCam.nearClipPlane = 0.05f;
            specCam.farClipPlane = 600f;
            specGo.AddComponent<UniversalAdditionalCameraData>();
            var spectator = specGo.AddComponent<SmoothSpectatorCamera>();
            var soSpec = new SerializedObject(spectator);
            SetObjRef(soSpec, "hmdCamera", mainCamGo.transform);
            soSpec.ApplyModifiedPropertiesWithoutUndo();
            ctx.SpectatorCamera = spectator;

            // 3. Taoist Core Systems
            var systemsGo = new GameObject("TaoistCoreSystems");
            ctx.SystemsRoot = systemsGo;

            var triggerBus = systemsGo.AddComponent<ShotTriggerBus>();
            ctx.TriggerBus = triggerBus;

            var handDetector = systemsGo.AddComponent<TaoistHandPoseDetector>();
            var soHand = new SerializedObject(handDetector);
            SetObjRef(soHand, "triggerBus", triggerBus);
            SetObjRef(soHand, "xrOriginTransform", xrOriginGo.transform);
            SetObjRef(soHand, "headCamera", mainCamGo.transform);
            soHand.ApplyModifiedPropertiesWithoutUndo();
            ctx.HandDetector = handDetector;

            // Sync Slate Flash Canvas (for PiP F9 clap synchronization)
            Image syncFlashImg = CreateSyncSlateFlashCanvas(systemsGo.transform);
            var syncAudio = systemsGo.AddComponent<AudioSource>();
            syncAudio.playOnAwake = false;

            var poseRecorder = systemsGo.AddComponent<PoseRecorder>();
            var soRec = new SerializedObject(poseRecorder);
            SetObjRef(soRec, "triggerBus", triggerBus);
            SetObjRef(soRec, "handDetector", handDetector);
            SetObjRef(soRec, "headCamera", mainCamGo.transform);
            SetString(soRec, "takePrefix", takePrefix);
            SetBool(soRec, "startRecordingOnStart", false);
            SetObjRef(soRec, "syncSlateFlashImage", syncFlashImg);
            SetObjRef(soRec, "syncSlateAudio", syncAudio);
            soRec.ApplyModifiedPropertiesWithoutUndo();
            ctx.PoseRecorder = poseRecorder;

            var poseReplayer = systemsGo.AddComponent<PoseReplayer>();
            var soRep = new SerializedObject(poseReplayer);
            SetObjRef(soRep, "triggerBus", triggerBus);
            SetObjRef(soRep, "handDetector", handDetector);
            SetObjRef(soRep, "replayHeadTransform", mainCamGo.transform);
            SetObjRef(soRep, "syncSlateFlashImage", syncFlashImg);
            SetBool(soRep, "playOnStart", false);
            soRep.ApplyModifiedPropertiesWithoutUndo();
            ctx.PoseReplayer = poseReplayer;

            // 4. SGradeReportCard with 3 S-stamp visuals
            ctx.ReportCard = CreateSGradeReportCard(systemsGo.transform, triggerBus, mainCamGo.transform);

            // 5. Keep the gaze reticle. Joint markers and the control panel are opt-in.
            var handHudGo = new GameObject("TaoistVRHandHUD");
            handHudGo.transform.SetParent(systemsGo.transform, false);
            var handHud = handHudGo.AddComponent<TaoistVRHandHUD>();
            var soHud = new SerializedObject(handHud);
            SetObjRef(soHud, "triggerBus", triggerBus);
            SetObjRef(soHud, "handDetector", handDetector);
            SetObjRef(soHud, "poseRecorder", poseRecorder);
            SetObjRef(soHud, "xrOriginTransform", xrOriginGo.transform);
            SetObjRef(soHud, "headCamera", mainCamGo.transform);
            SetBool(soHud, "showHandVisuals", false);
            SetBool(soHud, "showGazeReticle", true);
            SetBool(soHud, "showControlPanel", false);
            SetBool(soHud, "hideDuringReplay", true);
            soHud.ApplyModifiedPropertiesWithoutUndo();
            ctx.HandHud = handHud;

            return ctx;
        }

        private static Image CreateSyncSlateFlashCanvas(Transform parent)
        {
            var canvasGo = new GameObject("SyncSlateCanvas");
            canvasGo.transform.SetParent(parent, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 999;

            var imgGo = new GameObject("SyncSlateFlashImage");
            imgGo.transform.SetParent(canvasGo.transform, false);
            var rect = imgGo.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var img = imgGo.AddComponent<Image>();
            img.color = Color.white;
            img.raycastTarget = false;
            img.enabled = false;
            return img;
        }

        private static SGradeReportCard CreateSGradeReportCard(Transform parent, ShotTriggerBus triggerBus, Transform headCamera)
        {
            var cardSystemGo = new GameObject("SGradeReportCard");
            cardSystemGo.transform.SetParent(parent, false);
            var sfx = cardSystemGo.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            var reportCard = cardSystemGo.AddComponent<SGradeReportCard>();

            Material parchmentMat = GetOrCreateLitMaterial("Mat_ParchmentScroll.mat", new Color(0.92f, 0.84f, 0.66f), 0.05f, 0.25f, new Color(0.14f, 0.11f, 0.06f));
            Material rollerGoldMat = GetOrCreateLitMaterial("Mat_AntiqueBrass.mat", new Color(0.78f, 0.58f, 0.24f), 0.85f, 0.65f);
            Material stampWaxMat = GetOrCreateLitMaterial("Mat_SStampCrimson.mat", new Color(0.84f, 0.12f, 0.12f), 0.25f, 0.62f, new Color(0.85f, 0.14f, 0.08f) * 1.4f);
            Material stampGoldMat = GetOrCreateLitMaterial("Mat_GoldEmissive.mat", new Color(1f, 0.80f, 0.22f), 0.85f, 0.75f, new Color(1f, 0.72f, 0.15f) * 2.4f);

            var cardRoot = new GameObject("CardVisualRoot");
            cardRoot.transform.SetParent(cardSystemGo.transform, false);
            var backingGo = CreateBox("ParchmentBacking", cardRoot.transform, Vector3.zero, new Vector3(0.56f, 0.36f, 0.012f), parchmentMat, withCollider: false);
            var topRoller = CreateCylinder("ScrollRoller_Top", cardRoot.transform, new Vector3(0f, 0.19f, 0f), new Vector3(0.032f, 0.31f, 0.032f), rollerGoldMat, withCollider: false);
            topRoller.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            var botRoller = CreateCylinder("ScrollRoller_Bottom", cardRoot.transform, new Vector3(0f, -0.19f, 0f), new Vector3(0.032f, 0.31f, 0.032f), rollerGoldMat, withCollider: false);
            botRoller.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

            // 若高清实拍成绩单贴图已入库，优先创建 3:4 竖版高清羊皮纸 Quad（并隐藏占位盒体）
            Texture2D[] hdTextures =
            {
                AssetDatabase.LoadAssetAtPath<Texture2D>(ReportCardTex0),
                AssetDatabase.LoadAssetAtPath<Texture2D>(ReportCardTex1),
                AssetDatabase.LoadAssetAtPath<Texture2D>(ReportCardTex2),
                AssetDatabase.LoadAssetAtPath<Texture2D>(ReportCardTex3)
            };
            MeshRenderer hdCardRenderer = null;
            if (hdTextures[0] != null && hdTextures[1] != null && hdTextures[2] != null && hdTextures[3] != null)
            {
                backingGo.SetActive(false);
                topRoller.SetActive(false);
                botRoller.SetActive(false);

                var hdQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                hdQuad.name = "HD_ReportCardQuad";
                hdQuad.transform.SetParent(cardRoot.transform, false);
                hdQuad.transform.localPosition = Vector3.zero;
                hdQuad.transform.localRotation = Quaternion.identity; // 默认 -Z 面向玩家镜头
                hdQuad.transform.localScale = new Vector3(0.42f, 0.56f, 1f); // 严格匹配 1080x1440 (3:4)
                var quadCol = hdQuad.GetComponent<Collider>();
                if (quadCol != null) UnityEngine.Object.DestroyImmediate(quadCol);

                Material hdMat = GetOrCreateUnlitTextureMaterial("Mat_HDReportCard.mat", hdTextures[0]);
                hdCardRenderer = hdQuad.GetComponent<MeshRenderer>();
                hdCardRenderer.sharedMaterial = hdMat;
                hdCardRenderer.shadowCastingMode = ShadowCastingMode.Off;
                hdCardRenderer.receiveShadows = false;
            }

            // 3 S-grade Stamp Visuals (0=Charms, 1=Defense, 2=Flight)
            string[] stampNames = { "Stamp_0_Charms_S", "Stamp_1_Defense_S", "Stamp_2_Flight_S" };
            float[] stampX = { -0.165f, 0f, 0.165f };
            GameObject[] stamps = new GameObject[3];

            for (int i = 0; i < 3; i++)
            {
                var stampGo = new GameObject(stampNames[i]);
                stampGo.transform.SetParent(cardRoot.transform, false);
                stampGo.transform.localPosition = new Vector3(stampX[i], -0.02f, -0.015f);

                var sealDisc = CreateCylinder("WaxSealDisc", stampGo.transform, Vector3.zero, new Vector3(0.115f, 0.008f, 0.115f), stampWaxMat, withCollider: false);
                sealDisc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                // Stylized Golden "S" Emblem bars on front of wax seal
                CreateBox("S_TopBar", stampGo.transform, new Vector3(0f, 0.028f, -0.01f), new Vector3(0.052f, 0.011f, 0.008f), stampGoldMat, withCollider: false);
                CreateBox("S_MidBar", stampGo.transform, new Vector3(0f, 0f, -0.01f), new Vector3(0.052f, 0.011f, 0.008f), stampGoldMat, withCollider: false);
                CreateBox("S_BotBar", stampGo.transform, new Vector3(0f, -0.028f, -0.01f), new Vector3(0.052f, 0.011f, 0.008f), stampGoldMat, withCollider: false);
                CreateBox("S_UpperLeft", stampGo.transform, new Vector3(-0.021f, 0.014f, -0.01f), new Vector3(0.011f, 0.022f, 0.008f), stampGoldMat, withCollider: false);
                CreateBox("S_LowerRight", stampGo.transform, new Vector3(0.021f, -0.014f, -0.01f), new Vector3(0.011f, 0.022f, 0.008f), stampGoldMat, withCollider: false);

                stampGo.SetActive(false);
                stamps[i] = stampGo;
            }

            ParticleSystem flyAwayTrailVfx = CreateLoopingParticleSystem(
                "FlyAwayTrailVfx", cardRoot.transform, Vector3.zero,
                new Color(1f, 0.88f, 0.36f, 0.9f), rateOverTime: 40f, startSpeed: 0.6f, startSize: 0.06f, lifetime: 0.85f, radius: 0.25f);

            cardRoot.SetActive(false);

            var so = new SerializedObject(reportCard);
            SetObjRef(so, "triggerBus", triggerBus);
            SetObjRef(so, "headCamera", headCamera);
            SetObjRef(so, "cardVisualRoot", cardRoot);

            SerializedProperty stampsProp = RequireProperty(so, "stampVisuals");
            stampsProp.arraySize = 3;
            for (int i = 0; i < 3; i++)
            {
                stampsProp.GetArrayElementAtIndex(i).objectReferenceValue = stamps[i];
            }

            SetObjRef(so, "flyAwayTrailVfx", flyAwayTrailVfx);
            SetObjRef(so, "sfxSource", sfx);
            if (hdCardRenderer != null)
            {
                SetObjRef(so, "hdCardRenderer", hdCardRenderer);
                SerializedProperty hdTexProp = RequireProperty(so, "hdCardTextures");
                hdTexProp.arraySize = 4;
                for (int i = 0; i < 4; i++)
                {
                    hdTexProp.GetArrayElementAtIndex(i).objectReferenceValue = hdTextures[i];
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            return reportCard;
        }

        private static Material GetOrCreateUnlitTextureMaterial(string fileName, Texture2D mainTex)
        {
            string path = MaterialsDir + "/" + fileName;
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mainTex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", mainTex);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // =====================================================================
        // Reusable Environment Builders
        // =====================================================================

        private static void BuildGothicHallShell(Transform parent, Transform lightingRoot, bool warmCandleTheme, bool includeLectern)
        {
            Material floorMat = warmCandleTheme
                ? GetOrCreatePbrLitMaterial(
                    "Mat_PBR_DarkWoodFloor_Class.mat",
                    TexDarkWoodDiff, TexDarkWoodNor, TexDarkWoodRough,
                    texturedTint: new Color(0.86f, 0.78f, 0.68f),
                    fallbackColor: new Color(0.24f, 0.21f, 0.19f),
                    tiling: new Vector2(6.5f, 8.5f),
                    bumpScale: 1.08f, metallic: 0.02f, smoothnessScale: 0.68f, fallbackSmoothness: 0.36f)
                : GetOrCreatePbrLitMaterial(
                    "Mat_PBR_DarkSlateFloor_Hall.mat",
                    TexSlateFloorDiff, TexSlateFloorNor, TexSlateFloorRough,
                    texturedTint: new Color(0.66f, 0.72f, 0.86f),
                    fallbackColor: new Color(0.16f, 0.18f, 0.24f),
                    tiling: new Vector2(6.5f, 8.5f),
                    bumpScale: 1.15f, metallic: 0.05f, smoothnessScale: 0.72f, fallbackSmoothness: 0.36f);

            Material wallMat = warmCandleTheme
                ? GetOrCreatePbrLitMaterial(
                    "Mat_PBR_GothicStoneWall_Warm.mat",
                    TexStoneWallDiff, TexStoneWallNor, TexStoneWallRough,
                    texturedTint: new Color(0.86f, 0.80f, 0.74f),
                    fallbackColor: new Color(0.28f, 0.24f, 0.21f),
                    tiling: new Vector2(6.5f, 3.0f),
                    bumpScale: 1.18f, metallic: 0.02f, smoothnessScale: 0.54f, fallbackSmoothness: 0.26f)
                : GetOrCreatePbrLitMaterial(
                    "Mat_PBR_GothicStoneWall_Cool.mat",
                    TexStoneWallDiff, TexStoneWallNor, TexStoneWallRough,
                    texturedTint: new Color(0.62f, 0.68f, 0.84f),
                    fallbackColor: new Color(0.15f, 0.17f, 0.24f),
                    tiling: new Vector2(6.5f, 3.0f),
                    bumpScale: 1.18f, metallic: 0.03f, smoothnessScale: 0.56f, fallbackSmoothness: 0.26f);

            Material pillarMat = warmCandleTheme
                ? GetOrCreatePbrLitMaterial(
                    "Mat_PBR_GothicPillar_Warm.mat",
                    TexStoneWallDiff, TexStoneWallNor, TexStoneWallRough,
                    texturedTint: new Color(0.82f, 0.76f, 0.70f),
                    fallbackColor: new Color(0.26f, 0.22f, 0.19f),
                    tiling: new Vector2(1.2f, 4.2f),
                    bumpScale: 1.15f, metallic: 0.02f, smoothnessScale: 0.52f, fallbackSmoothness: 0.26f)
                : GetOrCreatePbrLitMaterial(
                    "Mat_PBR_GothicPillar_Cool.mat",
                    TexStoneWallDiff, TexStoneWallNor, TexStoneWallRough,
                    texturedTint: new Color(0.58f, 0.64f, 0.80f),
                    fallbackColor: new Color(0.14f, 0.16f, 0.22f),
                    tiling: new Vector2(1.2f, 4.2f),
                    bumpScale: 1.15f, metallic: 0.03f, smoothnessScale: 0.54f, fallbackSmoothness: 0.26f);

            Material beamMat = GetOrCreatePbrLitMaterial(
                "Mat_PBR_GothicTimber.mat",
                TexDarkWoodDiff, TexDarkWoodNor, TexDarkWoodRough,
                texturedTint: new Color(0.64f, 0.54f, 0.46f),
                fallbackColor: new Color(0.20f, 0.13f, 0.09f),
                tiling: new Vector2(4.0f, 2.0f),
                bumpScale: 1.05f, metallic: 0.02f, smoothnessScale: 0.52f, fallbackSmoothness: 0.25f);
            Material brassMat = GetOrCreateLitMaterial("Mat_AntiqueBrass.mat", new Color(0.78f, 0.58f, 0.24f), 0.85f, 0.65f);
            Material windowMat = GetOrCreateTransparentEmissiveMaterial(
                warmCandleTheme ? "Mat_StainedWindowWarm.mat" : "Mat_StainedWindowCool.mat",
                warmCandleTheme ? new Color(0.95f, 0.72f, 0.36f, 0.45f) : new Color(0.26f, 0.45f, 0.92f, 0.42f),
                warmCandleTheme ? new Color(1.0f, 0.70f, 0.30f) * 1.4f : new Color(0.24f, 0.48f, 1.0f) * 1.5f);

            // Floor & Ceiling & Perimeter Walls
            CreateBox("Hall_Floor", parent, new Vector3(0f, -0.15f, 3.5f), new Vector3(13.6f, 0.3f, 17.5f), floorMat);
            CreateBox("Hall_Ceiling", parent, new Vector3(0f, 7.6f, 3.5f), new Vector3(13.6f, 0.35f, 17.5f), beamMat);
            CreateBox("Hall_Wall_Left", parent, new Vector3(-6.8f, 3.75f, 3.5f), new Vector3(0.4f, 7.6f, 17.5f), wallMat);
            CreateBox("Hall_Wall_Right", parent, new Vector3(6.8f, 3.75f, 3.5f), new Vector3(0.4f, 7.6f, 17.5f), wallMat);
            CreateBox("Hall_Wall_Front", parent, new Vector3(0f, 3.75f, 12.1f), new Vector3(14.0f, 7.6f, 0.4f), wallMat);
            CreateBox("Hall_Wall_Back", parent, new Vector3(0f, 3.75f, -5.1f), new Vector3(14.0f, 7.6f, 0.4f), wallMat);

            // Stone Buttress Pillars, Roof Arches & Tall Gothic Windows
            float[] bayZ = { -1.5f, 2.0f, 5.5f, 9.0f };
            for (int i = 0; i < bayZ.Length; i++)
            {
                float z = bayZ[i];
                CreateBox($"Buttress_L_{i}", parent, new Vector3(-6.35f, 3.75f, z), new Vector3(0.65f, 7.5f, 0.65f), pillarMat);
                CreateBox($"Buttress_R_{i}", parent, new Vector3(6.35f, 3.75f, z), new Vector3(0.65f, 7.5f, 0.65f), pillarMat);
                CreateBox($"CeilingBeam_{i}", parent, new Vector3(0f, 7.25f, z), new Vector3(13.0f, 0.45f, 0.45f), beamMat);

                if (i < bayZ.Length - 1)
                {
                    float winZ = (bayZ[i] + bayZ[i + 1]) * 0.5f;
                    CreateBox($"Window_L_{i}", parent, new Vector3(-6.55f, 3.8f, winZ), new Vector3(0.08f, 4.2f, 1.4f), windowMat, withCollider: false);
                    CreateBox($"Window_R_{i}", parent, new Vector3(6.55f, 3.8f, winZ), new Vector3(0.08f, 4.2f, 1.4f), windowMat, withCollider: false);
                }
            }

            // Poly Haven Chandeliers + Hanging Lights
            Color lightTint = warmCandleTheme ? new Color(1.0f, 0.72f, 0.36f) : new Color(0.42f, 0.64f, 1.0f);
            float lightIntensity = warmCandleTheme ? 10.5f : 7.5f;
            float[] chandZ = { 2.0f, 6.2f };
            for (int i = 0; i < chandZ.Length; i++)
            {
                Vector3 pos = new Vector3(0f, 5.3f, chandZ[i]);
                InstantiateGltfOrFallback($"Chandelier_{i + 1}", GltfChandelier, parent, pos, Quaternion.identity, Vector3.one * 1.45f,
                    p =>
                    {
                        CreateCylinder("Chain", p, new Vector3(0f, 1.0f, 0f), new Vector3(0.06f, 1.0f, 0.06f), brassMat, withCollider: false);
                        CreateCylinder("Ring", p, Vector3.zero, new Vector3(1.5f, 0.12f, 1.5f), brassMat, withCollider: false);
                    });
                CreatePointLight($"ChandelierLight_{i + 1}", lightingRoot, pos + Vector3.down * 0.45f, lightTint, lightIntensity, 16f);
            }

            // Side Wall Lanterns / Candle Sconces
            float[] sconceZ = { 0.5f, 4.2f, 7.8f };
            for (int i = 0; i < sconceZ.Length; i++)
            {
                InstantiateGltfOrFallback($"WallLantern_L_{i}", GltfDiyaLantern, parent, new Vector3(-6.2f, 2.4f, sconceZ[i]), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 1.1f,
                    p => CreateCylinder("FallbackSconce", p, Vector3.zero, new Vector3(0.18f, 0.24f, 0.18f), brassMat, withCollider: false));
                InstantiateGltfOrFallback($"WallLantern_R_{i}", GltfLantern01, parent, new Vector3(6.2f, 2.4f, sconceZ[i]), Quaternion.Euler(0f, -90f, 0f), Vector3.one * 0.9f,
                    p => CreateCylinder("FallbackSconce", p, Vector3.zero, new Vector3(0.18f, 0.24f, 0.18f), brassMat, withCollider: false));
                CreatePointLight($"SconceLight_L_{i}", lightingRoot, new Vector3(-5.6f, 2.65f, sconceZ[i]), lightTint, warmCandleTheme ? 4.2f : 3.2f, 9f);
                CreatePointLight($"SconceLight_R_{i}", lightingRoot, new Vector3(5.6f, 2.65f, sconceZ[i]), lightTint, warmCandleTheme ? 4.2f : 3.2f, 9f);
            }

            if (includeLectern)
            {
                // Professor Dais + Realistic ClassicConsole_01 Lectern (Charms Class)
                Material daisSlateMat = GetOrCreatePbrLitMaterial(
                    "Mat_PBR_DaisSlate.mat",
                    TexSlateFloorDiff, TexSlateFloorNor, TexSlateFloorRough,
                    texturedTint: new Color(0.84f, 0.78f, 0.72f),
                    fallbackColor: new Color(0.28f, 0.24f, 0.21f),
                    tiling: new Vector2(3.2f, 1.8f),
                    bumpScale: 1.1f, metallic: 0.04f, smoothnessScale: 0.65f, fallbackSmoothness: 0.30f);
                CreateBox("ProfessorDais", parent, new Vector3(0f, 0.175f, 6.4f), new Vector3(6.6f, 0.35f, 3.4f), daisSlateMat);
                InstantiateGltfOrFallback("ProfessorLectern_Console", GltfClassicConsole01, parent,
                    new Vector3(0f, 0.35f, 5.15f), Quaternion.Euler(0f, 180f, 0f), Vector3.one * 1.05f,
                    p =>
                    {
                        CreateBox("ProfessorLecternBase", p, new Vector3(0f, 0.50f, 0f), new Vector3(1.6f, 1.0f, 0.72f), beamMat);
                        CreateBox("ProfessorLecternTrim", p, new Vector3(0f, 1.01f, 0f), new Vector3(1.68f, 0.05f, 0.78f), brassMat);
                    });
            }
        }

        private static void BuildStoneStairBridgeGeometry(Transform parent, Material stoneMat, Material darkStoneMat, Material brassMat)
        {
            const int stepCount = 8;
            float totalLength = 5.4f;
            float stepDepth = totalLength / stepCount;
            float startZ = -totalLength * 0.5f + stepDepth * 0.5f;

            for (int i = 0; i < stepCount; i++)
            {
                float y = 0.08f + i * 0.125f;
                float z = startZ + i * stepDepth;
                CreateBox($"Step_{i + 1:00}", parent, new Vector3(0f, y, z), new Vector3(2.35f, 0.22f, stepDepth + 0.06f), stoneMat);
            }

            // Left & Right Stone Parapets along staircase
            var railL = CreateBox("StairRail_Left", parent, new Vector3(-1.26f, 0.92f, 0f), new Vector3(0.20f, 0.72f, totalLength + 0.2f), darkStoneMat);
            railL.transform.localRotation = Quaternion.Euler(-10.5f, 0f, 0f);
            var railR = CreateBox("StairRail_Right", parent, new Vector3(1.26f, 0.92f, 0f), new Vector3(0.20f, 0.72f, totalLength + 0.2f), darkStoneMat);
            railR.transform.localRotation = Quaternion.Euler(-10.5f, 0f, 0f);
            CreateBox("StairTrim_Start", parent, new Vector3(0f, 0.05f, -totalLength * 0.5f), new Vector3(2.55f, 0.12f, 0.18f), brassMat);
        }

        private static void BuildOutdoorCastleFlightEnvironment(Transform parent)
        {
            Material lawnMat = GetOrCreateLitMaterial("Mat_CastleCourtyard.mat", new Color(0.22f, 0.29f, 0.19f), 0.02f, 0.18f);
            Material courtyardWallMat = GetOrCreatePbrLitMaterial(
                "Mat_PBR_CourtyardStoneWall.mat",
                TexStoneWallDiff, TexStoneWallNor, TexStoneWallRough,
                texturedTint: new Color(0.92f, 0.84f, 0.76f),
                fallbackColor: new Color(0.32f, 0.31f, 0.35f),
                tiling: new Vector2(8.0f, 1.2f),
                bumpScale: 1.15f, metallic: 0.02f, smoothnessScale: 0.50f, fallbackSmoothness: 0.28f);
            Material walkwaySlateMat = GetOrCreatePbrLitMaterial(
                "Mat_PBR_CourtyardWalkwaySlate.mat",
                TexSlateFloorDiff, TexSlateFloorNor, TexSlateFloorRough,
                texturedTint: new Color(0.84f, 0.78f, 0.72f),
                fallbackColor: new Color(0.32f, 0.31f, 0.35f),
                tiling: new Vector2(2.2f, 7.0f),
                bumpScale: 1.1f, metallic: 0.04f, smoothnessScale: 0.62f, fallbackSmoothness: 0.28f);
            Material towerStoneMat = GetOrCreatePbrLitMaterial(
                "Mat_PBR_GothicStone_Tower.mat",
                TexStoneWallDiff, TexStoneWallNor, TexStoneWallRough,
                texturedTint: new Color(0.90f, 0.82f, 0.76f),
                fallbackColor: new Color(0.32f, 0.31f, 0.35f),
                tiling: new Vector2(4.0f, 10.0f),
                bumpScale: 1.2f, metallic: 0.02f, smoothnessScale: 0.50f, fallbackSmoothness: 0.28f);
            Material roofMat = GetOrCreatePbrLitMaterial(
                "Mat_PBR_CastleSlateRoof.mat",
                TexSlateFloorDiff, TexSlateFloorNor, TexSlateFloorRough,
                texturedTint: new Color(0.45f, 0.50f, 0.64f),
                fallbackColor: new Color(0.14f, 0.16f, 0.24f),
                tiling: new Vector2(3.0f, 2.0f),
                bumpScale: 1.0f, metallic: 0.08f, smoothnessScale: 0.64f, fallbackSmoothness: 0.35f);
            Material windowGlowMat = GetOrCreateLitMaterial("Mat_TowerWindowGlow.mat", new Color(1f, 0.78f, 0.38f), 0.1f, 0.4f, new Color(1f, 0.72f, 0.28f) * 2.0f);
            Material cloudMat = GetOrCreateTransparentEmissiveMaterial("Mat_SunsetCloudPuff.mat", new Color(1f, 0.84f, 0.74f, 0.28f), new Color(0.95f, 0.65f, 0.50f) * 0.35f);

            // Starting Courtyard Platform
            var courtyard = new GameObject("TakeoffCourtyard").transform;
            courtyard.SetParent(parent);
            CreateBox("CourtyardLawn", courtyard, new Vector3(0f, -0.25f, 2f), new Vector3(24f, 0.5f, 24f), lawnMat);
            CreateBox("StoneWalkway", courtyard, new Vector3(0f, 0.01f, 3f), new Vector3(4.2f, 0.06f, 14f), walkwaySlateMat);
            CreateBox("CourtyardWall_Left", courtyard, new Vector3(-11.8f, 1.1f, 2f), new Vector3(0.6f, 2.2f, 24f), courtyardWallMat);
            CreateBox("CourtyardWall_Right", courtyard, new Vector3(11.8f, 1.1f, 2f), new Vector3(0.6f, 2.2f, 24f), courtyardWallMat);
            CreateBox("CourtyardWall_Back", courtyard, new Vector3(0f, 1.1f, -9.8f), new Vector3(24f, 2.2f, 0.6f), courtyardWallMat);

            // Courtyard Gothic Statues & Equipment Crates flanking takeoff walkway (clear of flight spline)
            InstantiateGltfOrFallback("CourtyardStatue_L", GltfGothicStatue, courtyard,
                new Vector3(-5.2f, 0f, 9.5f), Quaternion.Euler(0f, 145f, 0f), Vector3.one * 1.15f,
                p => CreateCylinder("FallbackCourtyardStatue", p, new Vector3(0f, 0.95f, 0f), new Vector3(0.65f, 0.95f, 0.65f), courtyardWallMat, withCollider: false));
            InstantiateGltfOrFallback("CourtyardStatue_R", GltfGothicStatue, courtyard,
                new Vector3(5.2f, 0f, 9.5f), Quaternion.Euler(0f, -145f, 0f), Vector3.one * 1.15f,
                p => CreateCylinder("FallbackCourtyardStatue", p, new Vector3(0f, 0.95f, 0f), new Vector3(0.65f, 0.95f, 0.65f), courtyardWallMat, withCollider: false));
            InstantiateGltfOrFallback("CourtyardCrate_L", GltfWoodenCrate01, courtyard,
                new Vector3(-4.2f, 0f, 3.2f), Quaternion.Euler(0f, 18f, 0f), Vector3.one * 1.1f,
                p => CreateBox("FallbackCrate", p, new Vector3(0f, 0.2f, 0f), new Vector3(0.85f, 0.40f, 0.42f), courtyardWallMat, withCollider: false));
            InstantiateGltfOrFallback("CourtyardCrate_R", GltfWoodenCrate01, courtyard,
                new Vector3(4.2f, 0f, 3.2f), Quaternion.Euler(0f, -14f, 0f), Vector3.one * 1.1f,
                p => CreateBox("FallbackCrate", p, new Vector3(0f, 0.2f, 0f), new Vector3(0.85f, 0.40f, 0.42f), courtyardWallMat, withCollider: false));

            // Procedural Gothic Castle Towers flanking the 40s flight path
            var towersRoot = new GameObject("CastleTowers").transform;
            towersRoot.SetParent(parent);

            Vector4[] towerSpecs =
            {
                // (x, yBase, z, height)
                new Vector4(-16f, -4f, 28f, 26f),
                new Vector4(18f, -4f, 36f, 30f),
                new Vector4(26f, -6f, 62f, 38f),
                new Vector4(-6f, -6f, 70f, 28f),
                new Vector4(-24f, -8f, 102f, 42f),
                new Vector4(10f, -6f, 112f, 34f),
                new Vector4(28f, -8f, 142f, 44f),
                new Vector4(-4f, -8f, 152f, 32f),
                new Vector4(-22f, -8f, 184f, 46f),
                new Vector4(20f, -8f, 198f, 40f),
                new Vector4(-14f, -10f, 232f, 48f),
                new Vector4(16f, -10f, 238f, 46f)
            };

            for (int i = 0; i < towerSpecs.Length; i++)
            {
                Vector4 spec = towerSpecs[i];
                BuildCastleTower($"GothicTower_{i + 1:00}", towersRoot, new Vector3(spec.x, spec.y, spec.z), spec.w, 3.8f + (i % 3) * 0.9f, towerStoneMat, roofMat, windowGlowMat);
            }

            // Aerial Stone Archway at knot ~3 (-10, 21.5, 94) that the player flies right through
            var archGo = new GameObject("SkyCastleArchway").transform;
            archGo.SetParent(parent);
            archGo.position = new Vector3(-10f, 21.5f, 94f);
            CreateBox("ArchPillar_L", archGo, new Vector3(-6.5f, -4f, 0f), new Vector3(1.8f, 24f, 2.2f), towerStoneMat, withCollider: false);
            CreateBox("ArchPillar_R", archGo, new Vector3(6.5f, -4f, 0f), new Vector3(1.8f, 24f, 2.2f), towerStoneMat, withCollider: false);
            CreateBox("ArchLintelTop", archGo, new Vector3(0f, 7.2f, 0f), new Vector3(15.2f, 2.2f, 2.4f), towerStoneMat, withCollider: false);

            // Atmospheric Sunset Cloud Deck below the course
            var cloudsRoot = new GameObject("SunsetCloudDeck").transform;
            cloudsRoot.SetParent(parent);
            for (int i = 0; i < 14; i++)
            {
                float cx = Mathf.Sin(i * 1.3f) * 34f;
                float cz = 35f + i * 17f;
                float cy = -2f + (i % 4) * 3.5f;
                CreateSphere($"CloudPuff_{i + 1:00}", cloudsRoot, new Vector3(cx, cy, cz), new Vector3(18f, 4.5f, 12f), cloudMat, withCollider: false);
            }
        }

        private static void BuildCastleTower(string name, Transform parent, Vector3 basePos, float height, float diameter, Material stoneMat, Material roofMat, Material windowGlowMat)
        {
            var tower = new GameObject(name).transform;
            tower.SetParent(parent);
            tower.position = basePos;

            CreateCylinder("TowerShaft", tower, new Vector3(0f, height * 0.5f, 0f), new Vector3(diameter, height * 0.5f, diameter), stoneMat, withCollider: false);
            CreateCylinder("BattlementRim", tower, new Vector3(0f, height + 0.6f, 0f), new Vector3(diameter * 1.18f, 0.7f, diameter * 1.18f), stoneMat, withCollider: false);

            // Stepped Gothic Spire Roof (built from stacked tapering cylinders -> zero custom mesh asset needed)
            float spireBaseY = height + 1.3f;
            const int spireSteps = 5;
            for (int s = 0; s < spireSteps; s++)
            {
                float frac = (float)s / spireSteps;
                float stepDiam = Mathf.Lerp(diameter * 1.05f, 0.35f, frac);
                float stepH = 1.6f;
                CreateCylinder($"SpireSeg_{s}", tower, new Vector3(0f, spireBaseY + s * (stepH * 1.6f), 0f), new Vector3(stepDiam, stepH, stepDiam), roofMat, withCollider: false);
            }

            // Warm Glowing Arched Windows
            CreateBox("WindowFront", tower, new Vector3(0f, height * 0.76f, -diameter * 0.50f), new Vector3(0.75f, 1.85f, 0.14f), windowGlowMat, withCollider: false);
            CreateBox("WindowSide", tower, new Vector3(diameter * 0.50f, height * 0.62f, 0f), new Vector3(0.14f, 1.85f, 0.75f), windowGlowMat, withCollider: false);
        }

        // =====================================================================
        // Reusable Magic Portraits, Props & Whitebox Characters
        // =====================================================================

        private static MagicPortraitController CreateMagicPortraitUnit(
            string name, string gltfPath, Transform parent,
            Vector3 position, Quaternion rotation, Vector3 scale, Color fallbackCanvasTint,
            string frameName = "PolyHavenFrame")
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent);
            root.position = position;
            root.rotation = rotation;
            root.localScale = scale;

            Material brassMat = GetOrCreateLitMaterial("Mat_AntiqueBrass.mat", new Color(0.78f, 0.58f, 0.24f), 0.85f, 0.65f);
            Material woodMat = GetOrCreateLitMaterial("Mat_AntiqueWood.mat", new Color(0.30f, 0.19f, 0.11f), 0.05f, 0.32f);

            InstantiateGltfOrFallback(frameName, gltfPath, root, Vector3.zero, Quaternion.identity, Vector3.one,
                p => CreateFallbackPictureFrame(p, brassMat, woodMat, fallbackCanvasTint, 0.92f, 1.24f));

            // Dedicated Video Canvas Quad (faces +Z out from wall frame)
            var canvasGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            canvasGo.name = "PortraitVideoCanvas";
            canvasGo.transform.SetParent(root, false);
            canvasGo.transform.localPosition = new Vector3(0f, 0f, 0.03f);
            canvasGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            canvasGo.transform.localScale = new Vector3(0.76f, 1.04f, 1f);
            UnityEngine.Object.DestroyImmediate(canvasGo.GetComponent<Collider>());

            Material canvasMat = GetOrCreateLitMaterial($"Mat_PortraitCanvas_{name}.mat", fallbackCanvasTint, 0.05f, 0.2f);
            var canvasRenderer = canvasGo.GetComponent<Renderer>();
            canvasRenderer.sharedMaterial = canvasMat;

            var sfx = canvasGo.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            sfx.spatialBlend = 1f;

            Light rimLight = CreatePointLight("PortraitRimLight", root, new Vector3(0f, 0.45f, 0.48f), new Color(0.55f, 0.72f, 0.85f), 0.9f, 3.2f);

            var portraitCtrl = canvasGo.AddComponent<MagicPortraitController>();
            var vp = canvasGo.GetComponent<VideoPlayer>();
            if (vp != null)
            {
                vp.playOnAwake = false;
                vp.renderMode = VideoRenderMode.MaterialOverride;
                vp.targetMaterialRenderer = canvasRenderer;
                vp.targetMaterialProperty = "_BaseMap";
                vp.audioOutputMode = VideoAudioOutputMode.None;
            }

            var so = new SerializedObject(portraitCtrl);
            SetObjRef(so, "sfxSource", sfx);
            SetObjRef(so, "portraitRimLight", rimLight);
            so.ApplyModifiedPropertiesWithoutUndo();

            return portraitCtrl;
        }

        private static void CreateFallbackPictureFrame(Transform parent, Material frameMat, Material backingMat, Color canvasColor, float width = 0.86f, float height = 1.14f)
        {
            float border = 0.07f;
            CreateBox("Frame_Top", parent, new Vector3(0f, height * 0.5f, 0f), new Vector3(width + border, border, 0.06f), frameMat, withCollider: false);
            CreateBox("Frame_Bottom", parent, new Vector3(0f, -height * 0.5f, 0f), new Vector3(width + border, border, 0.06f), frameMat, withCollider: false);
            CreateBox("Frame_Left", parent, new Vector3(-width * 0.5f, 0f, 0f), new Vector3(border, height, 0.06f), frameMat, withCollider: false);
            CreateBox("Frame_Right", parent, new Vector3(width * 0.5f, 0f, 0f), new Vector3(border, height, 0.06f), frameMat, withCollider: false);
            CreateBox("Frame_Backing", parent, new Vector3(0f, 0f, -0.015f), new Vector3(width, height, 0.025f), backingMat, withCollider: false);
            Material artMat = GetOrCreateLitMaterial($"Mat_FallbackArt_{ColorUtility.ToHtmlStringRGB(canvasColor)}.mat", canvasColor, 0.02f, 0.2f);
            CreateBox("Frame_CanvasPlaceholder", parent, new Vector3(0f, 0f, 0.008f), new Vector3(width - 0.06f, height - 0.06f, 0.01f), artMat, withCollider: false);
        }

        private static NpcDirectorRig CreateWhiteboxProfessor(
            string name, Transform parent, Vector3 pos, Quaternion rot, Transform playerHead,
            Color robeColor, bool includeAttachedHat,
            out Transform hatAnchorOut, out Transform rightHandAnchorOut)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent);
            root.transform.position = pos;
            root.transform.rotation = rot;

            var rig = root.AddComponent<NpcDirectorRig>();
            var so = new SerializedObject(rig);
            SetObjRef(so, "playerHead", playerHead);
            so.ApplyModifiedPropertiesWithoutUndo();

            Material robeMat = GetOrCreateLitMaterial($"Mat_ProfRobe_{name}.mat", robeColor, 0.08f, 0.25f);
            Material skinMat = GetOrCreateLitMaterial("Mat_WhiteboxSkin.mat", new Color(0.88f, 0.75f, 0.66f), 0.02f, 0.25f);
            Material beardMat = GetOrCreateLitMaterial("Mat_ProfessorBeard.mat", new Color(0.92f, 0.92f, 0.94f), 0.02f, 0.22f);
            Material goldMat = GetOrCreateLitMaterial("Mat_AntiqueBrass.mat", new Color(0.78f, 0.58f, 0.24f), 0.85f, 0.65f);
            Material hatMat = GetOrCreateLitMaterial("Mat_WizardHatNavy.mat", new Color(0.10f, 0.13f, 0.28f), 0.12f, 0.38f);

            var visual = new GameObject("VisualRoot_SwapMixamoHere").transform;
            visual.SetParent(root.transform, false);

            // Robe Torso & Skirt
            CreateCylinder("RobeSkirt", visual, new Vector3(0f, 0.65f, 0f), new Vector3(0.56f, 0.65f, 0.52f), robeMat, withCollider: false);
            CreateCapsule("RobeTorso", visual, new Vector3(0f, 1.24f, 0f), new Vector3(0.46f, 0.36f, 0.34f), robeMat, withCollider: false);
            CreateBox("RobeShoulders", visual, new Vector3(0f, 1.44f, 0f), new Vector3(0.62f, 0.14f, 0.28f), robeMat, withCollider: false);

            // Arms
            var armL = CreateCapsule("Arm_Left", visual, new Vector3(-0.34f, 1.20f, 0.06f), new Vector3(0.14f, 0.28f, 0.14f), robeMat, withCollider: false);
            armL.transform.localRotation = Quaternion.Euler(14f, 0f, 12f);
            var armR = CreateCapsule("Arm_Right", visual, new Vector3(0.34f, 1.22f, 0.18f), new Vector3(0.14f, 0.28f, 0.14f), robeMat, withCollider: false);
            armR.transform.localRotation = Quaternion.Euler(55f, 0f, -10f);

            var handAnchor = new GameObject("RightHandAnchor").transform;
            handAnchor.SetParent(root.transform, false);
            handAnchor.localPosition = new Vector3(0.32f, 1.15f, 0.44f);
            rightHandAnchorOut = handAnchor;

            // Head + White Wizard Beard + Round Golden Glasses
            CreateSphere("Head", visual, new Vector3(0f, 1.72f, 0f), new Vector3(0.28f, 0.31f, 0.28f), skinMat, withCollider: false);
            CreateCapsule("WhiteBeard_Main", visual, new Vector3(0f, 1.44f, 0.12f), new Vector3(0.18f, 0.22f, 0.11f), beardMat, withCollider: false);
            CreateBox("WhiteMustache", visual, new Vector3(0f, 1.63f, 0.14f), new Vector3(0.16f, 0.035f, 0.05f), beardMat, withCollider: false);

            // Spectacles (Glasses)
            CreateCylinder("GlassesRim_L", visual, new Vector3(-0.055f, 1.73f, 0.145f), new Vector3(0.068f, 0.008f, 0.068f), goldMat, withCollider: false).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            CreateCylinder("GlassesRim_R", visual, new Vector3(0.055f, 1.73f, 0.145f), new Vector3(0.068f, 0.008f, 0.068f), goldMat, withCollider: false).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            CreateBox("GlassesBridge", visual, new Vector3(0f, 1.73f, 0.15f), new Vector3(0.045f, 0.012f, 0.012f), goldMat, withCollider: false);

            // Hat Anchor on Head
            var hatAnchor = new GameObject("HatSnapTarget_ProfessorHead").transform;
            hatAnchor.SetParent(root.transform, false);
            hatAnchor.localPosition = new Vector3(0f, 1.85f, 0f);
            hatAnchorOut = hatAnchor;

            if (includeAttachedHat)
            {
                var hat = new GameObject("ProfessorWizardHat").transform;
                hat.SetParent(visual, false);
                hat.localPosition = hatAnchor.localPosition;
                if (!TryAttachNormalizedGlbProp(
                        GlbProfessorHat, hat, "ProfessorHat_AIModel",
                        targetMaxSize: 0.44f, desiredLongestAxis: Vector3.zero,
                        localOffset: Vector3.zero, extraEulerOffset: Vector3.zero,
                        alignBottomToOffset: true))
                {
                    BuildWizardHatGeometry(hat, hatMat, goldMat);
                }
            }

            return rig;
        }

        private static NpcDirectorRig CreateWhiteboxStudent(
            string name, Transform parent, Vector3 pos, Quaternion rot, Transform playerHead,
            Color scarfColor, out Transform wandTipOut, bool blondHair = false)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent);
            root.transform.position = pos;
            root.transform.rotation = rot;

            var rig = root.AddComponent<NpcDirectorRig>();
            var so = new SerializedObject(rig);
            SetObjRef(so, "playerHead", playerHead);
            so.ApplyModifiedPropertiesWithoutUndo();

            Material robeMat = GetOrCreateLitMaterial("Mat_StudentRobeDark.mat", new Color(0.11f, 0.12f, 0.16f), 0.06f, 0.25f);
            Material scarfMat = GetOrCreateLitMaterial($"Mat_StudentScarf_{ColorUtility.ToHtmlStringRGB(scarfColor)}.mat", scarfColor, 0.05f, 0.25f);
            Material skinMat = GetOrCreateLitMaterial("Mat_WhiteboxSkin.mat", new Color(0.88f, 0.75f, 0.66f), 0.02f, 0.25f);
            Material hairMat = GetOrCreateLitMaterial(blondHair ? "Mat_HairBlond.mat" : "Mat_HairDark.mat",
                blondHair ? new Color(0.92f, 0.84f, 0.48f) : new Color(0.18f, 0.14f, 0.11f), 0.08f, 0.35f);
            Material wandMat = GetOrCreateLitMaterial("Mat_ProfessorWand.mat", new Color(0.24f, 0.13f, 0.08f), 0.15f, 0.45f);

            var visual = new GameObject("VisualRoot_SwapMixamoHere").transform;
            visual.SetParent(root.transform, false);

            CreateCylinder("RobeLower", visual, new Vector3(0f, 0.60f, 0f), new Vector3(0.46f, 0.60f, 0.42f), robeMat, withCollider: false);
            CreateCapsule("RobeUpper", visual, new Vector3(0f, 1.15f, 0f), new Vector3(0.40f, 0.34f, 0.30f), robeMat, withCollider: false);
            CreateCylinder("HouseScarf", visual, new Vector3(0f, 1.40f, 0f), new Vector3(0.32f, 0.06f, 0.30f), scarfMat, withCollider: false);
            CreateSphere("Head", visual, new Vector3(0f, 1.58f, 0f), new Vector3(0.24f, 0.27f, 0.24f), skinMat, withCollider: false);
            CreateSphere("HairCap", visual, new Vector3(0f, 1.64f, -0.02f), new Vector3(0.26f, 0.18f, 0.26f), hairMat, withCollider: false);

            // Casting Arm + Wand + WandTipPoint
            var castArm = CreateCapsule("Arm_WandRight", visual, new Vector3(0.26f, 1.18f, 0.22f), new Vector3(0.11f, 0.24f, 0.11f), robeMat, withCollider: false);
            castArm.transform.localRotation = Quaternion.Euler(78f, 0f, -6f);

            if (!TryAttachNormalizedGlbProp(
                    GlbProfessorWand, visual, "StudentWand_AIModel",
                    targetMaxSize: 0.36f, desiredLongestAxis: Vector3.forward,
                    localOffset: new Vector3(0.26f, 1.24f, 0.56f), extraEulerOffset: Vector3.zero))
            {
                var wand = CreateCylinder("StudentWand", visual, new Vector3(0.26f, 1.24f, 0.54f), new Vector3(0.022f, 0.20f, 0.022f), wandMat, withCollider: false);
                wand.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }

            var wandTip = new GameObject("WandTipPoint").transform;
            wandTip.SetParent(root.transform, false);
            wandTip.localPosition = new Vector3(0.26f, 1.24f, 0.76f);
            wandTipOut = wandTip;

            return rig;
        }

        private static NpcDirectorRig CreateWhiteboxBroomRival(string name, Transform parent, Vector3 pos, Quaternion rot, Transform playerHead)
        {
            NpcDirectorRig rig = CreateWhiteboxStudent(name, parent, pos, rot, playerHead, new Color(0.14f, 0.56f, 0.28f), out _, blondHair: true);

            Material woodMat = GetOrCreateLitMaterial("Mat_AntiqueWood.mat", new Color(0.30f, 0.19f, 0.11f), 0.05f, 0.32f);
            Material bristleMat = GetOrCreateLitMaterial("Mat_BroomBristles.mat", new Color(0.66f, 0.52f, 0.28f), 0.02f, 0.20f);

            var broomRoot = new GameObject("RidingBroomstick").transform;
            broomRoot.SetParent(rig.transform, false);
            broomRoot.localPosition = new Vector3(0f, 0.55f, 0f);

            if (!TryAttachNormalizedGlbProp(
                    GlbMagicBroom, broomRoot, "MagicBroom_AIModel",
                    targetMaxSize: 1.55f, desiredLongestAxis: Vector3.forward,
                    localOffset: new Vector3(0f, 0f, -0.15f), extraEulerOffset: Vector3.zero))
            {
                var shaft = CreateCylinder("BroomShaft", broomRoot, new Vector3(0f, 0f, 0.1f), new Vector3(0.06f, 1.1f, 0.06f), woodMat, withCollider: false);
                shaft.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var bristles = CreateCylinder("BroomTail", broomRoot, new Vector3(0f, 0f, -1.12f), new Vector3(0.26f, 0.32f, 0.26f), bristleMat, withCollider: false);
                bristles.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }

            return rig;
        }

        private static void BuildWizardHatGeometry(Transform parent, Material hatMat, Material bandMat)
        {
            CreateCylinder("HatBrim", parent, new Vector3(0f, 0.02f, 0f), new Vector3(0.54f, 0.02f, 0.54f), hatMat);
            CreateCylinder("HatBand", parent, new Vector3(0f, 0.07f, 0f), new Vector3(0.30f, 0.04f, 0.30f), bandMat, withCollider: false);
            CreateCylinder("HatCone_Low", parent, new Vector3(0f, 0.17f, 0f), new Vector3(0.26f, 0.11f, 0.26f), hatMat, withCollider: false);
            CreateCylinder("HatCone_Mid", parent, new Vector3(0f, 0.33f, -0.02f), new Vector3(0.16f, 0.10f, 0.16f), hatMat, withCollider: false);
            var tip = CreateCylinder("HatCone_Tip", parent, new Vector3(0f, 0.46f, -0.06f), new Vector3(0.07f, 0.09f, 0.07f), hatMat, withCollider: false);
            tip.transform.localRotation = Quaternion.Euler(-18f, 0f, 0f);
        }

        private static void BuildWoodenDeskGeometry(Transform parent, Material woodMat, Material brassMat)
        {
            CreateBox("DeskTop", parent, new Vector3(0f, 0.78f, 0f), new Vector3(1.10f, 0.08f, 0.64f), woodMat);
            CreateBox("DeskDrawer", parent, new Vector3(0f, 0.66f, 0f), new Vector3(0.94f, 0.16f, 0.52f), woodMat, withCollider: false);
            CreateBox("DeskHandle", parent, new Vector3(0f, 0.66f, -0.27f), new Vector3(0.16f, 0.03f, 0.03f), brassMat, withCollider: false);
            CreateBox("Leg_FL", parent, new Vector3(-0.46f, 0.37f, -0.24f), new Vector3(0.07f, 0.74f, 0.07f), woodMat, withCollider: false);
            CreateBox("Leg_FR", parent, new Vector3(0.46f, 0.37f, -0.24f), new Vector3(0.07f, 0.74f, 0.07f), woodMat, withCollider: false);
            CreateBox("Leg_BL", parent, new Vector3(-0.46f, 0.37f, 0.24f), new Vector3(0.07f, 0.74f, 0.07f), woodMat, withCollider: false);
            CreateBox("Leg_BR", parent, new Vector3(0.46f, 0.37f, 0.24f), new Vector3(0.07f, 0.74f, 0.07f), woodMat, withCollider: false);
        }

        private static void BuildXuanIronSwordGeometry(Transform parent, Material ironMat, Material qiMat, Material brassMat)
        {
            // Wide Xuan-Iron Taoist Flying Sword oriented along +Z
            CreateBox("SwordBladeMain", parent, new Vector3(0f, 0f, 0.22f), new Vector3(0.24f, 0.025f, 1.55f), ironMat, withCollider: false);
            CreateBox("SwordQiFuller", parent, new Vector3(0f, 0.016f, 0.24f), new Vector3(0.055f, 0.012f, 1.38f), qiMat, withCollider: false);
            var tip = CreateBox("SwordTip", parent, new Vector3(0f, 0f, 1.06f), new Vector3(0.17f, 0.024f, 0.17f), ironMat, withCollider: false);
            tip.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            CreateBox("SwordGuard", parent, new Vector3(0f, 0f, -0.58f), new Vector3(0.46f, 0.065f, 0.09f), brassMat, withCollider: false);
            var hilt = CreateCylinder("SwordHilt", parent, new Vector3(0f, 0f, -0.82f), new Vector3(0.065f, 0.22f, 0.065f), brassMat, withCollider: false);
            hilt.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }

        private static GameObject CreateBagua3DShieldVisual(string name, Transform parent, Material discMat, Material goldRimMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);

            var disc = CreateCylinder("BaguaCoreDisc", root.transform, Vector3.zero, new Vector3(1.18f, 0.012f, 1.18f), discMat, withCollider: false);
            disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            // 8 Octagonal Frame Segments + 8 Trigram Accent Bars (facing +Z / -Z)
            const int sides = 8;
            float radius = 0.60f;
            float segLen = 2f * radius * Mathf.Tan(Mathf.PI / sides);
            for (int i = 0; i < sides; i++)
            {
                float angleDeg = i * (360f / sides);
                float rad = angleDeg * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Cos(rad) * radius, Mathf.Sin(rad) * radius, 0f);

                var seg = CreateBox($"OctRim_{i}", root.transform, pos, new Vector3(0.045f, segLen + 0.04f, 0.04f), goldRimMat, withCollider: false);
                seg.transform.localRotation = Quaternion.Euler(0f, 0f, angleDeg);

                Vector3 trigramPos = new Vector3(Mathf.Cos(rad) * (radius * 0.72f), Mathf.Sin(rad) * (radius * 0.72f), -0.015f);
                var tri = CreateBox($"Trigram_{i}", root.transform, trigramPos, new Vector3(0.03f, 0.16f, 0.018f), goldRimMat, withCollider: false);
                tri.transform.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
            }

            CreateSphere("TaijiCenterOrb", root.transform, Vector3.zero, new Vector3(0.18f, 0.18f, 0.06f), goldRimMat, withCollider: false);
            return root;
        }

        private static GameObject CreateBaguaGroundReticle(string name, Transform parent, Material discMat, Material rimMat, float radius)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);

            CreateCylinder("GroundDisc", root.transform, Vector3.zero, new Vector3(radius * 2f, 0.01f, radius * 2f), discMat, withCollider: false);

            const int sides = 8;
            float segLen = 2f * radius * Mathf.Tan(Mathf.PI / sides);
            for (int i = 0; i < sides; i++)
            {
                float angleDeg = i * (360f / sides);
                float rad = angleDeg * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Cos(rad) * radius, 0.02f, Mathf.Sin(rad) * radius);
                var seg = CreateBox($"GroundRim_{i}", root.transform, pos, new Vector3(0.05f, 0.03f, segLen + 0.04f), rimMat, withCollider: false);
                seg.transform.localRotation = Quaternion.Euler(0f, -angleDeg, 0f);
            }
            return root;
        }

        // =====================================================================
        // Prefab Generators (Level 2 Projectiles & Thunder VFX)
        // =====================================================================

        private static GameObject EnsureTalismanProjectilePrefab(GameObject impactVfxPrefab)
        {
            EnsureOutputFolders();
            var temp = new GameObject("TalismanProjectile");

            Material talismanMat = GetOrCreateLitMaterial("Mat_TaoistTalismanPaper.mat", new Color(1f, 0.84f, 0.18f), 0.15f, 0.45f, new Color(1f, 0.68f, 0.10f) * 2.1f);
            Material runeInkMat = GetOrCreateLitMaterial("Mat_TalismanRedInk.mat", new Color(0.86f, 0.12f, 0.08f), 0.1f, 0.4f, new Color(0.95f, 0.18f, 0.08f) * 1.6f);

            CreateBox("PaperBody", temp.transform, Vector3.zero, new Vector3(0.14f, 0.28f, 0.014f), talismanMat, withCollider: false);
            CreateBox("RuneStripe", temp.transform, new Vector3(0f, 0f, -0.009f), new Vector3(0.045f, 0.20f, 0.008f), runeInkMat, withCollider: false);

            var col = temp.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(0.24f, 0.34f, 0.24f);

            var rb = temp.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = true;

            CreateLoopingParticleSystem("TalismanSparkTrail", temp.transform, Vector3.zero,
                new Color(1f, 0.82f, 0.22f, 0.95f), rateOverTime: 45f, startSpeed: 0.6f, startSize: 0.06f, lifetime: 0.45f, radius: 0.08f, playOnAwake: true);

            var proj = temp.AddComponent<SpellProjectile>();
            proj.isTaoistTalisman = true;
            proj.speed = 11f;
            proj.homingStrength = 5f;
            proj.lifeTime = 5f;
            proj.impactVfxPrefab = impactVfxPrefab;

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, PrefabTalismanPath);
            UnityEngine.Object.DestroyImmediate(temp);
            return prefab;
        }

        private static GameObject EnsureWesternSpellProjectilePrefab(GameObject impactVfxPrefab)
        {
            EnsureOutputFolders();
            var temp = new GameObject("WesternSpellProjectile");

            Material spellCoreMat = GetOrCreateLitMaterial("Mat_WesternSpellCore.mat", new Color(1f, 0.18f, 0.12f), 0.2f, 0.8f, new Color(1f, 0.15f, 0.10f) * 3.2f);
            CreateSphere("SpellOrb", temp.transform, Vector3.zero, Vector3.one * 0.24f, spellCoreMat, withCollider: false);

            var col = temp.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.22f;

            var rb = temp.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = true;

            CreateLoopingParticleSystem("WesternSpellTrail", temp.transform, Vector3.zero,
                new Color(1f, 0.24f, 0.14f, 0.94f), rateOverTime: 55f, startSpeed: 0.8f, startSize: 0.08f, lifetime: 0.42f, radius: 0.12f, playOnAwake: true);

            var proj = temp.AddComponent<SpellProjectile>();
            proj.isTaoistTalisman = false;
            proj.speed = 3.2f;
            proj.homingStrength = 0f;
            proj.lifeTime = 6f;
            proj.impactVfxPrefab = impactVfxPrefab;

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, PrefabWesternSpellPath);
            UnityEngine.Object.DestroyImmediate(temp);
            return prefab;
        }

        private static GameObject EnsureThunderBreakVfxPrefab()
        {
            EnsureOutputFolders();
            var temp = new GameObject("ThunderBreakVfx");

            CreateBurstParticleSystem("ThunderBurstSparks", temp.transform, Vector3.zero,
                new Color(0.76f, 0.62f, 1f, 1f), burstCount: 95, startSpeed: 7.5f, startSize: 0.15f, lifetime: 0.95f, radius: 0.35f, playOnAwake: true);
            CreateBurstParticleSystem("GoldShockwaveRing", temp.transform, Vector3.zero,
                new Color(1f, 0.92f, 0.52f, 0.95f), burstCount: 40, startSpeed: 4.8f, startSize: 0.22f, lifetime: 0.65f, radius: 0.20f, playOnAwake: true);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, PrefabThunderBreakPath);
            UnityEngine.Object.DestroyImmediate(temp);
            return prefab;
        }

        private static GameObject EnsureSkyThunderBoltPrefab()
        {
            EnsureOutputFolders();
            var temp = new GameObject("SkyThunderBolt");

            Material boltMat = GetOrCreateLitMaterial("Mat_SkyLightningBolt.mat", new Color(0.88f, 0.84f, 1f), 0.1f, 0.9f, new Color(0.72f, 0.64f, 1f) * 4.5f);
            CreateCylinder("MainLightningColumn", temp.transform, new Vector3(0f, 6.5f, 0f), new Vector3(0.28f, 6.5f, 0.28f), boltMat, withCollider: false);
            var branchA = CreateCylinder("BoltBranchA", temp.transform, new Vector3(0.35f, 4.2f, 0.15f), new Vector3(0.10f, 2.4f, 0.10f), boltMat, withCollider: false);
            branchA.transform.localRotation = Quaternion.Euler(14f, 0f, -22f);
            var branchB = CreateCylinder("BoltBranchB", temp.transform, new Vector3(-0.32f, 3.0f, -0.12f), new Vector3(0.10f, 2.1f, 0.10f), boltMat, withCollider: false);
            branchB.transform.localRotation = Quaternion.Euler(-12f, 0f, 25f);

            CreateBurstParticleSystem("GroundImpactSparks", temp.transform, new Vector3(0f, 0.25f, 0f),
                new Color(0.74f, 0.72f, 1f, 1f), burstCount: 110, startSpeed: 8.5f, startSize: 0.16f, lifetime: 1.0f, radius: 0.45f, playOnAwake: true);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, PrefabSkyThunderBoltPath);
            UnityEngine.Object.DestroyImmediate(temp);
            return prefab;
        }

        // =====================================================================
        // Spline, glTF, Skybox, Particle & Material Utilities
        // =====================================================================

        private static SplineContainer CreateSmoothSpline(string name, Transform parent, Vector3[] worldPoints)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var container = go.AddComponent<SplineContainer>();
            Spline spline = container.Spline;
            spline.Clear();
            spline.Closed = false;

            for (int i = 0; i < worldPoints.Length; i++)
            {
                Vector3 p = worldPoints[i];
                spline.Add(new BezierKnot(new float3(p.x, p.y, p.z)), TangentMode.AutoSmooth);
            }
            return container;
        }

        private static GameObject InstantiateGltfOrFallback(
            string name, string gltfAssetPath, Transform parent,
            Vector3 localPos, Quaternion localRot, Vector3 localScale,
            Action<Transform> fallbackBuilder)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(gltfAssetPath);
            if (prefab == null && File.Exists(Path.Combine(Directory.GetCurrentDirectory(), gltfAssetPath)))
            {
                AssetDatabase.ImportAsset(gltfAssetPath, ImportAssetOptions.ForceUpdate);
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(gltfAssetPath);
            }

            if (prefab != null)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                if (inst == null) inst = UnityEngine.Object.Instantiate(prefab, parent);
                inst.name = name;
                inst.transform.localPosition = localPos;
                inst.transform.localRotation = localRot;
                inst.transform.localScale = localScale;
                return inst;
            }

            var fallbackRoot = new GameObject(name + "_Fallback");
            fallbackRoot.transform.SetParent(parent, false);
            fallbackRoot.transform.localPosition = localPos;
            fallbackRoot.transform.localRotation = localRot;
            fallbackRoot.transform.localScale = localScale;
            fallbackBuilder?.Invoke(fallbackRoot.transform);
            return fallbackRoot;
        }

        /// <summary>
        /// 自动加载、对齐轴向、归一化尺寸并居中（或底面居中）混元 3D 导出的 .glb 道具模型，
        /// 移除视觉网格上的多余碰撞体以防干扰裸手触发器；若文件尚未到位或未完成 glTFast 导入则返回 false 走白盒降级。
        /// </summary>
        private static bool TryAttachNormalizedGlbProp(
            string assetPath,
            Transform parent,
            string childName,
            float targetMaxSize,
            Vector3 desiredLongestAxis,
            Vector3 localOffset,
            Vector3 extraEulerOffset,
            bool alignBottomToOffset = false,
            bool flattenSecondaryAxisToX = false)
        {
            if (string.IsNullOrEmpty(assetPath)) return false;

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null && File.Exists(Path.Combine(Directory.GetCurrentDirectory(), assetPath)))
            {
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            }
            if (prefab == null) return false;

            // Measure & normalize in identity world space so parent rotation/scale never skews Renderer.bounds.
            // Keep an intermediate normPivot so glTFast's root transform on `inst` is never clobbered.
            var wrapper = new GameObject(childName);
            wrapper.transform.position = Vector3.zero;
            wrapper.transform.rotation = Quaternion.identity;
            wrapper.transform.localScale = Vector3.one;

            var normPivot = new GameObject("NormalizedPivot");
            normPivot.transform.SetParent(wrapper.transform, false);
            normPivot.transform.localPosition = Vector3.zero;
            normPivot.transform.localRotation = Quaternion.identity;
            normPivot.transform.localScale = Vector3.one;

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, normPivot.transform);
            if (inst == null) inst = UnityEngine.Object.Instantiate(prefab, normPivot.transform);

            // Remove stray colliders on visual mesh so bare-hand triggers & spline movement stay clean
            foreach (var col in inst.GetComponentsInChildren<Collider>(true))
            {
                UnityEngine.Object.DestroyImmediate(col);
            }

            if (!TryComputeCombinedBounds(inst, out Bounds bounds))
            {
                UnityEngine.Object.DestroyImmediate(wrapper);
                return false;
            }

            // 1. Align longest axis (e.g. sword/broom/wand -> +Z) + apply optional extra Euler offset
            Quaternion alignRot = Quaternion.identity;
            if (desiredLongestAxis.sqrMagnitude > 0.001f)
            {
                Vector3 sz = bounds.size;
                Vector3 longestAxis = (sz.x >= sz.y && sz.x >= sz.z)
                    ? Vector3.right
                    : (sz.y >= sz.x && sz.y >= sz.z ? Vector3.up : Vector3.forward);
                alignRot = Quaternion.FromToRotation(longestAxis, desiredLongestAxis.normalized);
            }

            Quaternion totalRot = Quaternion.Euler(extraEulerOffset) * alignRot;
            if (totalRot != Quaternion.identity)
            {
                normPivot.transform.rotation = totalRot * normPivot.transform.rotation;
                TryComputeCombinedBounds(inst, out bounds);
            }

            // Optional roll flattening for flying sword so wide blade lies flat horizontally in XZ
            if (flattenSecondaryAxisToX && bounds.size.y > bounds.size.x * 1.15f)
            {
                normPivot.transform.rotation = Quaternion.Euler(0f, 0f, 90f) * normPivot.transform.rotation;
                TryComputeCombinedBounds(inst, out bounds);
            }

            // 2. Uniformly scale so largest dimension matches targetMaxSize
            float maxDim = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            if (maxDim > 0.0001f && targetMaxSize > 0.0001f)
            {
                float scaleFactor = targetMaxSize / maxDim;
                normPivot.transform.localScale *= scaleFactor;
                TryComputeCombinedBounds(inst, out bounds);
            }

            // 3. Recenter bounds center (or bottom-center for hats) onto wrapper origin
            Vector3 pivotOffset = alignBottomToOffset
                ? new Vector3(bounds.center.x, bounds.min.y, bounds.center.z)
                : bounds.center;
            normPivot.transform.position -= pivotOffset;

            // 4. Parent under target transform at exact localOffset
            wrapper.transform.SetParent(parent, false);
            wrapper.transform.localPosition = localOffset;
            wrapper.transform.localRotation = Quaternion.identity;
            wrapper.transform.localScale = Vector3.one;
            return true;
        }

        private static bool TryComputeCombinedBounds(GameObject root, out Bounds combined)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            bool hasAny = false;
            combined = new Bounds(root.transform.position, Vector3.zero);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                if (!hasAny)
                {
                    combined = renderers[i].bounds;
                    hasAny = true;
                }
                else
                {
                    combined.Encapsulate(renderers[i].bounds);
                }
            }
            return hasAny;
        }

        private static void ApplyHdriSkybox(string hdriAssetPath, string materialFileName, Color fallbackTint, float exposure)
        {
            EnsureOutputFolders();
            string matPath = MaterialsDir + "/" + materialFileName;

            Texture2D panoTex = AssetDatabase.LoadAssetAtPath<Texture2D>(hdriAssetPath);
            Cubemap cubeTex = panoTex == null ? AssetDatabase.LoadAssetAtPath<Cubemap>(hdriAssetPath) : null;

            Shader skyShader = null;
            if (panoTex != null)
            {
                skyShader = Shader.Find("Skybox/Panoramic");
            }
            else if (cubeTex != null)
            {
                skyShader = Shader.Find("Skybox/Cubemap");
            }

            if (skyShader == null)
            {
                skyShader = Shader.Find("Skybox/Procedural") ?? Shader.Find("Universal Render Pipeline/Unlit");
            }

            Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (skyMat == null)
            {
                skyMat = new Material(skyShader);
                AssetDatabase.CreateAsset(skyMat, matPath);
            }
            else if (skyMat.shader != skyShader)
            {
                skyMat.shader = skyShader;
            }

            if (panoTex != null && skyMat.HasProperty("_MainTex"))
            {
                skyMat.SetTexture("_MainTex", panoTex);
            }
            else if (cubeTex != null && skyMat.HasProperty("_Tex"))
            {
                skyMat.SetTexture("_Tex", cubeTex);
            }

            if (skyMat.HasProperty("_Exposure")) skyMat.SetFloat("_Exposure", exposure);
            if (skyMat.HasProperty("_Tint")) skyMat.SetColor("_Tint", Color.white);
            if (skyMat.HasProperty("_SkyTint")) skyMat.SetColor("_SkyTint", fallbackTint);

            EditorUtility.SetDirty(skyMat);
            RenderSettings.skybox = skyMat;
        }

        private static Material GetOrCreateLitMaterial(string fileName, Color baseColor, float metallic = 0.05f, float smoothness = 0.35f, Color? emission = null)
        {
            EnsureOutputFolders();
            string matPath = MaterialsDir + "/" + fileName;
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);

            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                            ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                            ?? Shader.Find("Standard");

            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

            if (emission.HasValue && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// 创建或更新绑定 2K PBR 贴图（BaseMap + NormalMap + 由 Roughness 自动转换的 URP MetallicSmoothnessMap）的 URP Lit 材质；
        /// 若贴图尚未就位则自动优雅降级为纯色 fallbackColor，确保零报错。
        /// </summary>
        private static Material GetOrCreatePbrLitMaterial(
            string fileName,
            string diffAssetPath,
            string normalAssetPath,
            string roughAssetPath,
            Color texturedTint,
            Color fallbackColor,
            Vector2 tiling,
            float bumpScale = 1.0f,
            float metallic = 0.04f,
            float smoothnessScale = 0.65f,
            float fallbackSmoothness = 0.30f)
        {
            Texture2D diffTex = LoadPbrTexture(diffAssetPath, isNormalMap: false, isLinearData: false);
            Texture2D normalTex = LoadPbrTexture(normalAssetPath, isNormalMap: true, isLinearData: true);
            Texture2D metSmoothTex = GetOrCreateUrpMetallicSmoothnessMap(roughAssetPath, metallic);

            Color finalColor = diffTex != null ? texturedTint : fallbackColor;
            float finalSmoothness = metSmoothTex != null ? smoothnessScale : fallbackSmoothness;
            Material mat = GetOrCreateLitMaterial(fileName, finalColor, metallic, finalSmoothness);

            if (diffTex != null)
            {
                if (mat.HasProperty("_BaseMap"))
                {
                    mat.SetTexture("_BaseMap", diffTex);
                    mat.SetTextureScale("_BaseMap", tiling);
                }
                if (mat.HasProperty("_MainTex"))
                {
                    mat.SetTexture("_MainTex", diffTex);
                    mat.SetTextureScale("_MainTex", tiling);
                }
                mat.mainTextureScale = tiling;
            }

            if (normalTex != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normalTex);
                mat.SetTextureScale("_BumpMap", tiling);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }

            if (metSmoothTex != null && mat.HasProperty("_MetallicGlossMap"))
            {
                mat.SetTexture("_MetallicGlossMap", metSmoothTex);
                mat.SetTextureScale("_MetallicGlossMap", tiling);
                if (mat.HasProperty("_SmoothnessTextureChannel")) mat.SetFloat("_SmoothnessTextureChannel", 0f);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothnessScale);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D LoadPbrTexture(string assetPath, bool isNormalMap, bool isLinearData)
        {
            if (string.IsNullOrEmpty(assetPath)) return null;
            string fullPath = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
            if (!File.Exists(fullPath)) return null;

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (tex == null)
            {
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
                tex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            }

            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                bool dirty = false;
                TextureImporterType desiredType = isNormalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (importer.textureType != desiredType)
                {
                    importer.textureType = desiredType;
                    dirty = true;
                }
                if (!isNormalMap && importer.sRGBTexture == isLinearData)
                {
                    importer.sRGBTexture = !isLinearData;
                    dirty = true;
                }
                if (importer.wrapMode != TextureWrapMode.Repeat)
                {
                    importer.wrapMode = TextureWrapMode.Repeat;
                    dirty = true;
                }
                if (importer.anisoLevel < 8)
                {
                    importer.anisoLevel = 8;
                    dirty = true;
                }
                if (importer.maxTextureSize < 2048)
                {
                    importer.maxTextureSize = 2048;
                    dirty = true;
                }
                if (dirty)
                {
                    importer.SaveAndReimport();
                    tex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
                }
            }

            return tex;
        }

        /// <summary>
        /// 将 Poly Haven 的灰度 Roughness 贴图转换为 Unity URP Lit 标准 _MetallicGlossMap
        /// （RGB = Metallic 常数, Alpha = 1 - Roughness 即 Smoothness），缓存到 GeneratedMaterials 目录避免重复烘焙。
        /// </summary>
        private static Texture2D GetOrCreateUrpMetallicSmoothnessMap(string roughAssetPath, float metallicScalar)
        {
            if (string.IsNullOrEmpty(roughAssetPath)) return null;
            string fullRoughPath = Path.Combine(Directory.GetCurrentDirectory(), roughAssetPath);
            if (!File.Exists(fullRoughPath)) return null;

            EnsureOutputFolders();
            string baseName = Path.GetFileNameWithoutExtension(roughAssetPath);
            string cachedAssetPath = $"{MaterialsDir}/Tex_{baseName}_URPMetSmooth.png";
            string cachedFullPath = Path.Combine(Directory.GetCurrentDirectory(), cachedAssetPath);

            if (!File.Exists(cachedFullPath))
            {
                try
                {
                    byte[] rawBytes = File.ReadAllBytes(fullRoughPath);
                    var srcTex = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
                    if (ImageConversion.LoadImage(srcTex, rawBytes, false))
                    {
                        Color32[] pixels = srcTex.GetPixels32();
                        byte metalByte = (byte)Mathf.Clamp(Mathf.RoundToInt(metallicScalar * 255f), 0, 255);
                        for (int i = 0; i < pixels.Length; i++)
                        {
                            byte rough = pixels[i].r;
                            byte smoothness = (byte)(255 - rough);
                            pixels[i] = new Color32(metalByte, metalByte, metalByte, smoothness);
                        }
                        srcTex.SetPixels32(pixels);
                        srcTex.Apply(false, false);
                        byte[] pngBytes = ImageConversion.EncodeToPNG(srcTex);
                        File.WriteAllBytes(cachedFullPath, pngBytes);
                    }
                    UnityEngine.Object.DestroyImmediate(srcTex);
                    AssetDatabase.ImportAsset(cachedAssetPath, ImportAssetOptions.ForceUpdate);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[TaoistV3SceneBuilder] Roughness 转换 URP Smoothness 贴图失败 ({roughAssetPath}): {ex.Message}");
                    return null;
                }
            }

            Texture2D result = LoadPbrTexture(cachedAssetPath, isNormalMap: false, isLinearData: true);
            var importer = AssetImporter.GetAtPath(cachedAssetPath) as TextureImporter;
            if (importer != null && importer.alphaIsTransparency)
            {
                importer.alphaIsTransparency = false;
                importer.SaveAndReimport();
                result = AssetDatabase.LoadAssetAtPath<Texture2D>(cachedAssetPath);
            }
            return result;
        }

        private static Material GetOrCreateTransparentEmissiveMaterial(string fileName, Color baseColor, Color emissionColor)
        {
            EnsureOutputFolders();
            string matPath = MaterialsDir + "/" + fileName;
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);

            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                            ?? Shader.Find("Universal Render Pipeline/Unlit")
                            ?? Shader.Find("Sprites/Default");

            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emissionColor);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GetOrCreateParticleMaterial(string fileName, Color color)
        {
            EnsureOutputFolders();
            string matPath = MaterialsDir + "/" + fileName;
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                            ?? Shader.Find("Universal Render Pipeline/Unlit")
                            ?? Shader.Find("Sprites/Default");

            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive glow
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static ParticleSystem CreateBurstParticleSystem(
            string name, Transform parent, Vector3 localPos, Color color,
            short burstCount, float startSpeed, float startSize, float lifetime, float radius, bool playOnAwake = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.playOnAwake = playOnAwake;
            main.loop = false;
            main.duration = Mathf.Max(0.5f, lifetime);
            main.startLifetime = lifetime;
            main.startSpeed = startSpeed;
            main.startSize = startSize;
            main.startColor = color;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, burstCount) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = GetOrCreateParticleMaterial($"Mat_Vfx_{name}.mat", color);
            return ps;
        }

        private static ParticleSystem CreateLoopingParticleSystem(
            string name, Transform parent, Vector3 localPos, Color color,
            float rateOverTime, float startSpeed, float startSize, float lifetime, float radius, bool playOnAwake = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.playOnAwake = playOnAwake;
            main.loop = true;
            main.startLifetime = lifetime;
            main.startSpeed = startSpeed;
            main.startSize = startSize;
            main.startColor = color;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = rateOverTime;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = GetOrCreateParticleMaterial($"Mat_Vfx_{name}.mat", color);
            return ps;
        }

        // =====================================================================
        // Primitives, Lights & SerializedObject Helpers
        // =====================================================================

        private static GameObject CreateBox(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool withCollider = true)
        {
            return CreatePrimitive(PrimitiveType.Cube, name, parent, localPos, scale, mat, withCollider);
        }

        private static GameObject CreateSphere(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool withCollider = true)
        {
            return CreatePrimitive(PrimitiveType.Sphere, name, parent, localPos, scale, mat, withCollider);
        }

        private static GameObject CreateCylinder(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool withCollider = true)
        {
            return CreatePrimitive(PrimitiveType.Cylinder, name, parent, localPos, scale, mat, withCollider);
        }

        private static GameObject CreateCapsule(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool withCollider = true)
        {
            return CreatePrimitive(PrimitiveType.Capsule, name, parent, localPos, scale, mat, withCollider);
        }

        private static GameObject CreatePrimitive(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool withCollider)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (!withCollider)
            {
                var col = go.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.DestroyImmediate(col);
            }
            var r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return go;
        }

        private static Light CreateDirectionalLight(string name, Transform parent, Vector3 eulerAngles, Color color, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.Euler(eulerAngles);
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = color;
            l.intensity = intensity;
            l.shadows = LightShadows.Soft;
            return l;
        }

        private static Light CreatePointLight(string name, Transform parent, Vector3 localPos, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        private static void ConfigureIconicItemElement(
            SerializedProperty elem, string itemName, Transform itemTransform,
            Transform snapTargetOverride, GameObject ghostOutlineVisual,
            float levitateHeight, float snapRadius)
        {
            RequireRelative(elem, "itemName").stringValue = itemName;
            RequireRelative(elem, "itemTransform").objectReferenceValue = itemTransform;
            RequireRelative(elem, "snapTargetOverride").objectReferenceValue = snapTargetOverride;
            RequireRelative(elem, "ghostOutlineVisual").objectReferenceValue = ghostOutlineVisual;
            RequireRelative(elem, "levitateHeight").floatValue = levitateHeight;
            RequireRelative(elem, "snapRadius").floatValue = snapRadius;
        }

        private static SerializedProperty RequireProperty(SerializedObject so, string propName)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop == null)
            {
                Debug.LogError($"[TaoistV3SceneBuilder] 找不到序列化字段 '{propName}' (目标类型: {so.targetObject.GetType().FullName})");
            }
            return prop;
        }

        private static SerializedProperty RequireRelative(SerializedProperty parent, string propName)
        {
            SerializedProperty prop = parent.FindPropertyRelative(propName);
            if (prop == null)
            {
                Debug.LogError($"[TaoistV3SceneBuilder] 找不到子序列化字段 '{propName}' (父属性: {parent.propertyPath})");
            }
            return prop;
        }

        private static void SetObjRef(SerializedObject so, string propName, UnityEngine.Object value)
        {
            var prop = RequireProperty(so, propName);
            if (prop != null) prop.objectReferenceValue = value;
        }

        private static void SetBool(SerializedObject so, string propName, bool value)
        {
            var prop = RequireProperty(so, propName);
            if (prop != null) prop.boolValue = value;
        }

        private static void SetFloat(SerializedObject so, string propName, float value)
        {
            var prop = RequireProperty(so, propName);
            if (prop != null) prop.floatValue = value;
        }

        private static void SetInt(SerializedObject so, string propName, int value)
        {
            var prop = RequireProperty(so, propName);
            if (prop != null) prop.intValue = value;
        }

        private static void SetString(SerializedObject so, string propName, string value)
        {
            var prop = RequireProperty(so, propName);
            if (prop != null) prop.stringValue = value;
        }

        private static void EnsureOutputFolders()
        {
            EnsureFolder(ScenesDir);
            EnsureFolder(PrefabsDir);
            EnsureFolder(MaterialsDir);
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            if (AssetDatabase.IsValidFolder(assetFolderPath)) return;
            string[] parts = assetFolderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }

        private static void RegisterV3ScenesInBuildSettings()
        {
            string[] v3Scenes = { Scene0Path, Scene1Path, Scene2Path, Scene3Path };
            var list = new List<EditorBuildSettingsScene>();
            var added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < v3Scenes.Length; i++)
            {
                if (File.Exists(Path.Combine(Directory.GetCurrentDirectory(), v3Scenes[i])))
                {
                    list.Add(new EditorBuildSettingsScene(v3Scenes[i], true));
                    added.Add(v3Scenes[i]);
                }
            }

            foreach (var existing in EditorBuildSettings.scenes)
            {
                if (!added.Contains(existing.path))
                {
                    bool keepEnabled = !existing.path.EndsWith("SampleScene.unity", StringComparison.OrdinalIgnoreCase);
                    list.Add(new EditorBuildSettingsScene(existing.path, keepEnabled && existing.enabled));
                }
            }

            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
#endif
