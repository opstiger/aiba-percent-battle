using System.IO;
using AiBA.Bootstrap;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AiBA.Content.Editor
{
    /// <summary>
    /// Upgrades UNI-01 TrainingGym with real modern_backstop.fbx and star30.fbx,
    /// builds reusable prefabs, generates CharacterLab.unity (star30 + nvidia23),
    /// and renders muted verification screenshots to artifacts/unity-verify/.
    /// </summary>
    public static class TrainingGymSceneGenerator
    {
        private const string GymScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";
        private const string LabScenePath = "Assets/AiBA/Content/Scenes/CharacterLab.unity";
        private const string MatDir = "Assets/AiBA/Content/Materials";
        private const string PrefabDir = "Assets/AiBA/Content/Prefabs";
        private const string ModelDir = "Assets/AiBA/Content/Models";

        [MenuItem("AiBA/UNI-01/Generate Training Gym & Character Lab")]
        public static void GenerateAllAndVerify()
        {
            ConfigureModelImporters();
            GenerateScene();
            GenerateCharacterLabScene();
            RenderVerificationScreenshots();
        }

        public static void ConfigureModelImporters()
        {
            Directory.CreateDirectory($"{ModelDir}/Textures");
            Directory.CreateDirectory(PrefabDir);

            ConfigureFbx($"{ModelDir}/modern_backstop.fbx", false);
            ConfigureFbx($"{ModelDir}/star30.fbx", true);
            ConfigureFbx($"{ModelDir}/nvidia23.fbx", true);
            AssetDatabase.Refresh();
        }

        private static void ConfigureFbx(string path, bool humanoid)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) return;

            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            importer.animationType = humanoid ? ModelImporterAnimationType.Human : ModelImporterAnimationType.None;
            importer.importAnimation = humanoid;
            importer.ExtractTextures($"{ModelDir}/Textures");
            importer.SaveAndReimport();
        }

        [MenuItem("AiBA/UNI-01/Generate Training Gym Scene")]
        public static void GenerateScene()
        {
            Directory.CreateDirectory("Assets/AiBA/Content/Scenes");
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(PrefabDir);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupIndoorAtmosphere();

            Material mapleMat = CreateCourtMaterial();
            Material wallMat = CreateMat("TrainingGymWall", new Color(0.15f, 0.17f, 0.22f), 0.14f);
            Material trussMat = CreateMat("ArenaTrussDark", new Color(0.11f, 0.12f, 0.15f), 0.35f, 0.4f);
            Material lightBankMat = CreateEmissiveMat("ArenaLightBank", new Color(1f, 0.96f, 0.88f));
            Material darkSteelMat = CreateMat("BackstopSteel", new Color(0.16f, 0.17f, 0.20f), 0.45f, 0.5f);
            Material rimMat = CreateMat("RimOrange", new Color(0xE0 / 255f, 0x48 / 255f, 0x19 / 255f), 0.72f, 0.32f); // Web 0xe04819
            Material netMat = CreateMat("HoopNetWhite", new Color(0.92f, 0.92f, 0.90f), 0.15f);
            Material glassMat = CreateGlassMat("BackboardGlass");
            Material whiteLineMat = CreateMat("BackboardSquareWhite", new Color(0.94f, 0.95f, 0.96f), 0.2f);
            Material ballMat = CreateMat("BasketballLeather", new Color(0.82f, 0.36f, 0.12f), 0.28f);
            Material rackMat = CreateMat("ShootingRackBlue", new Color(0.20f, 0.36f, 0.54f), 0.35f, 0.25f);

            BuildIndoorLights();
            var courtRoot = BuildCourtEnclosure(mapleMat, wallMat, trussMat, lightBankMat);

            // Real modern_backstop.fbx + backboard + shooter's square + torus rim + net
            var hoopRoot = BuildHoopAssembly(courtRoot.transform, darkSteelMat, glassMat, whiteLineMat, rimMat, netMat);

            // Real star30.fbx normalized to 1.84m, facing -Z toward hoop, shoe soles grounded at y=0
            var shooterRoot = InstantiateNormalizedAvatar("star30", $"{ModelDir}/star30.fbx", 1.84f, 0.34f, courtRoot.transform, ballMat);
            shooterRoot.transform.position = TrainingGymConfig.Racks[2].Position;
            shooterRoot.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            SavePrefab(shooterRoot, $"{PrefabDir}/Star30_Avatar.prefab");
            SavePrefab(hoopRoot, $"{PrefabDir}/ModernBackstop.prefab");

            // 5-Ball Shooting Rack positioned cleanly to the shooter's left
            var rackRoot = BuildShootingRack(courtRoot.transform, rackMat, ballMat);
            rackRoot.transform.position = TrainingGymConfig.Racks[2].Position + new Vector3(-0.98f, 0f, -0.15f);

            // Dedicated FlightBasketball driven by RackRushScenePresenter (CTR-01 / UNI-02)
            var flightBall = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flightBall.name = "FlightBasketball";
            flightBall.transform.SetParent(courtRoot.transform, false);
            flightBall.transform.position = new Vector3(0f, 2.60f, -0.96f);
            flightBall.transform.localScale = Vector3.one * (TrainingGymConfig.BallRadius * 2f);
            Object.DestroyImmediate(flightBall.GetComponent<Collider>());
            flightBall.GetComponent<Renderer>().sharedMaterial = ballMat;
            flightBall.SetActive(false);

            var driverGo = new GameObject("RackRushPlaybackDriver");
            driverGo.transform.SetParent(courtRoot.transform, false);
            var presenter = driverGo.AddComponent<RackRushScenePresenter>();
            var shooterProfile = shooterRoot.GetComponent<AvatarBodyProfile>();
            GameObject heldBallGo = shooterProfile != null && shooterProfile.heldBall != null
                ? shooterProfile.heldBall.gameObject
                : null;
            var presenterSo = new SerializedObject(presenter);
            presenterSo.FindProperty("flightBallTransform").objectReferenceValue = flightBall.transform;
            presenterSo.FindProperty("heldBallVisual").objectReferenceValue = heldBallGo;
            presenterSo.FindProperty("ticksPerSecond").intValue = 60;
            presenterSo.ApplyModifiedPropertiesWithoutUndo();

            var replayer = driverGo.AddComponent<RackRushSampleReplayer>();
            var sampleAsset = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/AiBA/Content/Samples/rack-rush-contract-v0.1.0.json");
            var replayerSo = new SerializedObject(replayer);
            replayerSo.FindProperty("presenter").objectReferenceValue = presenter;
            replayerSo.FindProperty("embeddedSampleJson").objectReferenceValue = sampleAsset;
            replayerSo.FindProperty("autoPlayOnStart").boolValue = true;
            replayerSo.ApplyModifiedPropertiesWithoutUndo();

            var adapter = driverGo.AddComponent<RackRushCommandAdapter>();
            var liveDriver = driverGo.AddComponent<TrainingGymRackRushDriver>();
            var liveSo = new SerializedObject(liveDriver);
            liveSo.FindProperty("heldBallVisual").objectReferenceValue = heldBallGo;
            liveSo.FindProperty("seed").longValue = 2024;
            liveSo.ApplyModifiedPropertiesWithoutUndo();

            // Disable sample drivers in the wired production scene so strictly one live rules loop runs
            replayer.enabled = false;
            var sessionDriver = driverGo.AddComponent<RackRushSampleSessionDriver>();
            var driverSo = new SerializedObject(sessionDriver);
            driverSo.FindProperty("presenter").objectReferenceValue = presenter;
            driverSo.FindProperty("sampleReplayer").objectReferenceValue = replayer;
            driverSo.FindProperty("commandAdapter").objectReferenceValue = adapter;
            driverSo.ApplyModifiedPropertiesWithoutUndo();
            sessionDriver.enabled = false;

            // Bind 3D 5-ball rack meshes to live C# RackStock
            var rackStockVisual = rackRoot.AddComponent<BallRackStockVisual>();
            var rackBallObjs = new GameObject[5];
            for (int i = 0; i < 5; i++)
            {
                var child = rackRoot.transform.Find($"RackBall_{i + 1}");
                if (child != null) rackBallObjs[i] = child.gameObject;
            }
            var stockSo = new SerializedObject(rackStockVisual);
            stockSo.FindProperty("liveDriver").objectReferenceValue = liveDriver;
            var arrProp = stockSo.FindProperty("rackBalls");
            arrProp.arraySize = rackBallObjs.Length;
            for (int i = 0; i < rackBallObjs.Length; i++)
                arrProp.GetArrayElementAtIndex(i).objectReferenceValue = rackBallObjs[i];
            stockSo.ApplyModifiedPropertiesWithoutUndo();

            var shooterAnimator = shooterRoot.AddComponent<TrainingGymShooterAnimator>();
            var animatorBinding = new SerializedObject(shooterAnimator);
            animatorBinding.FindProperty("presenter").objectReferenceValue = presenter;
            animatorBinding.ApplyModifiedPropertiesWithoutUndo();
            AddRackRushAssistant(courtRoot.transform, liveDriver, rackBallObjs, rackRoot.transform, ballMat);

            // Camera + Rig + Safe-area HUD wired to TrainingGymRackRushDriver
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.11f, 0.13f, 0.18f, 1f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 120f;

            var rig = camGo.AddComponent<TrainingGymCameraRig>();
            var so = new SerializedObject(rig);
            so.FindProperty("targetCamera").objectReferenceValue = cam;
            so.FindProperty("shooterAnchor").objectReferenceValue = shooterRoot.transform;
            so.FindProperty("ballRackAnchor").objectReferenceValue = rackRoot.transform;
            so.ApplyModifiedPropertiesWithoutUndo();

            var hud = camGo.AddComponent<TrainingGymHudPlaceholder>();
            var hudSo = new SerializedObject(hud);
            hudSo.FindProperty("cameraRig").objectReferenceValue = rig;
            hudSo.FindProperty("presenter").objectReferenceValue = presenter;
            hudSo.FindProperty("commandAdapter").objectReferenceValue = adapter;
            hudSo.FindProperty("liveDriver").objectReferenceValue = liveDriver;
            hudSo.FindProperty("rackStockVisual").objectReferenceValue = rackStockVisual;
            hudSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, GymScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[AiBA][UNI-01] Upgraded and saved {GymScenePath}");
        }

        [MenuItem("AiBA/AVA-Prep/Generate Character Lab Scene")]
        public static void GenerateCharacterLabScene()
        {
            Directory.CreateDirectory("Assets/AiBA/Content/Scenes");
            Directory.CreateDirectory(PrefabDir);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupIndoorAtmosphere();
            BuildIndoorLights();

            Material mapleMat = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/TrainingGymMaple.mat") ?? CreateCourtMaterial();
            Material wallMat = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/TrainingGymWall.mat") ?? CreateMat("TrainingGymWall", new Color(0.15f, 0.17f, 0.22f), 0.14f);
            Material trussMat = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/ArenaTrussDark.mat") ?? CreateMat("ArenaTrussDark", new Color(0.11f, 0.12f, 0.15f), 0.35f, 0.4f);
            Material lightBankMat = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/ArenaLightBank.mat") ?? CreateEmissiveMat("ArenaLightBank", new Color(1f, 0.96f, 0.88f));
            Material ballMat = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/BasketballLeather.mat") ?? CreateMat("BasketballLeather", new Color(0.82f, 0.36f, 0.12f), 0.28f);

            var root = BuildCourtEnclosure(mapleMat, wallMat, trussMat, lightBankMat);

            var star30 = InstantiateNormalizedAvatar("star30", $"{ModelDir}/star30.fbx", 1.84f, 0.34f, root.transform, ballMat);
            star30.transform.position = new Vector3(-0.72f, 0f, -0.8f);
            var profileA = star30.GetComponent<AvatarBodyProfile>();

            var nvidia23 = InstantiateNormalizedAvatar("nvidia23", $"{ModelDir}/nvidia23.fbx", 1.86f, 0.38f, root.transform, ballMat);
            nvidia23.transform.position = new Vector3(0.72f, 0f, -0.8f);
            var profileB = nvidia23.GetComponent<AvatarBodyProfile>();
            SavePrefab(nvidia23, $"{PrefabDir}/Nvidia23_Avatar.prefab");

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.11f, 0.13f, 0.18f, 1f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 120f;
            cam.fieldOfView = 40f;
            cam.transform.position = new Vector3(0f, 1.15f, -4.35f);
            cam.transform.LookAt(new Vector3(0f, 0.98f, -0.8f), Vector3.up);

            var ctrl = camGo.AddComponent<CharacterLabController>();
            var so = new SerializedObject(ctrl);
            so.FindProperty("avatarA").objectReferenceValue = profileA;
            so.FindProperty("avatarB").objectReferenceValue = profileB;
            so.FindProperty("labCamera").objectReferenceValue = cam;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, LabScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[AiBA][AVA-Prep] Generated and saved {LabScenePath}");
        }

        public static void RenderVerificationScreenshots()
        {
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../artifacts/unity-verify"));
            Directory.CreateDirectory(outDir);

            // 1. TrainingGym views (Match landscape, iPhone portrait, Hoop side)
            EditorSceneManager.OpenScene(GymScenePath, OpenSceneMode.Single);
            var cam = Camera.main;
            if (cam != null)
            {
                // Desktop match arc
                cam.fieldOfView = 60f;
                cam.transform.position = new Vector3(0f, 3.05f, 4.35f);
                cam.transform.LookAt(new Vector3(0f, 2.25f, -8.0f), Vector3.up);
                CaptureCamera(cam, 1152, 704, Path.Combine(outDir, "training_gym_match_desktop.png"));

                // iPhone portrait framing
                cam.fieldOfView = 72f;
                cam.transform.position = new Vector3(0f, 3.25f, 4.85f);
                cam.transform.LookAt(new Vector3(0f, 2.35f, -8.0f), Vector3.up);
                CaptureCamera(cam, 430, 932, Path.Combine(outDir, "training_gym_match_iphone.png"));

                // Backstop & hoop side close-up
                cam.fieldOfView = 46f;
                cam.transform.position = new Vector3(4.1f, 2.75f, -6.1f);
                cam.transform.LookAt(new Vector3(0f, 2.65f, -8.4f), Vector3.up);
                CaptureCamera(cam, 1152, 704, Path.Combine(outDir, "training_gym_hoop_side.png"));
            }

            // 2. CharacterLab views (Front dual-body facing camera + Side full-body)
            EditorSceneManager.OpenScene(LabScenePath, OpenSceneMode.Single);
            var labCam = Camera.main;
            if (labCam != null)
            {
                labCam.fieldOfView = 38f;
                // Characters face +Z in CharacterLab, so front camera sits at +Z looking toward -Z
                labCam.transform.position = new Vector3(0f, 1.08f, 2.75f);
                labCam.transform.LookAt(new Vector3(0f, 0.95f, -0.8f), Vector3.up);
                CaptureCamera(labCam, 1152, 704, Path.Combine(outDir, "character_lab_dual_front.png"));

                labCam.fieldOfView = 40f;
                labCam.transform.position = new Vector3(3.6f, 1.02f, -0.8f);
                labCam.transform.LookAt(new Vector3(0f, 0.95f, -0.8f), Vector3.up);
                CaptureCamera(labCam, 1152, 704, Path.Combine(outDir, "character_lab_dual_side.png"));
            }

            Debug.Log($"[AiBA][Verify] Rendered Unity screenshots to {outDir}");
        }

        private static void CaptureCamera(Camera cam, int w, int h, string filePath)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                File.WriteAllBytes(filePath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                rt.Release();
                Object.DestroyImmediate(rt);
            }
        }

        private static void SetupIndoorAtmosphere()
        {
            // Wave2 / Web core.js: Fog(0x0c0e1a, 22, 96) boot baseline before venue override.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0x0c / 255f, 0x0e / 255f, 0x1a / 255f, 1f);
            RenderSettings.fogStartDistance = 22f;
            RenderSettings.fogEndDistance = 96f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.36f, 0.40f, 0.48f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.28f, 0.26f, 0.24f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.20f, 0.17f, 0.14f, 1f);
        }

        private static void BuildIndoorLights()
        {
            var keyLightGo = new GameObject("OverheadKeyLight");
            var keyLight = keyLightGo.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.color = new Color(1.0f, 0.92f, 0.82f);
            keyLight.intensity = 0.82f;
            keyLight.shadows = LightShadows.None;
            keyLightGo.transform.rotation = Quaternion.Euler(52f, -22f, 0f);

            var fillGo = new GameObject("ArenaCoolFillLight");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.60f, 0.70f, 0.90f);
            fill.intensity = 0.35f;
            fill.shadows = LightShadows.None;
            fillGo.transform.rotation = Quaternion.Euler(28f, 155f, 0f);
        }

        private static GameObject BuildCourtEnclosure(Material mapleMat, Material wallMat, Material trussMat, Material lightBankMat)
        {
            var courtRoot = new GameObject("TrainingGymRoot");

            var floor = GameObject.CreatePrimitive(PrimitiveType.Quad);
            floor.name = "MapleCourtFloor";
            floor.transform.SetParent(courtRoot.transform, false);
            floor.transform.position = new Vector3(0f, 0f, TrainingGymConfig.CourtCenterZ);
            floor.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            floor.transform.localScale = new Vector3(TrainingGymConfig.CourtWidth, TrainingGymConfig.CourtLength, 1f);
            floor.GetComponent<Renderer>().sharedMaterial = mapleMat;

            var apron = GameObject.CreatePrimitive(PrimitiveType.Plane);
            apron.name = "GymApronFloor";
            apron.transform.SetParent(courtRoot.transform, false);
            apron.transform.position = new Vector3(0f, -0.01f, TrainingGymConfig.CourtCenterZ);
            apron.transform.localScale = new Vector3(3.4f, 1f, 4.4f);
            apron.GetComponent<Renderer>().sharedMaterial = wallMat;

            // Walls + Lower wall padding band + Overhead steel trusses & light banks
            CreateBox("NorthWall", courtRoot.transform, new Vector3(0f, 5.5f, -13.8f), new Vector3(28f, 11f, 0.4f), wallMat);
            CreateBox("WestWall", courtRoot.transform, new Vector3(-12.5f, 5.5f, 4.5f), new Vector3(0.4f, 11f, 38f), wallMat);
            CreateBox("EastWall", courtRoot.transform, new Vector3(12.5f, 5.5f, 4.5f), new Vector3(0.4f, 11f, 38f), wallMat);
            CreateBox("NorthWallBasePad", courtRoot.transform, new Vector3(0f, 1.15f, -13.5f), new Vector3(18f, 2.3f, 0.18f), trussMat);

            for (int i = 0; i < 4; i++)
            {
                float z = -10.5f + i * 6.5f;
                CreateBox($"RoofTruss_{i}", courtRoot.transform, new Vector3(0f, 9.4f, z), new Vector3(25f, 0.35f, 0.35f), trussMat);
                CreateBox($"LightBankL_{i}", courtRoot.transform, new Vector3(-4.6f, 8.9f, z), new Vector3(2.8f, 0.14f, 0.7f), lightBankMat);
                CreateBox($"LightBankR_{i}", courtRoot.transform, new Vector3(4.6f, 8.9f, z), new Vector3(2.8f, 0.14f, 0.7f), lightBankMat);
            }

            return courtRoot;
        }

        private static GameObject BuildHoopAssembly(Transform parent, Material darkSteelMat, Material glassMat, Material whiteLineMat, Material rimMat, Material netMat)
        {
            var hoopRoot = new GameObject("NearHoopAssembly");
            hoopRoot.transform.SetParent(parent, false);
            Vector3 hc = TrainingGymConfig.HoopCenter;

            // Load real modern_backstop.fbx (origin below backboard, base extends to -Z behind backboard)
            var backstopAsset = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}/modern_backstop.fbx");
            if (backstopAsset != null)
            {
                var bs = (GameObject)PrefabUtility.InstantiatePrefab(backstopAsset);
                bs.name = "ModernBackstopMesh";
                bs.transform.SetParent(hoopRoot.transform, false);
                bs.transform.position = new Vector3(0f, 0f, TrainingGymConfig.BoardZ);
                bs.transform.rotation = Quaternion.identity;
            }
            else
            {
                var fallback = CreateBox("BackstopBaseFallback", hoopRoot.transform, new Vector3(0f, 0.75f, TrainingGymConfig.BoardZ - 1.90f), new Vector3(1.1f, 1.5f, 1.6f), darkSteelMat);
                // Wave2: keep as inactive emergency mesh only — never show in production.
                fallback.SetActive(false);
            }

            // Tempered glass backboard (1.83m x 1.07m) + perimeter frame + shooter's square
            float bbZ = TrainingGymConfig.BoardZ;
            CreateBox("BackboardGlass", hoopRoot.transform, new Vector3(0f, TrainingGymConfig.BoardCenter.y, bbZ), new Vector3(1.83f, 1.07f, 0.04f), glassMat);
            CreateBox("FrameTop", hoopRoot.transform, new Vector3(0f, TrainingGymConfig.BoardCenter.y + 0.54f, bbZ), new Vector3(1.88f, 0.05f, 0.06f), darkSteelMat);
            CreateBox("FrameBottom", hoopRoot.transform, new Vector3(0f, TrainingGymConfig.BoardCenter.y - 0.54f, bbZ), new Vector3(1.88f, 0.06f, 0.06f), darkSteelMat);
            CreateBox("FrameLeft", hoopRoot.transform, new Vector3(-0.92f, TrainingGymConfig.BoardCenter.y, bbZ), new Vector3(0.05f, 1.07f, 0.06f), darkSteelMat);
            CreateBox("FrameRight", hoopRoot.transform, new Vector3(0.92f, TrainingGymConfig.BoardCenter.y, bbZ), new Vector3(0.05f, 1.07f, 0.06f), darkSteelMat);

            // White shooter's square (0.61m wide x 0.46m tall)
            float sqZ = bbZ + 0.025f;
            CreateBox("SquareTop", hoopRoot.transform, new Vector3(0f, TrainingGymConfig.BoardCenter.y + 0.10f, sqZ), new Vector3(0.61f, 0.035f, 0.01f), whiteLineMat);
            CreateBox("SquareBottom", hoopRoot.transform, new Vector3(0f, TrainingGymConfig.BoardCenter.y - 0.36f, sqZ), new Vector3(0.61f, 0.035f, 0.01f), whiteLineMat);
            CreateBox("SquareLeft", hoopRoot.transform, new Vector3(-0.29f, TrainingGymConfig.BoardCenter.y - 0.13f, sqZ), new Vector3(0.035f, 0.46f, 0.01f), whiteLineMat);
            CreateBox("SquareRight", hoopRoot.transform, new Vector3(0.29f, TrainingGymConfig.BoardCenter.y - 0.13f, sqZ), new Vector3(0.035f, 0.46f, 0.01f), whiteLineMat);

            // U-LOOK-01 visual torus (Web RIM R=0.30, tube=0.0135); physics tube 0.035 stays in TrainingGymConfig.RimTubeRadius
            var rimGo = new GameObject("RimTorus");
            rimGo.transform.SetParent(hoopRoot.transform, false);
            rimGo.transform.position = hc;
            rimGo.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{MatDir}/RimTorusMesh.asset")
                ?? BuildTorusMesh(TrainingGymConfig.RimCenterlineRadius, TrainingGymConfig.VisualRimTubeRadius, 44, 12);
            rimGo.AddComponent<MeshRenderer>().sharedMaterial = rimMat;

            // Stylized multi-strand hoop net silhouette
            var netRoot = new GameObject("HoopNet");
            netRoot.transform.SetParent(hoopRoot.transform, false);
            netRoot.transform.position = hc;
            for (int i = 0; i < 12; i++)
            {
                float ang = i * Mathf.PI * 2f / 12f;
                float topR = TrainingGymConfig.NetTopRadius;
                float botR = TrainingGymConfig.NetBottomRadius;
                Vector3 pTop = new Vector3(Mathf.Cos(ang) * topR, -0.02f, Mathf.Sin(ang) * topR);
                Vector3 pBot = new Vector3(Mathf.Cos(ang + 0.18f) * botR, -0.44f, Mathf.Sin(ang + 0.18f) * botR);
                var strand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                strand.name = $"NetStrand_{i}";
                strand.transform.SetParent(netRoot.transform, false);
                strand.transform.localPosition = (pTop + pBot) * 0.5f;
                float rope = TrainingGymConfig.NetRopeRadius * 2f;
                strand.transform.localScale = new Vector3(rope, Vector3.Distance(pTop, pBot) * 0.5f, rope);
                strand.transform.up = (pTop - pBot).normalized;
                Object.DestroyImmediate(strand.GetComponent<Collider>());
                strand.GetComponent<Renderer>().sharedMaterial = netMat;
            }

            return hoopRoot;
        }

        private static GameObject BuildShootingRack(Transform parent, Material rackMat, Material ballMat)
        {
            var rackRoot = new GameObject("ShootingBallRack");
            rackRoot.transform.SetParent(parent, false);
            CreateBox("RackFrame", rackRoot.transform, new Vector3(0f, 0.48f, 0f), new Vector3(0.42f, 0.96f, 1.72f), rackMat);
            for (int i = 0; i < 5; i++)
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                b.name = $"RackBall_{i + 1}";
                b.transform.SetParent(rackRoot.transform, false);
                b.transform.localPosition = new Vector3(0f, 1.12f, (i - 2) * (TrainingGymConfig.BallRadius * 2f + 0.02f));
                b.transform.localScale = Vector3.one * (TrainingGymConfig.BallRadius * 2f);
                b.GetComponent<Renderer>().sharedMaterial = ballMat;
            }
            return rackRoot;
        }

        private static void AddRackRushAssistant(Transform court, TrainingGymRackRushDriver driver,
            GameObject[] rackBalls, Transform rack, Material ballMaterial)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}/passer_qingzi.fbx");
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ModelDir}/Textures/passer_qingzi_albedo.png");
            if (model == null || texture == null)
                throw new System.InvalidOperationException("Missing the archived aiBA Rack Rush assistant assets.");

            var assistant = new GameObject("RackRushAssistant").transform;
            assistant.SetParent(rack, false);
            var feedSlot = rackBalls[rackBalls.Length - 2].transform.localPosition;
            assistant.localPosition = new Vector3(0.36f, 0f, feedSlot.z);
            assistant.localRotation = Quaternion.LookRotation(Vector3.left);
            var avatar = (GameObject)PrefabUtility.InstantiatePrefab(model);
            avatar.transform.SetParent(assistant, false);
            var bounds = CalculateHierarchyBounds(avatar);
            avatar.transform.localScale = Vector3.one * (1.68f / bounds.size.y);
            avatar.transform.position += Vector3.up * -CalculateHierarchyBounds(avatar).min.y;

            var material = CreateMat("RackRushAssistant", Color.white, 0.25f);
            material.mainTexture = texture;
            foreach (var renderer in avatar.GetComponentsInChildren<SkinnedMeshRenderer>())
                renderer.sharedMaterial = material;

            var spare = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            spare.name = "AssistantSpareBall";
            spare.transform.SetParent(court, false);
            spare.transform.localScale = Vector3.one * (TrainingGymConfig.BallRadius * 2f);
            spare.GetComponent<Renderer>().sharedMaterial = ballMaterial;
            Object.DestroyImmediate(spare.GetComponent<Collider>());
            spare.SetActive(false);
            var slots = System.Array.ConvertAll(rackBalls, ball => ball.transform);
            assistant.gameObject.AddComponent<RackRushAssistantVisual>().Bind(driver, assistant, slots, spare.transform);
        }

        private static GameObject InstantiateNormalizedAvatar(string modelId, string fbxPath, float targetHeight, float capsuleRadius, Transform parent, Material ballMat)
        {
            var root = new GameObject($"{modelId}_Root");
            root.transform.SetParent(parent, false);

            var profile = root.AddComponent<AvatarBodyProfile>();
            profile.modelId = modelId;
            profile.targetHeightMeters = targetHeight;
            profile.capsuleRadiusMeters = capsuleRadius;
            profile.capsuleHeightMeters = targetHeight;
            profile.handBallNormalOffsetMeters = modelId == "nvidia23" ? 0.028f : 0.018f;

            root.AddComponent<AvatarShotMotionController>();

            var cap = root.AddComponent<CapsuleCollider>();
            cap.radius = capsuleRadius;
            cap.height = targetHeight;
            cap.center = new Vector3(0f, targetHeight * 0.5f, 0f);

            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbx != null)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
                inst.name = $"{modelId}_Model";
                inst.transform.SetParent(root.transform, false);
                inst.transform.localPosition = Vector3.zero;
                // Mixamo characters face +Z in local space; keep +Z forward so LookRotation(toHoop) faces hoop!
                inst.transform.localRotation = Quaternion.identity;

                // Measure raw mesh bounds and normalize cleanly to exact targetHeightMeters
                Bounds b = CalculateHierarchyBounds(inst);
                float rawH = Mathf.Max(0.001f, b.size.y);
                float scale = targetHeight / rawH;
                inst.transform.localScale = Vector3.one * scale;

                // Ground shoe soles flush to y = 0
                Bounds scaledB = CalculateHierarchyBounds(inst);
                inst.transform.localPosition = new Vector3(0f, -scaledB.min.y, 0f);

                // Bind extracted BaseColor texture explicitly so character colors render cleanly
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ModelDir}/Textures/{modelId}_albedo.png");
                if (tex != null)
                {
                    string matPath = $"{MatDir}/{modelId}_Albedo.mat";
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                    if (mat == null)
                    {
                        Shader shader = Shader.Find("Standard") ?? Shader.Find("Diffuse");
                        mat = new Material(shader) { mainTexture = tex, color = Color.white };
                        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.22f);
                        AssetDatabase.CreateAsset(mat, matPath);
                    }
                    else
                    {
                        mat.mainTexture = tex;
                        EditorUtility.SetDirty(mat);
                    }
                    foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                    {
                        r.sharedMaterial = mat;
                    }
                }
            }

            // Attach reference basketball in front of chest (for visual scale & hand-ball clearance inspection)
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = "ReferenceBasketball";
            ball.transform.SetParent(root.transform, false);
            ball.transform.localPosition = new Vector3(0f, 1.22f, 0.42f);
            ball.transform.localScale = Vector3.one * (TrainingGymConfig.BallRadius * 2f);
            Object.DestroyImmediate(ball.GetComponent<Collider>());
            ball.GetComponent<Renderer>().sharedMaterial = ballMat;
            profile.heldBall = ball.transform;
            profile.CacheMixamoBones();

            return root;
        }

        private static Bounds CalculateHierarchyBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(Vector3.up * 0.92f, new Vector3(0.5f, 1.84f, 0.35f));
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }

        private static void SavePrefab(GameObject go, string prefabPath)
        {
            PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static Material CreateMat(string name, Color color, float smoothness, float metallic = 0f)
        {
            string path = $"{MatDir}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            Shader shader = Shader.Find("Standard") ?? Shader.Find("Diffuse");
            var mat = new Material(shader) { color = color };
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static Material CreateEmissiveMat(string name, Color color)
        {
            string path = $"{MatDir}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            Shader shader = Shader.Find("Standard") ?? Shader.Find("Diffuse");
            var mat = new Material(shader) { color = color };
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * 1.4f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static Material CreateGlassMat(string name)
        {
            string path = $"{MatDir}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            Shader shader = Shader.Find("Standard") ?? Shader.Find("Diffuse");
            var mat = new Material(shader) { color = new Color(0.85f, 0.92f, 1f, 0.32f) };
            if (mat.HasProperty("_Mode")) mat.SetFloat("_Mode", 3f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.renderQueue = 3000;
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static Material CreateCourtMaterial()
        {
            string path = $"{MatDir}/TrainingGymMaple.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                existing.color = new Color(0.76f, 0.70f, 0.62f, 1f);
                if (existing.HasProperty("_Glossiness")) existing.SetFloat("_Glossiness", 0.35f);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            var savedTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{MatDir}/TrainingGymMaple.png");
            Shader shader = Shader.Find("Standard") ?? Shader.Find("Diffuse");
            var mat = new Material(shader)
            {
                mainTexture = savedTex,
                color = new Color(0.76f, 0.70f, 0.62f, 1f)
            };
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.35f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static Mesh BuildTorusMesh(float majorR, float minorR, int radialSegs, int tubularSegs)
        {
            var mesh = new Mesh { name = "RimTorusMesh" };
            int vertCount = (radialSegs + 1) * (tubularSegs + 1);
            var verts = new Vector3[vertCount];
            var norms = new Vector3[vertCount];
            var tris = new int[radialSegs * tubularSegs * 6];
            int v = 0;
            for (int i = 0; i <= radialSegs; i++)
            {
                float u = (i / (float)radialSegs) * Mathf.PI * 2f;
                float cu = Mathf.Cos(u), su = Mathf.Sin(u);
                for (int j = 0; j <= tubularSegs; j++)
                {
                    float w = (j / (float)tubularSegs) * Mathf.PI * 2f;
                    float cw = Mathf.Cos(w), sw = Mathf.Sin(w);
                    float r = majorR + minorR * cw;
                    verts[v] = new Vector3(r * cu, minorR * sw, r * su);
                    norms[v] = new Vector3(cw * cu, sw, cw * su).normalized;
                    v++;
                }
            }
            int t = 0, stride = tubularSegs + 1;
            for (int i = 0; i < radialSegs; i++)
            {
                for (int j = 0; j < tubularSegs; j++)
                {
                    int a = i * stride + j, b = (i + 1) * stride + j, c = (i + 1) * stride + (j + 1), d = i * stride + (j + 1);
                    tris[t++] = a; tris[t++] = b; tris[t++] = d;
                    tris[t++] = b; tris[t++] = c; tris[t++] = d;
                }
            }
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, $"{MatDir}/RimTorusMesh.asset");
            return mesh;
        }
    }
}
