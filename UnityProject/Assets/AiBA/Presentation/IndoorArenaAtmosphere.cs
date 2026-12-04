using System.Collections.Generic;
using AiBA.Bootstrap;
using AiBA.Contracts;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// VEN-01 Indoor Arena visual upgrade aligned with docs/AESTHETICS_AND_CRAFT_GUIDE.md:
    /// - Continuous indoor arena haze (no vacuum bubble)
    /// - 3-tier wrap-around bleachers, safety handrails, courtside LED ribbons & team benches
    /// - ~110 varied seated spectators with live cheering wave on made shots
    /// - High-mounted arena jumbotron, championship rafters banners, spotlight rig, and dust motes
    /// - Preserves clean dark negative space behind the glass backboard & orange rim
    /// </summary>
    public sealed class IndoorArenaAtmosphere : MonoBehaviour
    {
        private sealed class CrowdMember
        {
            public Transform root;
            public Vector3 basePos;
            public float phase;
            public float amp;
        }

        private readonly List<CrowdMember> crowd = new List<CrowdMember>(128);
        private readonly List<Material> runtimeMaterials = new List<Material>(32);
        private Transform arenaRoot;
        private TrainingGymRackRushDriver liveDriver;
        private GameObject spectatorPrefab;
        private Texture2D jumbotronTex;
        private int lastJumbotronScore = -1;
        private int lastJumbotronSec = -1;
        private bool built;
        private bool subscribed;
        private float cheerTimer;

        private void Awake()
        {
            BuildIfNeeded();
        }

        private void Start()
        {
            liveDriver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            TrySubscribe();
        }

        private void OnEnable() => TrySubscribe();

        private void OnDisable()
        {
            if (subscribed && liveDriver != null && liveDriver.Session != null)
            {
                liveDriver.Session.NoticePublished -= HandleNotice;
                subscribed = false;
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < runtimeMaterials.Count; i++)
            {
                if (runtimeMaterials[i] != null)
                {
                    if (Application.isPlaying) Destroy(runtimeMaterials[i]);
                    else DestroyImmediate(runtimeMaterials[i]);
                }
            }
            runtimeMaterials.Clear();
            if (jumbotronTex != null)
            {
                if (Application.isPlaying) Destroy(jumbotronTex);
                else DestroyImmediate(jumbotronTex);
                jumbotronTex = null;
            }
        }

        private void TrySubscribe()
        {
            if (subscribed || liveDriver == null || liveDriver.Session == null) return;
            liveDriver.Session.NoticePublished += HandleNotice;
            subscribed = true;
        }

        private void HandleNotice(RackRushNotice notice)
        {
            if (notice.kind == RackRushEvent.ShotResolved && notice.made)
            {
                cheerTimer = 1.65f;
            }
        }

        private void Update()
        {
            if (!built) return;
            float dt = Time.deltaTime;
            if (cheerTimer > 0f) cheerTimer = Mathf.Max(0f, cheerTimer - dt);

            if (jumbotronTex != null && liveDriver != null && liveDriver.Session != null)
            {
                int score = liveDriver.IsInMenu ? 0 : liveDriver.Session.Current.totalScore;
                int sec = liveDriver.IsInMenu ? 30 : Mathf.CeilToInt(liveDriver.Session.Current.remainingTicks / 60f);
                if (score != lastJumbotronScore || sec != lastJumbotronSec)
                {
                    lastJumbotronScore = score;
                    lastJumbotronSec = sec;
                    RedrawJumbotronTexture(liveDriver.IsInMenu ? 1 : Mathf.Max(1, liveDriver.Session.Current.level), score, sec);
                }
            }

            if (crowd.Count == 0) return;

            float t = Time.time;
            float cheerBoost = cheerTimer > 0f ? Mathf.Clamp01(cheerTimer / 0.6f) : 0f;
            for (int i = 0; i < crowd.Count; i++)
            {
                var c = crowd[i];
                if (c.root == null) continue;
                float idleBob = Mathf.Sin(t * 1.4f + c.phase) * 0.012f;
                float cheerHop = cheerBoost > 0f
                    ? Mathf.Abs(Mathf.Sin(t * 8.5f + c.phase * 1.7f)) * (0.14f * c.amp) * cheerBoost
                    : 0f;
                c.root.localPosition = c.basePos + new Vector3(0f, idleBob + cheerHop, 0f);
            }
        }

        public void BuildIfNeeded()
        {
            if (built) return;
            built = true;

            var existing = transform.Find("IndoorArenaAtmosphereRoot");
            if (existing != null)
            {
                if (Application.isPlaying) Destroy(existing.gameObject);
                else DestroyImmediate(existing.gameObject);
            }

            var rootGo = new GameObject("IndoorArenaAtmosphereRoot");
            rootGo.transform.SetParent(transform, false);
            arenaRoot = rootGo.transform;

            ConfigureArenaAtmosphere();
            spectatorPrefab = Resources.Load<GameObject>("AiBA/Props/spectator_sit");

            // Live LED dot-matrix Jumbotron texture (replaces blank blue rectangle)
            jumbotronTex = new Texture2D(256, 64, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            RedrawJumbotronTexture(1, 0, 30);

            // Shared PBR materials (muted realistic palette, avoiding dead black / pure white)
            Material concreteMat = MakeMat(new Color(0.15f, 0.18f, 0.24f), 0.12f, 0.15f);
            Material seatDeckMat = MakeMat(new Color(0.12f, 0.15f, 0.21f), 0.18f, 0.22f);
            Material handrailMat = MakeMat(new Color(0.56f, 0.61f, 0.68f), 0.72f, 0.58f);
            Material trussMat = MakeMat(new Color(0.14f, 0.16f, 0.20f), 0.65f, 0.45f);
            Material padMat = MakeMat(new Color(0.11f, 0.16f, 0.26f), 0.08f, 0.28f);
            Material benchWoodMat = MakeMat(new Color(0.42f, 0.28f, 0.17f), 0.05f, 0.42f);
            Material goldTrimMat = MakeEmissiveMat(new Color(0.95f, 0.72f, 0.24f), new Color(0.95f, 0.68f, 0.18f) * 0.65f);
            Material cyanRibbonMat = MakeEmissiveMat(new Color(0.18f, 0.74f, 0.92f), new Color(0.15f, 0.65f, 0.88f) * 0.55f);
            Material lampGlowMat = MakeEmissiveMat(new Color(1f, 0.96f, 0.88f), new Color(1f, 0.94f, 0.82f) * 1.45f);
            Material jumbotronBodyMat = MakeMat(new Color(0.09f, 0.11f, 0.16f), 0.45f, 0.55f);
            Material jumbotronScreenMat = MakeEmissiveMat(Color.white, Color.white * 0.95f);
            if (jumbotronScreenMat.HasProperty("_BaseMap")) jumbotronScreenMat.SetTexture("_BaseMap", jumbotronTex);
            if (jumbotronScreenMat.HasProperty("_MainTex")) jumbotronScreenMat.SetTexture("_MainTex", jumbotronTex);
            if (jumbotronScreenMat.HasProperty("_EmissionMap")) jumbotronScreenMat.SetTexture("_EmissionMap", jumbotronTex);
            Material bannerNavyMat = MakeMat(new Color(0.13f, 0.22f, 0.42f), 0.05f, 0.25f);
            Material bannerCrimsonMat = MakeMat(new Color(0.48f, 0.13f, 0.16f), 0.05f, 0.25f);
            Material bannerGoldMat = MakeMat(new Color(0.76f, 0.58f, 0.18f), 0.15f, 0.35f);

            Material[] jerseyPalette =
            {
                MakeMat(new Color(0.16f, 0.26f, 0.48f), 0.05f, 0.25f), // royal blue
                MakeMat(new Color(0.54f, 0.15f, 0.18f), 0.05f, 0.25f), // crimson
                MakeMat(new Color(0.78f, 0.60f, 0.20f), 0.05f, 0.25f), // gold
                MakeMat(new Color(0.24f, 0.28f, 0.34f), 0.05f, 0.25f), // slate
                MakeMat(new Color(0.74f, 0.73f, 0.70f), 0.05f, 0.25f), // warm off-white
                MakeMat(new Color(0.14f, 0.36f, 0.26f), 0.05f, 0.25f)  // celtics green
            };
            Material[] skinPalette =
            {
                MakeMat(new Color(0.76f, 0.58f, 0.46f), 0.02f, 0.25f),
                MakeMat(new Color(0.62f, 0.44f, 0.33f), 0.02f, 0.25f),
                MakeMat(new Color(0.42f, 0.29f, 0.21f), 0.02f, 0.25f)
            };
            Material darkPantsMat = MakeMat(new Color(0.12f, 0.13f, 0.16f), 0.04f, 0.2f);

            // 1. Courtside padded apron barriers & subtle LED ribbon boards
            BuildCourtsideBoards(padMat, goldTrimMat, cyanRibbonMat);

            // 2. Three-tier wrap-around arena bleachers (Left X=-9.2..-11.8, Right X=+9.2..+11.8, Rear Z=-10.2..-12.6)
            BuildSideBleachers(-1, concreteMat, seatDeckMat, handrailMat, jerseyPalette, skinPalette, darkPantsMat);
            BuildSideBleachers(+1, concreteMat, seatDeckMat, handrailMat, jerseyPalette, skinPalette, darkPantsMat);
            BuildRearBleachers(concreteMat, seatDeckMat, handrailMat, jerseyPalette, skinPalette, darkPantsMat);

            // 3. Courtside team benches (Left & Right sidelines)
            BuildTeamBench(new Vector3(-8.55f, 0f, -1.8f), 90f, benchWoodMat, trussMat);
            BuildTeamBench(new Vector3(8.55f, 0f, -1.8f), -90f, benchWoodMat, trussMat);

            // 4. Overhead steel rafters, stadium spotlight banks, high jumbotron, and championship banners
            BuildRaftersAndJumbotron(trussMat, lampGlowMat, jumbotronBodyMat, jumbotronScreenMat, goldTrimMat,
                bannerNavyMat, bannerCrimsonMat, bannerGoldMat);

            // 5. Lightweight arena dust motes in the overhead light beams
            BuildArenaDustMotes();
        }

        private void ConfigureArenaAtmosphere()
        {
            // Continuous indoor arena haze (no vacuum bubble: starts 5.5m ahead of camera)
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.11f, 0.14f, 0.20f);
            RenderSettings.fogStartDistance = 5.5f;
            RenderSettings.fogEndDistance = 38.0f;
            RenderSettings.ambientLight = new Color(0.32f, 0.35f, 0.42f);

            // Subtle warm court stage key spotlight overhead (no shadow map per indoor performance rule)
            var keyGo = new GameObject("ArenaStageSpot");
            keyGo.transform.SetParent(arenaRoot, false);
            keyGo.transform.position = new Vector3(0f, 8.8f, -2.5f);
            keyGo.transform.rotation = Quaternion.Euler(78f, 0f, 0f);
            var spot = keyGo.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.color = new Color(1.0f, 0.94f, 0.84f);
            spot.intensity = 3.2f;
            spot.range = 24f;
            spot.spotAngle = 82f;
            spot.shadows = LightShadows.None;
        }

        private void BuildCourtsideBoards(Material padMat, Material goldMat, Material cyanMat)
        {
            // Left & Right courtside LED ribbons (outside court width 15.24m -> x = ±8.35m)
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 8.95f;
                CreateBox($"SidelineBoard_{(side < 0 ? "L" : "R")}", new Vector3(x, 0.45f, -3.5f), new Vector3(0.24f, 0.90f, 13.4f), padMat);
                CreateBox($"SidelineLedTop_{(side < 0 ? "L" : "R")}", new Vector3(x - side * 0.13f, 0.78f, -3.5f), new Vector3(0.04f, 0.08f, 13.0f), goldMat);
                CreateBox($"SidelineLedMid_{(side < 0 ? "L" : "R")}", new Vector3(x - side * 0.13f, 0.44f, -3.5f), new Vector3(0.04f, 0.06f, 12.6f), cyanMat);
            }

            // Rear baseline courtside barrier (split left/right of hoop base so backboard center stays dark & clean)
            CreateBox("BaselineBoard_L", new Vector3(-5.1f, 0.48f, -9.65f), new Vector3(7.4f, 0.96f, 0.26f), padMat);
            CreateBox("BaselineBoard_R", new Vector3(5.1f, 0.48f, -9.65f), new Vector3(7.4f, 0.96f, 0.26f), padMat);
            CreateBox("BaselineLed_L", new Vector3(-5.1f, 0.80f, -9.51f), new Vector3(7.0f, 0.08f, 0.04f), goldMat);
            CreateBox("BaselineLed_R", new Vector3(5.1f, 0.80f, -9.51f), new Vector3(7.0f, 0.08f, 0.04f), goldMat);
        }

        private void BuildSideBleachers(
            int side,
            Material concreteMat,
            Material deckMat,
            Material railMat,
            Material[] jerseys,
            Material[] skins,
            Material pants)
        {
            string tag = side < 0 ? "L" : "R";
            float faceYaw = side < 0 ? 90f : -90f;
            int seed = side < 0 ? 17 : 53;

            for (int tier = 0; tier < 3; tier++)
            {
                float x = side * (9.65f + tier * 0.92f);
                float h = 0.85f + tier * 0.68f;
                CreateBox($"Bleacher_{tag}_T{tier}", new Vector3(x, h * 0.5f, -3.4f), new Vector3(0.92f, h, 14.0f), tier % 2 == 0 ? concreteMat : deckMat);
                // Front safety rail on first tier
                if (tier == 0)
                {
                    CreateBox($"Rail_{tag}", new Vector3(side * 9.20f, 1.24f, -3.4f), new Vector3(0.05f, 0.05f, 13.6f), railMat);
                }

                // Seated spectators along the tier
                for (int s = 0; s < 12; s++)
                {
                    seed = (seed * 1103515245 + 12345) & 0x7fffffff;
                    if ((seed % 10) < 2) continue; // natural occasional empty seats
                    float z = -9.4f + s * 1.12f + ((seed % 100) / 100f - 0.5f) * 0.18f;
                    SpawnSpectator(
                        new Vector3(x - side * 0.08f, h, z),
                        faceYaw + ((seed % 16) - 8),
                        jerseys[seed % jerseys.Length],
                        skins[(seed / 7) % skins.Length],
                        pants,
                        (seed % 1000) * 0.01f
                    );
                }
            }
        }

        private void BuildRearBleachers(
            Material concreteMat,
            Material deckMat,
            Material railMat,
            Material[] jerseys,
            Material[] skins,
            Material pants)
        {
            int seed = 91;
            for (int tier = 0; tier < 3; tier++)
            {
                float z = -10.35f - tier * 0.90f;
                float h = 0.90f + tier * 0.68f;
                CreateBox($"Bleacher_Rear_T{tier}", new Vector3(0f, h * 0.5f, z), new Vector3(19.0f, h, 0.90f), tier % 2 == 0 ? concreteMat : deckMat);
                if (tier == 0)
                {
                    CreateBox("Rail_Rear_L", new Vector3(-5.1f, 1.28f, -9.90f), new Vector3(7.4f, 0.05f, 0.05f), railMat);
                    CreateBox("Rail_Rear_R", new Vector3(5.1f, 1.28f, -9.90f), new Vector3(7.4f, 0.05f, 0.05f), railMat);
                }

                // Place spectators on left & right wings of rear stands, keeping center behind glass backboard clean!
                for (int s = 0; s < 15; s++)
                {
                    float x = -8.2f + s * 1.17f;
                    if (Mathf.Abs(x) < 1.85f) continue; // clear stanchion & backboard sightline corridor
                    seed = (seed * 1103515245 + 12345) & 0x7fffffff;
                    if ((seed % 10) < 2) continue;
                    SpawnSpectator(
                        new Vector3(x + ((seed % 100) / 100f - 0.5f) * 0.16f, h, z + 0.08f),
                        ((seed % 18) - 9),
                        jerseys[seed % jerseys.Length],
                        skins[(seed / 5) % skins.Length],
                        pants,
                        (seed % 1000) * 0.01f
                    );
                }
            }
        }

        private void SpawnSpectator(Vector3 seatPos, float yawDeg, Material jerseyMat, Material skinMat, Material pantsMat, float phase)
        {
            var root = new GameObject("CrowdMember");
            root.transform.SetParent(arenaRoot, false);
            root.transform.localPosition = seatPos;
            root.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            // Molded arena stadium seat shell under every spectator
            CreatePart(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.18f, -0.18f), new Vector3(0.46f, 0.38f, 0.07f), pantsMat);

            float hScale = 0.94f + (phase % 0.14f);
            if (spectatorPrefab != null)
            {
                var model = Instantiate(spectatorPrefab, root.transform, false);
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one * hScale;
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                {
                    r.sharedMaterial = jerseyMat;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            else
            {
                CreatePart(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.14f, 0.12f), new Vector3(0.32f, 0.24f, 0.28f), pantsMat);
                CreatePart(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.44f * hScale, 0f), new Vector3(0.36f, 0.44f * hScale, 0.20f), jerseyMat);
                CreatePart(PrimitiveType.Sphere, root.transform, new Vector3(0f, 0.78f * hScale, 0.02f), new Vector3(0.20f, 0.22f, 0.20f), skinMat);
            }

            crowd.Add(new CrowdMember
            {
                root = root.transform,
                basePos = seatPos,
                phase = phase,
                amp = 0.85f + (phase % 0.35f)
            });
        }

        private void RedrawJumbotronTexture(int level, int score, int secondsLeft)
        {
            if (jumbotronTex == null) return;
            int w = jumbotronTex.width, h = jumbotronTex.height;
            var bg = new Color32(10, 15, 26, 255);
            var grid = new Color32(16, 24, 38, 255);
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    pixels[y * w + x] = (x % 4 == 0 || y % 4 == 0) ? bg : grid;
            jumbotronTex.SetPixels32(pixels);

            DrawLedText(jumbotronTex, 14, 40, $"AIBA ARENA  L{level}", 2, new Color32(120, 212, 255, 255));
            DrawLedText(jumbotronTex, 14, 12, $"{score:D2} PTS", 3, new Color32(255, 208, 68, 255));
            DrawLedText(jumbotronTex, 160, 12, $"{secondsLeft:D2}S", 3, new Color32(110, 244, 148, 255));
            jumbotronTex.Apply(false);
        }

        private static void DrawLedText(Texture2D tex, int x, int y, string text, int scale, Color32 color)
        {
            int cursor = x;
            for (int i = 0; i < text.Length; i++)
            {
                byte[] rows = LedGlyph(char.ToUpperInvariant(text[i]));
                for (int r = 0; r < 7; r++)
                {
                    byte bits = rows[r];
                    int py = y + (6 - r) * scale;
                    for (int c = 0; c < 5; c++)
                    {
                        if ((bits & (1 << (4 - c))) == 0) continue;
                        for (int dy = 0; dy < scale; dy++)
                            for (int dx = 0; dx < scale; dx++)
                            {
                                int px = cursor + c * scale + dx;
                                int qy = py + dy;
                                if (px >= 0 && px < tex.width && qy >= 0 && qy < tex.height)
                                    tex.SetPixel(px, qy, color);
                            }
                    }
                }
                cursor += 6 * scale;
            }
        }

        private static byte[] LedGlyph(char ch) => ch switch
        {
            '0' => new byte[] { 0x0E, 0x11, 0x13, 0x15, 0x19, 0x11, 0x0E },
            '1' => new byte[] { 0x04, 0x0C, 0x04, 0x04, 0x04, 0x04, 0x0E },
            '2' => new byte[] { 0x0E, 0x11, 0x01, 0x02, 0x04, 0x08, 0x1F },
            '3' => new byte[] { 0x1E, 0x01, 0x01, 0x0E, 0x01, 0x01, 0x1E },
            '4' => new byte[] { 0x02, 0x06, 0x0A, 0x12, 0x1F, 0x02, 0x02 },
            '5' => new byte[] { 0x1F, 0x10, 0x1E, 0x01, 0x01, 0x11, 0x0E },
            '6' => new byte[] { 0x06, 0x08, 0x10, 0x1E, 0x11, 0x11, 0x0E },
            '7' => new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x08, 0x08 },
            '8' => new byte[] { 0x0E, 0x11, 0x11, 0x0E, 0x11, 0x11, 0x0E },
            '9' => new byte[] { 0x0E, 0x11, 0x11, 0x0F, 0x01, 0x02, 0x0C },
            'A' => new byte[] { 0x0E, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 },
            'B' => new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x11, 0x11, 0x1E },
            'E' => new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x1F },
            'I' => new byte[] { 0x0E, 0x04, 0x04, 0x04, 0x04, 0x04, 0x0E },
            'L' => new byte[] { 0x10, 0x10, 0x10, 0x10, 0x10, 0x10, 0x1F },
            'N' => new byte[] { 0x11, 0x19, 0x15, 0x13, 0x11, 0x11, 0x11 },
            'P' => new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x10, 0x10, 0x10 },
            'R' => new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x14, 0x12, 0x11 },
            'S' => new byte[] { 0x0F, 0x10, 0x10, 0x0E, 0x01, 0x01, 0x1E },
            'T' => new byte[] { 0x1F, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04 },
            _ => new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 }
        };

        private void BuildTeamBench(Vector3 pos, float yawDeg, Material woodMat, Material frameMat)
        {
            var bench = new GameObject("TeamBench");
            bench.transform.SetParent(arenaRoot, false);
            bench.transform.localPosition = pos;
            bench.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            // Seat plank (0.45m height per craft guide scale)
            CreatePart(PrimitiveType.Cube, bench.transform, new Vector3(0f, 0.44f, 0f), new Vector3(3.4f, 0.07f, 0.44f), woodMat);
            // Backrest
            CreatePart(PrimitiveType.Cube, bench.transform, new Vector3(0f, 0.74f, -0.20f), new Vector3(3.4f, 0.26f, 0.06f), woodMat);
            // Legs
            CreatePart(PrimitiveType.Cube, bench.transform, new Vector3(-1.4f, 0.22f, 0f), new Vector3(0.08f, 0.44f, 0.38f), frameMat);
            CreatePart(PrimitiveType.Cube, bench.transform, new Vector3(0f, 0.22f, 0f), new Vector3(0.08f, 0.44f, 0.38f), frameMat);
            CreatePart(PrimitiveType.Cube, bench.transform, new Vector3(1.4f, 0.22f, 0f), new Vector3(0.08f, 0.44f, 0.38f), frameMat);
        }

        private void BuildRaftersAndJumbotron(
            Material trussMat,
            Material lampGlowMat,
            Material bodyMat,
            Material screenMat,
            Material goldMat,
            Material bannerNavy,
            Material bannerCrimson,
            Material bannerGold)
        {
            // Overhead steel trusses spanning court width
            float[] trussZs = { -9.2f, -5.2f, -1.2f, 2.8f };
            for (int i = 0; i < trussZs.Length; i++)
            {
                float z = trussZs[i];
                CreateBox($"CeilingTruss_{i}", new Vector3(0f, 7.65f, z), new Vector3(20.5f, 0.28f, 0.28f), trussMat);
                // Suspended arena light boxes
                CreateBox($"ArenaLampL_{i}", new Vector3(-4.2f, 7.36f, z), new Vector3(1.5f, 0.14f, 0.55f), lampGlowMat);
                CreateBox($"ArenaLampR_{i}", new Vector3(4.2f, 7.36f, z), new Vector3(1.5f, 0.14f, 0.55f), lampGlowMat);
            }

            // High-mounted rear jumbotron (y = 6.15m, well above backboard top 4.1m)
            CreateBox("JumbotronFrame", new Vector3(0f, 6.15f, -10.8f), new Vector3(6.6f, 1.95f, 0.45f), bodyMat);
            CreateBox("JumbotronScreen", new Vector3(0f, 6.15f, -10.56f), new Vector3(6.1f, 1.50f, 0.06f), screenMat);
            CreateBox("JumbotronTopTrim", new Vector3(0f, 7.06f, -10.55f), new Vector3(6.5f, 0.10f, 0.08f), goldMat);
            CreateBox("JumbotronBotTrim", new Vector3(0f, 5.24f, -10.55f), new Vector3(6.5f, 0.10f, 0.08f), goldMat);

            // Championship rafters banners (flanking left & right of jumbotron)
            Material[] banners = { bannerNavy, bannerGold, bannerCrimson, bannerNavy };
            for (int i = 0; i < 4; i++)
            {
                float x = (i < 2 ? -6.6f + i * 1.45f : 5.15f + (i - 2) * 1.45f);
                CreateBox($"RafterBanner_{i}", new Vector3(x, 6.05f, -11.3f), new Vector3(1.05f, 1.85f, 0.05f), banners[i]);
                CreateBox($"RafterBannerTrim_{i}", new Vector3(x, 6.95f, -11.27f), new Vector3(1.12f, 0.08f, 0.06f), goldMat);
            }
        }

        private void BuildArenaDustMotes()
        {
            var psGo = new GameObject("ArenaDustMotes");
            psGo.transform.SetParent(arenaRoot, false);
            psGo.transform.localPosition = new Vector3(0f, 4.2f, -4.5f);
            var ps = psGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = 8f;
            main.startSpeed = 0.08f;
            main.startSize = 0.045f;
            main.maxParticles = 60;
            main.startColor = new Color(0.95f, 0.92f, 0.82f, 0.22f);
            var emission = ps.emission;
            emission.rateOverTime = 8f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(14f, 4.5f, 11f);
            var renderer = psGo.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Sprites/Default");
                if (shader != null)
                {
                    var mat = new Material(shader);
                    mat.color = new Color(1f, 0.96f, 0.86f, 0.24f);
                    runtimeMaterials.Add(mat);
                    renderer.sharedMaterial = mat;
                }
            }
        }

        private GameObject CreateBox(string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(arenaRoot, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            var r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return go;
        }

        private void CreatePart(PrimitiveType primitive, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            var go = GameObject.CreatePrimitive(primitive);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            var r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private Material MakeMat(Color albedo, float metallic, float smoothness)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader);
            mat.color = albedo;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", albedo);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            runtimeMaterials.Add(mat);
            return mat;
        }

        private Material MakeEmissiveMat(Color albedo, Color emission)
        {
            var mat = MakeMat(albedo, 0.1f, 0.35f);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission);
            return mat;
        }
    }
}
