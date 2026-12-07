using System;
using System.IO;
using System.Text;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AiBA.Content.Editor
{
    /// <summary>
    /// AGY-S10 · Assigns AiBA/HeroCharacter shader (1:1 port of Web character-shading.js HERO_FRAG_BODY)
    /// to star30/star30b materials and captures Front, Side, Hand-Ball Close-up, and Match Camera
    /// muted renders across all 5 shot stages (Catch, Charge/setPoint, Release, FollowThrough/apex, Land).
    /// </summary>
    public static class AgyS10Star30Capture
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        [MenuItem("AiBA/Avatars/Run AGY-S10 Apply Shader + Capture")]
        public static void RunAgyS10()
        {
            ApplyHeroCharacterShader();
            CaptureStar30Stages();
        }

        private static void ApplyHeroCharacterShader()
        {
            Shader heroShader = Resources.Load<Shader>("AiBA/Shaders/AiBAHeroCharacter") ?? Shader.Find("AiBA/HeroCharacter");
            if (heroShader == null)
            {
                Debug.LogError("[AGY-S10] Missing AiBA/HeroCharacter shader!");
                return;
            }

            string[] matPaths =
            {
                "Assets/AiBA/Content/Materials/star30_Albedo.mat",
                "Assets/AiBA/Content/Materials/star30b_Mat.mat"
            };

            foreach (string path in matPaths)
            {
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) continue;
                Texture albedo = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
                mat.shader = heroShader;
                if (albedo != null) mat.SetTexture("_MainTex", albedo);
                mat.SetColor("_Color", Color.white);
                mat.SetFloat("_Roughness", 0.72f);
                mat.SetFloat("_WrapStrength", 0.24f);
                mat.SetColor("_GroundColor", new Color(0.76f, 0.58f, 0.36f, 1f));
                mat.SetFloat("_GroundBounce", 0.16f);
                mat.SetColor("_RimColor", new Color(1.0f, 0.94f, 0.84f, 1f));
                mat.SetFloat("_RimStrength", 0.52f);
                mat.SetColor("_FillColor", new Color(0.64f, 0.78f, 0.96f, 1f));
                mat.SetFloat("_FillStrength", 0.22f);
                EditorUtility.SetDirty(mat);
                Debug.Log($"[AGY-S10] Bound AiBA/HeroCharacter to {path}");
            }
            AssetDatabase.SaveAssets();
        }

        private static void CaptureStar30Stages()
        {
            string outDir = Path.Combine(RepoRoot, "artifacts/agy-s10");
            Directory.CreateDirectory(outDir);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.24f, 0.26f, 0.30f);

            // Venue backdrop: theater90s A+ at world origin
            GameObject venuePrefab = Resources.Load<GameObject>("AiBA/Venues/theater90s/theater90s_APlus");
            GameObject venueRoot = venuePrefab != null ? UnityEngine.Object.Instantiate(venuePrefab) : null;
            if (venueRoot != null) venueRoot.transform.position = Vector3.zero;

            // Arena directional key light
            GameObject keyGo = new GameObject("ArenaKeyLight");
            Light key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(52f, -18f, 0f);
            key.color = new Color(1.0f, 0.94f, 0.84f);
            key.intensity = 1.40f;
            key.shadows = LightShadows.Soft;

            // Spawn star30 prefab + attach AvatarBodyProfile & AvatarShotMotionController
            GameObject starPrefab = Resources.Load<GameObject>("AiBA/Avatars/star30");
            if (starPrefab == null)
            {
                Debug.LogError("[AGY-S10] Missing Resources/AiBA/Avatars/star30 prefab!");
                return;
            }

            GameObject shooter = UnityEngine.Object.Instantiate(starPrefab);
            shooter.name = "Star30_AGY_S10";
            Vector3 anchorPos = new Vector3(0f, 0f, -0.05f); // TT-AVA-04 nominal top-of-key
            Quaternion anchorRot = Quaternion.LookRotation(Vector3.back, Vector3.up); // facing hoop (-Z)
            shooter.transform.SetPositionAndRotation(anchorPos, anchorRot);

            // Reuse prefab's existing heldBall if present (or create one) scaled to Web tripo-avatar.js:76 visual diameter (0.16 * 0.78 * 2 = 0.2496m)
            var profile = shooter.GetComponent<AvatarBodyProfile>() ?? shooter.AddComponent<AvatarBodyProfile>();
            GameObject ball = null;
            if (profile.heldBall != null)
            {
                ball = profile.heldBall.gameObject;
                ball.transform.SetParent(null, true);
            }
            else
            {
                foreach (Transform t in shooter.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.IndexOf("ball", StringComparison.OrdinalIgnoreCase) >= 0 && t.GetComponent<Renderer>() != null)
                    {
                        ball = t.gameObject;
                        ball.transform.SetParent(null, true);
                        break;
                    }
                }
            }
            if (ball == null)
            {
                ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                ball.name = "HeldBall_25cm";
                var ballMat = new Material(Shader.Find("Standard"));
                ballMat.color = new Color(0.76f, 0.36f, 0.14f);
                ballMat.SetFloat("_Glossiness", 0.32f);
                ball.GetComponent<Renderer>().sharedMaterial = ballMat;
            }
            ball.transform.localScale = Vector3.one * (TrainingGymConfig.BallRadius * 0.78f * 2f); // 0.2496m NBA visual diameter
            profile.heldBall = ball.transform;

            var motion = shooter.GetComponent<AvatarShotMotionController>() ?? shooter.AddComponent<AvatarShotMotionController>();
            motion.InitializeIfNeeded();

            // Camera with FilmicGrade + PlanarFloorReflection
            GameObject camGo = new GameObject("CaptureCam");
            Camera cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 250f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.105f, 0.153f);
            cam.depthTextureMode |= DepthTextureMode.Depth;
            var grade = camGo.AddComponent<AiBAFilmicGrade>();
            grade.ApplyVenuePreset("theater90s");
            var planar = camGo.AddComponent<AiBAPlanarFloorReflection>();
            planar.courtY = 0.015f;
            planar.reflectionStrength = 0.42f;
            planar.activeForCurrentVenue = true;

            var stages = new (string name, AvatarShotPhase phase, float progress)[]
            {
                ("01_catch", AvatarShotPhase.Catch, 0.50f),
                ("02_setpoint", AvatarShotPhase.Charge, 1.00f),
                ("03_release_start", AvatarShotPhase.Release, 0.00f),
                ("04_release_mid", AvatarShotPhase.Release, 0.55f),
                ("05_apex_follow", AvatarShotPhase.FollowThrough, 0.15f),
                ("06_follow_snap", AvatarShotPhase.FollowThrough, 0.65f),
                ("07_land_touchdown", AvatarShotPhase.Land, 0.05f),
                ("08_land_recover", AvatarShotPhase.Land, 0.75f)
            };

            var sb = new StringBuilder();
            sb.AppendLine("# AGY-S10 · star30 跳投五阶段实测数据（含手球接触、脚底穿透与起跳连续性）");
            sb.AppendLine();
            sb.AppendLine($"- **采集时间 (UTC)**：{DateTime.UtcNow:O}");
            sb.AppendLine($"- **着色器**：`AiBA/HeroCharacter`（1:1 移植 `src/rendering/character-shading.js` `HERO_FRAG_BODY`）");
            sb.AppendLine();
            sb.AppendLine("| 阶段 | phaseProgress | jumpY (m) | 足底穿透 (mm) | 右手掌-球面距 (mm) | 左手-球面距 (mm) | 持球 |");
            sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | --- |");

            foreach (var st in stages)
            {
                var tel = motion.EvaluatePhase(st.phase, st.progress, anchorPos, anchorRot, true, 1f);
                sb.AppendLine($"| `{st.name}` | {st.progress:F2} | {tel.jumpHeightM:F3} | {tel.solePenetrationMm:F2} | {tel.rightHandToBallSurfaceMm:F1} | {tel.leftHandToBallSurfaceMm:F1} | {(tel.ballHeld ? "Yes" : "No")} |");

                // Capture Front-3/4, Side, and Match views for key frames
                if (st.name == "02_setpoint" || st.name == "04_release_mid" || st.name == "06_follow_snap" || st.name == "07_land_touchdown")
                {
                    RenderView(cam, planar, anchorPos + new Vector3(-1.35f, 1.45f, -2.15f), anchorPos + new Vector3(0f, 1.35f, 0f), 42f, 960, 960,
                        Path.Combine(outDir, $"{st.name}_front34.png"));
                    RenderView(cam, planar, anchorPos + new Vector3(-2.65f, 1.35f, 0.0f), anchorPos + new Vector3(0f, 1.30f, 0f), 42f, 960, 960,
                        Path.Combine(outDir, $"{st.name}_side.png"));
                }

                // Hand-Ball close-up (front-3/4 AND side) at setPoint and release_mid
                if (st.name == "02_setpoint" || st.name == "04_release_mid")
                {
                    Vector3 bPos = ball.transform.position;
                    RenderView(cam, planar, bPos + new Vector3(-0.62f, 0.08f, -0.58f), bPos + new Vector3(0f, -0.05f, 0f), 36f, 960, 960,
                        Path.Combine(outDir, $"{st.name}_hands_closeup.png"));
                    RenderView(cam, planar, bPos + new Vector3(-0.75f, 0.02f, 0.05f), bPos + new Vector3(0f, -0.05f, 0f), 36f, 960, 960,
                        Path.Combine(outDir, $"{st.name}_hands_side_closeup.png"));
                }

                // Dedicated Feet & Ankle flatness close-up at Catch & setPoint
                if (st.name == "01_catch" || st.name == "02_setpoint")
                {
                    RenderView(cam, planar, anchorPos + new Vector3(0.0f, 0.32f, -1.25f), anchorPos + new Vector3(0f, 0.14f, 0f), 34f, 960, 960,
                        Path.Combine(outDir, $"{st.name}_feet_front.png"));
                    RenderView(cam, planar, anchorPos + new Vector3(-1.25f, 0.28f, 0.0f), anchorPos + new Vector3(0f, 0.14f, 0f), 34f, 960, 960,
                        Path.Combine(outDir, $"{st.name}_feet_side.png"));
                }

                // Portrait Match Camera view at setPoint & follow_snap
                if (st.name == "02_setpoint" || st.name == "06_follow_snap")
                {
                    RenderView(cam, planar, new Vector3(0f, 2.35f, 4.4f), new Vector3(0f, 2.45f, -8.0f), 56f, 720, 1280,
                        Path.Combine(outDir, $"{st.name}_match_portrait.png"));
                }
            }

            File.WriteAllText(Path.Combine(outDir, "agy-s10-telemetry.md"), sb.ToString(), new UTF8Encoding(false));

            UnityEngine.Object.DestroyImmediate(shooter);
            UnityEngine.Object.DestroyImmediate(ball);
            if (venueRoot != null) UnityEngine.Object.DestroyImmediate(venueRoot);
            UnityEngine.Object.DestroyImmediate(camGo);
            UnityEngine.Object.DestroyImmediate(keyGo);
            Debug.Log($"[AGY-S10] Complete -> {outDir}");
        }

        private static void RenderView(Camera cam, AiBAPlanarFloorReflection planar, Vector3 pos, Vector3 lookAt, float fov, int w, int h, string path)
        {
            cam.transform.position = pos;
            cam.transform.LookAt(lookAt, Vector3.up);
            cam.fieldOfView = fov;
            if (planar != null) planar.RenderReflectionNow(cam, w, h);

            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }
    }
}
