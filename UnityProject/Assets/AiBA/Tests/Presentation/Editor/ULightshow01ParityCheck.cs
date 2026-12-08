using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using AiBA.Presentation;
using UnityEditor;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// Narrow EditMode gate for U-LIGHTSHOW-01 (unique volumetric beam writer + Web column counts/strength/pause clock).
    /// Compile/EditMode only — does NOT claim experience 1:1 or G4. Hand to Marvis for review.
    /// Entry: -executeMethod AiBA.Tests.Presentation.ULightshow01ParityCheck.Run
    /// </summary>
    public static class ULightshow01ParityCheck
    {
        public const string ReportPath = "artifacts/g2-ulightshow01/g2-run.txt";

        [MenuItem("AiBA/Verify/U-LIGHTSHOW-01 Volumetric Beam Gate")]
        public static void Run()
        {
            var failures = new List<string>();
            var created = new List<GameObject>();
            try
            {
                CheckShaderBeamTime(failures);
                CheckIndoorArenaUniqueWriter(failures, created);
                CheckCompetingWritersDisabled(failures, created);
            }
            catch (Exception ex)
            {
                failures.Add("Unhandled: " + ex.GetType().Name + ": " + ex.Message);
            }
            finally
            {
                for (int i = 0; i < created.Count; i++)
                {
                    if (created[i] != null) UnityEngine.Object.DestroyImmediate(created[i]);
                }
            }

            var sb = new StringBuilder();
            sb.AppendLine("U-LIGHTSHOW-01 G2 gate  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("experience: 待复核 (compile/EditMode only; not 1:1 / not G4)");
            if (failures.Count == 0) sb.AppendLine("RESULT: PASS");
            else
            {
                sb.AppendLine("RESULT: FAIL  count=" + failures.Count);
                for (int i = 0; i < failures.Count; i++) sb.AppendLine("  - " + failures[i]);
            }

            WriteReport(sb.ToString());
            if (failures.Count > 0)
            {
                Debug.LogError("[AiBA][G2][U-LIGHTSHOW-01] FAIL:\n" + sb);
                throw new InvalidOperationException("[AiBA][G2][U-LIGHTSHOW-01] FAIL: " + failures.Count + " check(s). See " + ReportPath);
            }
            Debug.Log("[AiBA][G2][U-LIGHTSHOW-01] PASS: unique writer / column counts / strength / fog / competing writers off");
        }

        static void CheckShaderBeamTime(List<string> failures)
        {
            var sh = Resources.Load<Shader>("AiBA/Shaders/ArenaVolumetricBeam") ?? Shader.Find("AiBA/ArenaVolumetricBeam");
            if (sh == null)
            {
                failures.Add("ArenaVolumetricBeam shader missing");
                return;
            }
            var mat = new Material(sh);
            if (!mat.HasProperty("_BeamTime"))
                failures.Add("ArenaVolumetricBeam missing _BeamTime (pauseable Web uTime port)");
            if (!mat.HasProperty("_Strength"))
                failures.Add("ArenaVolumetricBeam missing _Strength");
            UnityEngine.Object.DestroyImmediate(mat);
        }

        static void CheckIndoorArenaUniqueWriter(List<string> failures, List<GameObject> created)
        {
            var host = new GameObject("ULightshow01_IndoorArenaHost");
            created.Add(host);
            var atm = host.AddComponent<IndoorArenaAtmosphere>();
            // Batchmode/EditMode can Awake before shader import finishes and leave built=true with 0 beams.
            // Force a clean rebuild now that CheckShaderBeamTime proved Resources.Load works.
            ForceRebuildAtmosphere(atm);
            if (atm.IndoorVolumetricBeamCount != 2)
                failures.Add("Indoor volumetric beam count expected 2, got " + atm.IndoorVolumetricBeamCount);
            if (atm.TheaterVolumetricBeamCount != 3)
                failures.Add("Theater volumetric beam count expected 3, got " + atm.TheaterVolumetricBeamCount);
            if (Mathf.Abs(atm.IndoorBeamMaterialStrength - IndoorArenaAtmosphere.IndoorBeamStrength) > 1e-5f)
                failures.Add("Indoor _Strength expected " + IndoorArenaAtmosphere.IndoorBeamStrength + ", got " + atm.IndoorBeamMaterialStrength);
            if (Mathf.Abs(atm.TheaterBeamMaterialStrength - IndoorArenaAtmosphere.TheaterBeamStrength) > 1e-5f)
                failures.Add("Theater _Strength expected " + IndoorArenaAtmosphere.TheaterBeamStrength + ", got " + atm.TheaterBeamMaterialStrength);

            atm.SetTheaterMode(false);
            if (!atm.IndoorBeamsActive)
                failures.Add("Indoor mode must keep IndoorVolumetricBeams active (unique writer)");
            if (atm.TheaterBeamsActive)
                failures.Add("Indoor mode must deactivate TheaterVolumetricBeams");

            atm.SetTheaterMode(true);
            if (!atm.TheaterBeamsActive)
                failures.Add("Theater mode must keep TheaterVolumetricBeams active (unique writer)");
            if (atm.IndoorBeamsActive)
                failures.Add("Theater mode must deactivate IndoorVolumetricBeams");
            // Linear retune of the gamma-era Web fog (was near 2.5 / far 26.5 / #233142).
            if (Mathf.Abs(RenderSettings.fogStartDistance - 8.5f) > 1e-4f)
                failures.Add("Theater fog near expected 8.5, got " + RenderSettings.fogStartDistance);
            if (Mathf.Abs(RenderSettings.fogEndDistance - 48f) > 1e-4f)
                failures.Add("Theater fog far expected 48, got " + RenderSettings.fogEndDistance);

            float c0 = atm.AtmosphereClock;
            atm.AdvanceAtmosphereClock(0.5f);
            if (atm.AtmosphereClock < c0 + 0.49f)
                failures.Add("AtmosphereClock must advance when dt>0 (Web theaterClock)");
            float c1 = atm.AtmosphereClock;
            atm.AdvanceAtmosphereClock(0f);
            if (Mathf.Abs(atm.AtmosphereClock - c1) > 1e-6f)
                failures.Add("AtmosphereClock must freeze when dt=0 (PIT-02 pause path)");
        }

        static void CheckCompetingWritersDisabled(List<string> failures, List<GameObject> created)
        {
            var theaterHost = new GameObject("ULightshow01_Theater90sRigHost");
            created.Add(theaterHost);
            var rig = theaterHost.AddComponent<Theater90sVolumetricRig>();
            rig.ForceActivateForVerify(theaterHost.transform);
            if (rig.ShaftCount != 0)
                failures.Add("Theater90sVolumetricRig ShaftCount must be 0 (beams subordinated to IndoorArenaAtmosphere); got " + rig.ShaftCount);

            var showHost = new GameObject("ULightshow01_BeamShowHost");
            created.Add(showHost);
            var show = showHost.AddComponent<ArenaBillboardAndBeamShowController>();
            var venue = new GameObject("ULightshow01_DummyVenue");
            created.Add(venue);
            show.BindVenue(venue, theater: false);
            if (show.BeamCount != 0)
                failures.Add("ArenaBillboardAndBeamShowController indoor BeamCount must be 0 (no Spot/Quad shafts); got " + show.BeamCount);
            show.BindVenue(venue, theater: true);
            if (show.BeamCount != 0)
                failures.Add("ArenaBillboardAndBeamShowController theater BeamCount must be 0 (no Spot/Quad shafts); got " + show.BeamCount);
        }

        static void ForceRebuildAtmosphere(IndoorArenaAtmosphere atm)
        {
            var builtField = typeof(IndoorArenaAtmosphere).GetField("built", BindingFlags.NonPublic | BindingFlags.Instance);
            if (builtField != null) builtField.SetValue(atm, false);
            var existing = atm.transform.Find("IndoorArenaAtmosphereRoot");
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing.gameObject);
            atm.BuildIfNeeded();
        }

        static void WriteReport(string body)
        {
            string[] targets =
            {
                ReportPath,
                Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ReportPath))
            };
            for (int i = 0; i < targets.Length; i++)
            {
                string path = targets[i];
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(path, body);
                Debug.Log("[AiBA][G2][U-LIGHTSHOW-01] wrote " + path);
            }
        }
    }
}
