using System.IO;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AiBA.Content.Editor
{
    /// <summary>
    /// Generates the UNI-01 TrainingGym scene shell with metric court, hoop geometry,
    /// continuous indoor atmospheric fog, shooting rack, 1.84m shooter silhouette,
    /// tri-view camera rig, and iPhone safe-area HUD placeholder.
    /// </summary>
    public static class TrainingGymSceneGenerator
    {
        private const string ScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";
        private const string MatDir = "Assets/AiBA/Content/Materials";

        [MenuItem("AiBA/UNI-01/Generate Training Gym Scene")]
        public static void GenerateScene()
        {
            Directory.CreateDirectory("Assets/AiBA/Content/Scenes");
            Directory.CreateDirectory(MatDir);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Continuous indoor arena haze (follows AESTHETICS_AND_CRAFT_GUIDE: no vacuum bubble fog)
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.14f, 0.16f, 0.21f, 1f);
            RenderSettings.fogStartDistance = 6.0f;
            RenderSettings.fogEndDistance = 46.0f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.32f, 0.36f, 0.44f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.24f, 0.22f, 0.20f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.15f, 0.12f, 1f);

            Material mapleMat = CreateCourtMaterial();
            Material wallMat = CreateMat("TrainingGymWall", new Color(0.17f, 0.19f, 0.24f), 0.15f);
            Material darkSteelMat = CreateMat("BackstopSteel", new Color(0.16f, 0.17f, 0.20f), 0.45f, 0.5f);
            Material rimMat = CreateMat("RimOrange", new Color(0.88f, 0.30f, 0.08f), 0.55f, 0.35f);
            Material glassMat = CreateGlassMat("BackboardGlass");
            Material ballMat = CreateMat("BasketballLeather", new Color(0.82f, 0.36f, 0.12f), 0.28f);
            Material rackMat = CreateMat("ShootingRackBlue", new Color(0.22f, 0.36f, 0.52f), 0.35f, 0.25f);
            Material dummyMat = CreateMat("ShooterSilhouette", new Color(0.86f, 0.88f, 0.92f), 0.25f);

            // Lighting
            var keyLightGo = new GameObject("OverheadKeyLight");
            var keyLight = keyLightGo.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.color = new Color(1.0f, 0.94f, 0.85f);
            keyLight.intensity = 1.25f;
            keyLight.shadows = LightShadows.None; // Keep mobile indoor perf clean
            keyLightGo.transform.rotation = Quaternion.Euler(52f, -22f, 0f);

            var rimLightGo = new GameObject("ArenaFillLight");
            var rimLight = rimLightGo.AddComponent<Light>();
            rimLight.type = LightType.Directional;
            rimLight.color = new Color(0.62f, 0.72f, 0.92f);
            rimLight.intensity = 0.45f;
            rimLight.shadows = LightShadows.None;
            rimLightGo.transform.rotation = Quaternion.Euler(28f, 155f, 0f);

            // Court floor (exact 15.24m x 28.65m)
            var courtRoot = new GameObject("TrainingGymRoot");
            var floor = GameObject.CreatePrimitive(PrimitiveType.Quad);
            floor.name = "MapleCourtFloor";
            floor.transform.SetParent(courtRoot.transform, false);
            floor.transform.position = new Vector3(0f, 0f, TrainingGymConfig.CourtCenterZ);
            floor.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            floor.transform.localScale = new Vector3(TrainingGymConfig.CourtWidth, TrainingGymConfig.CourtLength, 1f);
            floor.GetComponent<Renderer>().sharedMaterial = mapleMat;

            // Apron floor around court
            var apron = GameObject.CreatePrimitive(PrimitiveType.Plane);
            apron.name = "GymApronFloor";
            apron.transform.SetParent(courtRoot.transform, false);
            apron.transform.position = new Vector3(0f, -0.01f, TrainingGymConfig.CourtCenterZ);
            apron.transform.localScale = new Vector3(3.4f, 1f, 4.4f);
            apron.GetComponent<Renderer>().sharedMaterial = wallMat;

            // Training gym walls (north behind hoop, west, east)
            CreateBox("NorthWall", courtRoot.transform, new Vector3(0f, 5.5f, -13.8f), new Vector3(28f, 11f, 0.4f), wallMat);
            CreateBox("WestWall", courtRoot.transform, new Vector3(-12.5f, 5.5f, 4.5f), new Vector3(0.4f, 11f, 38f), wallMat);
            CreateBox("EastWall", courtRoot.transform, new Vector3(12.5f, 5.5f, 4.5f), new Vector3(0.4f, 11f, 38f), wallMat);

            // Backstop, Backboard, and exact Torus Rim (R=0.30, tube=0.035, center=(0,3.05,-8.0))
            var hoopRoot = new GameObject("NearHoopAssembly");
            hoopRoot.transform.SetParent(courtRoot.transform, false);
            Vector3 hc = TrainingGymConfig.HoopCenter;

            CreateBox("BackstopBase", hoopRoot.transform, new Vector3(0f, 0.75f, hc.z - 2.35f), new Vector3(1.1f, 1.5f, 1.6f), darkSteelMat);
            CreateBox("BackstopMast", hoopRoot.transform, new Vector3(0f, 2.35f, hc.z - 1.75f), new Vector3(0.32f, 3.2f, 0.36f), darkSteelMat);
            CreateBox("BackstopArm", hoopRoot.transform, new Vector3(0f, 3.38f, hc.z - 1.15f), new Vector3(0.24f, 0.24f, 1.55f), darkSteelMat);

            // Backboard (1.83m wide x 1.07m tall, face at z = hc.z - 0.45m)
            CreateBox("BackboardGlass", hoopRoot.transform, new Vector3(0f, 3.43f, hc.z - 0.45f), new Vector3(1.83f, 1.07f, 0.05f), glassMat);
            CreateBox("BackboardFrameTop", hoopRoot.transform, new Vector3(0f, 3.97f, hc.z - 0.45f), new Vector3(1.88f, 0.05f, 0.07f), darkSteelMat);
            CreateBox("BackboardFrameBottom", hoopRoot.transform, new Vector3(0f, 2.89f, hc.z - 0.45f), new Vector3(1.88f, 0.06f, 0.07f), darkSteelMat);

            // Procedural Torus Rim mesh
            var rimGo = new GameObject("RimTorus");
            rimGo.transform.SetParent(hoopRoot.transform, false);
            rimGo.transform.position = hc;
            var rimMf = rimGo.AddComponent<MeshFilter>();
            rimMf.sharedMesh = BuildTorusMesh(TrainingGymConfig.RimCenterlineRadius, TrainingGymConfig.RimTubeRadius, 32, 12);
            var rimMr = rimGo.AddComponent<MeshRenderer>();
            rimMr.sharedMaterial = rimMat;

            // Shooter 1.84m reference silhouette at Top of Key
            var shooterRoot = new GameObject("ShooterReference_184cm");
            shooterRoot.transform.SetParent(courtRoot.transform, false);
            shooterRoot.transform.position = TrainingGymConfig.Racks[2].Position;
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "BodyCapsule_184cm";
            body.transform.SetParent(shooterRoot.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.92f, 0f);
            body.transform.localScale = new Vector3(0.46f, 0.92f, 0.32f);
            body.GetComponent<Renderer>().sharedMaterial = dummyMat;

            var heldBall = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            heldBall.name = "HeldBasketball_R16cm";
            heldBall.transform.SetParent(shooterRoot.transform, false);
            heldBall.transform.localPosition = new Vector3(0f, 1.24f, 0.45f);
            heldBall.transform.localScale = Vector3.one * (TrainingGymConfig.BallRadius * 2f);
            heldBall.GetComponent<Renderer>().sharedMaterial = ballMat;

            // 5-Ball Shooting Rack beside active spot
            var rackRoot = new GameObject("ShootingBallRack");
            rackRoot.transform.SetParent(courtRoot.transform, false);
            CreateBox("RackFrame", rackRoot.transform, new Vector3(0f, 0.48f, 0f), new Vector3(0.42f, 0.96f, 1.35f), rackMat);
            for (int i = 0; i < 5; i++)
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                b.name = $"RackBall_{i + 1}";
                b.transform.SetParent(rackRoot.transform, false);
                b.transform.localPosition = new Vector3(0f, 1.05f, -0.52f + i * 0.26f);
                b.transform.localScale = Vector3.one * (TrainingGymConfig.BallRadius * 2f);
                b.GetComponent<Renderer>().sharedMaterial = ballMat;
            }

            // Camera + Rig + Safe-area HUD placeholder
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
            hudSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[AiBA][UNI-01] Generated and saved {ScenePath}");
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
            Shader shader = Shader.Find("Standard") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Diffuse");
            var mat = new Material(shader) { color = color };
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            AssetDatabase.CreateAsset(mat, $"{MatDir}/{name}.mat");
            return mat;
        }

        private static Material CreateGlassMat(string name)
        {
            Shader shader = Shader.Find("Standard") ?? Shader.Find("Diffuse");
            var mat = new Material(shader) { color = new Color(0.85f, 0.92f, 1f, 0.35f) };
            if (mat.HasProperty("_Mode")) mat.SetFloat("_Mode", 3f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.renderQueue = 3000;
            AssetDatabase.CreateAsset(mat, $"{MatDir}/{name}.mat");
            return mat;
        }

        private static Material CreateCourtMaterial()
        {
            const int w = 512;
            const int h = 1024;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            var rng = new System.Random(20261203);

            // Staggered warm amber maple strips with subtle seams
            int stripW = 8;
            for (int x = 0; x < w; x++)
            {
                int strip = x / stripW;
                int offset = (strip * 73) % 96;
                float stripTone = 0.94f + (float)(rng.NextDouble() * 0.12);
                for (int y = 0; y < h; y++)
                {
                    int board = (y + offset) / 96;
                    float boardTone = 0.95f + (((strip * 31 + board * 17) % 11) / 110f);
                    bool seam = (x % stripW == 0) || ((y + offset) % 96 == 0);
                    float s = seam ? 0.94f : 1f;
                    Color c = new Color(0.76f * stripTone * boardTone * s, 0.59f * stripTone * boardTone * s, 0.38f * stripTone * boardTone * s, 1f);
                    tex.SetPixel(x, y, c);
                }
            }

            // Draw crisp sidelines, baseline, paint key, and 3pt arc
            Color lineColor = new Color(0.92f, 0.91f, 0.88f, 1f);
            Color paintColor = new Color(0.28f, 0.24f, 0.42f, 1f);
            for (int x = 0; x < w; x++)
            {
                for (int y = 0; y < h; y++)
                {
                    float wx = (x / (float)(w - 1) - 0.5f) * TrainingGymConfig.CourtWidth;
                    float wz = Mathf.Lerp(TrainingGymConfig.NearBaselineZ, TrainingGymConfig.FarBaselineZ, y / (float)(h - 1));

                    // Paint key near hoop
                    if (Mathf.Abs(wx) < 2.44f && wz >= TrainingGymConfig.NearBaselineZ && wz <= TrainingGymConfig.NearBaselineZ + 5.79f)
                    {
                        tex.SetPixel(x, y, Color.Lerp(tex.GetPixel(x, y), paintColor, 0.72f));
                    }

                    // Sidelines & baselines
                    bool border = Mathf.Abs(Mathf.Abs(wx) - TrainingGymConfig.HalfWidth) < 0.08f
                                  || Mathf.Abs(wz - TrainingGymConfig.NearBaselineZ) < 0.08f
                                  || Mathf.Abs(wz - TrainingGymConfig.FarBaselineZ) < 0.08f
                                  || Mathf.Abs(wz - TrainingGymConfig.CourtCenterZ) < 0.07f;

                    // 3-point arc (7.24m radius from hoop center, corner straight at |x|=6.70m)
                    float dx = wx - TrainingGymConfig.HoopCenter.x;
                    float dz = wz - TrainingGymConfig.HoopCenter.z;
                    float dist = Mathf.Sqrt(dx * dx + dz * dz);
                    bool threeArc = (Mathf.Abs(dist - 7.24f) < 0.07f && Mathf.Abs(wx) <= 6.70f && wz >= TrainingGymConfig.HoopCenter.z)
                                    || (Mathf.Abs(Mathf.Abs(wx) - 6.70f) < 0.07f && wz >= TrainingGymConfig.NearBaselineZ && wz <= TrainingGymConfig.HoopCenter.z + 2.74f);

                    if (border || threeArc)
                    {
                        tex.SetPixel(x, y, lineColor);
                    }
                }
            }
            tex.Apply(true);
            byte[] png = tex.EncodeToPNG();
            string texPath = $"{MatDir}/TrainingGymMaple.png";
            File.WriteAllBytes(texPath, png);
            AssetDatabase.ImportAsset(texPath);
            var savedTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

            Shader shader = Shader.Find("Standard") ?? Shader.Find("Diffuse");
            var mat = new Material(shader) { mainTexture = savedTex };
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.42f);
            AssetDatabase.CreateAsset(mat, $"{MatDir}/TrainingGymMaple.mat");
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
                float cu = Mathf.Cos(u);
                float su = Mathf.Sin(u);
                for (int j = 0; j <= tubularSegs; j++)
                {
                    float w = (j / (float)tubularSegs) * Mathf.PI * 2f;
                    float cw = Mathf.Cos(w);
                    float sw = Mathf.Sin(w);
                    float r = majorR + minorR * cw;
                    verts[v] = new Vector3(r * cu, minorR * sw, r * su);
                    norms[v] = new Vector3(cw * cu, sw, cw * su).normalized;
                    v++;
                }
            }

            int t = 0;
            int stride = tubularSegs + 1;
            for (int i = 0; i < radialSegs; i++)
            {
                for (int j = 0; j < tubularSegs; j++)
                {
                    int a = i * stride + j;
                    int b = (i + 1) * stride + j;
                    int c = (i + 1) * stride + (j + 1);
                    int d = i * stride + (j + 1);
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
