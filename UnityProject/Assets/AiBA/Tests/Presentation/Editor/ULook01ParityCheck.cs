using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEditor;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// Narrow EditMode gate for U-LOOK-01 (ball bump/roughness, visual rim tube/paint, net vs chain).
    /// Compile/EditMode only — does NOT claim experience 1:1 or G4. Hand to Marvis.
    /// Entry: -executeMethod AiBA.Tests.Presentation.ULook01ParityCheck.Run
    /// </summary>
    public static class ULook01ParityCheck
    {
        public const string ReportPath = "artifacts/g2-ulook01/g2-run.txt";

        [MenuItem("AiBA/Verify/U-LOOK-01 Ball Rim Net Gate")]
        public static void Run()
        {
            var failures = new List<string>();
            var created = new List<GameObject>();
            try
            {
                CheckConstants(failures);
                CheckBallMaterial(failures);
                CheckRimAndNetForVenues(failures, created);
            }
            catch (Exception ex)
            {
                failures.Add("Unhandled: " + ex.GetType().Name + ": " + ex.Message);
            }
            finally
            {
                for (int i = 0; i < created.Count; i++)
                    if (created[i] != null) UnityEngine.Object.DestroyImmediate(created[i]);
                HoopLookParity.InvalidateCaches();
            }

            var sb = new StringBuilder();
            sb.AppendLine("U-LOOK-01 G2 gate  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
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
                Debug.LogError("[AiBA][G2][U-LOOK-01] FAIL:\n" + sb);
                throw new InvalidOperationException("[AiBA][G2][U-LOOK-01] FAIL: " + failures.Count + " check(s). See " + ReportPath);
            }
            Debug.Log("[AiBA][G2][U-LOOK-01] PASS: visual tube/paint/net/chain + ball roughness/bump constants");
        }

        static void CheckConstants(List<string> failures)
        {
            if (Mathf.Abs(TrainingGymConfig.VisualRimTubeRadius - 0.0135f) > 1e-6f)
                failures.Add("VisualRimTubeRadius expected 0.0135, got " + TrainingGymConfig.VisualRimTubeRadius);
            if (Mathf.Abs(TrainingGymConfig.RimCenterlineRadius - 0.30f) > 1e-6f)
                failures.Add("RimCenterlineRadius expected 0.30, got " + TrainingGymConfig.RimCenterlineRadius);
            // Physics tube must remain 0.035 for RackRushContractCheck / ball-physics parity.
            if (Mathf.Abs(TrainingGymConfig.RimTubeRadius - 0.035f) > 1e-6f)
                failures.Add("Physics RimTubeRadius expected 0.035 (unchanged), got " + TrainingGymConfig.RimTubeRadius);
            if (Mathf.Abs(TrainingGymConfig.NetRopeRadius - 0.0065f) > 1e-6f)
                failures.Add("NetRopeRadius expected 0.0065, got " + TrainingGymConfig.NetRopeRadius);
            if (TrainingGymConfig.NetCols != 12 || TrainingGymConfig.NetRows != 6)
                failures.Add("NET cols/rows expected 12/6");
            if (Mathf.Abs(BasketballFactory.VisualDiameter - 0.2496f) > 1e-5f)
                failures.Add("VisualDiameter expected 0.2496, got " + BasketballFactory.VisualDiameter);
            if (!HoopLookParity.UsesChainNet(VenuePresetKind.WalkingCastle)
                || !HoopLookParity.UsesChainNet(VenuePresetKind.FlowerCourt)
                || HoopLookParity.UsesChainNet(VenuePresetKind.LunarCrater)
                || HoopLookParity.UsesChainNet(VenuePresetKind.Indoor))
                failures.Add("UsesChainNet mismatch vs Web (castle/flower/rain/xmas only; lunar/indoor cloth)");
        }

        static void CheckBallMaterial(List<string> failures)
        {
            BasketballFactory.InvalidateSharedMaterial();
            var mat = BasketballFactory.SharedMaterial;
            if (mat == null)
            {
                failures.Add("BasketballFactory.SharedMaterial null");
                return;
            }
            float gloss = mat.HasProperty("_Glossiness") ? mat.GetFloat("_Glossiness")
                : (mat.HasProperty("_Smoothness") ? mat.GetFloat("_Smoothness") : -1f);
            if (Mathf.Abs(gloss - 0.32f) > 0.02f)
                failures.Add("Ball dry gloss/smoothness expected ~0.32 (Web roughness 0.68), got " + gloss);
            if (mat.HasProperty("_BumpScale"))
            {
                float bump = mat.GetFloat("_BumpScale");
                if (bump < 0.2f || bump > 0.7f)
                    failures.Add("Ball _BumpScale expected soft leather range ~0.42, got " + bump);
            }
            else failures.Add("Ball material missing _BumpScale");
            if (Mathf.Abs(BallWetHeatLookController.BaseGloss - 0.32f) > 1e-5f)
                failures.Add("BallWetHeatLookController.BaseGloss must match dry 0.32, got " + BallWetHeatLookController.BaseGloss);
        }

        static void CheckRimAndNetForVenues(List<string> failures, List<GameObject> created)
        {
            var host = new GameObject("ULook01_HoopHost");
            created.Add(host);
            var hoop = new GameObject("NearHoopAssembly");
            hoop.transform.SetParent(host.transform, false);
            created.Add(hoop);

            // Indoor: cloth net, orange-ish rim, visual tube mesh bounds.
            HoopLookParity.Apply(VenuePresetKind.Indoor);
            var rim = GameObject.Find("RimTorus");
            if (rim == null) { failures.Add("RimTorus missing after Apply(Indoor)"); return; }
            var mf = rim.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null)
                failures.Add("RimTorus missing visual mesh");
            else
            {
                var b = mf.sharedMesh.bounds;
                // major 0.30 + tube 0.0135 → extents.x ≈ 0.3135
                if (b.extents.x < 0.30f || b.extents.x > 0.34f)
                    failures.Add("Visual rim mesh extents.x expected ~0.3135 (R+tube), got " + b.extents.x);
                if (b.extents.y < 0.012f || b.extents.y > 0.02f)
                    failures.Add("Visual rim mesh extents.y (tube) expected ~0.0135, got " + b.extents.y);
            }
            var rimMat = rim.GetComponent<MeshRenderer>()?.sharedMaterial;
            if (rimMat != null && rimMat.HasProperty("_Color"))
            {
                Color c = rimMat.GetColor("_Color");
                // indoor finish 0xb33e22
                if (c.r < 0.55f || c.g > 0.40f)
                    failures.Add("Indoor rim color not in orange powder-coat range, got " + c);
            }

            var net = GameObject.Find("HoopNet");
            if (net == null) failures.Add("HoopNet missing");
            else
            {
                int beams = net.transform.childCount;
                if (beams < 100) // 12*6*2 = 144
                    failures.Add("HoopNet diamond beams expected >=100 (12x6x2), got " + beams);
                var rs = net.GetComponentsInChildren<Renderer>();
                bool anyOn = false;
                for (int i = 0; i < rs.Length; i++) if (rs[i].enabled) anyOn = true;
                if (!anyOn) failures.Add("Indoor cloth net renderers should be enabled");
            }

            // FlowerCourt: chain on, cloth off
            HoopLookParity.Apply(VenuePresetKind.FlowerCourt);
            net = GameObject.Find("HoopNet");
            if (net != null)
            {
                var rs = net.GetComponentsInChildren<Renderer>();
                for (int i = 0; i < rs.Length; i++)
                    if (rs[i].enabled) { failures.Add("FlowerCourt must hide cloth net renderers"); break; }
            }
            var chain = GameObject.Find("venueNearChainNet");
            if (chain == null || !chain.activeInHierarchy)
                failures.Add("FlowerCourt missing active venueNearChainNet");
            else if (chain.transform.childCount < 50)
                failures.Add("FlowerCourt chain links too few: " + chain.transform.childCount);

            // Lunar: cloth on, not chain venue
            HoopLookParity.Apply(VenuePresetKind.LunarCrater);
            if (HoopLookParity.UsesChainNet(VenuePresetKind.LunarCrater))
                failures.Add("Lunar must not be UsesChainNet");
            net = GameObject.Find("HoopNet");
            if (net != null)
            {
                var rs = net.GetComponentsInChildren<Renderer>();
                bool anyOn = false;
                for (int i = 0; i < rs.Length; i++) if (rs[i].enabled) anyOn = true;
                if (!anyOn) failures.Add("Lunar cloth net should remain visible");
            }
            chain = GameObject.Find("venueNearChainNet");
            if (chain != null && chain.activeInHierarchy)
                failures.Add("Lunar must not keep venueNearChainNet active");
        }

        static void WriteReport(string body)
        {
            string dir = Path.GetDirectoryName(ReportPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(ReportPath, body);
            Debug.Log("[AiBA][G2][U-LOOK-01] wrote " + Path.GetFullPath(ReportPath));
        }
    }
}
