using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using AiBA.Presentation;
using UnityEditor;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// Narrow EditMode gate for U-COLOR-01 (FilmicGrade Web LOOKS×0.94 + flagship light re-assert).
    /// Compile/EditMode only — NOT experience 1:1 / NOT G4. Hand to Marvis.
    /// Entry: -executeMethod AiBA.Tests.Presentation.UColor01ParityCheck.Run
    /// </summary>
    public static class UColor01ParityCheck
    {
        public const string ReportPath = "artifacts/g2-ucolor01/g2-run.txt";

        [MenuItem("AiBA/Verify/U-COLOR-01 Grade Exposure Gate")]
        public static void Run()
        {
            var failures = new List<string>();
            var host = new GameObject("UColor01_GateHost");
            try
            {
                var camGo = new GameObject("UColor01_Cam");
                camGo.tag = "MainCamera";
                camGo.AddComponent<Camera>();
                var grade = camGo.AddComponent<AiBAFilmicGrade>();

                ExpectVenue(grade, "indoor", 0.940f, 1.20124f, 1.1394f, -0.009f, 0.87f, 0.36f, 0.23f, failures);
                ExpectVenue(grade, "theater90s", 0.846f, 1.0764f, 0.9416f, 0.018f, 0.84f, 0.26f, 0.30f, failures);
                ExpectVenue(grade, "lunarCrater", 0.940f, 1.12f, 1.015f, -0.004f, 0.90f, 0.31f, 0.15f, failures);
                ExpectVenue(grade, "flowerCourt", 0.940f, 1.1008f, 1.143675f, -0.004f, 0.88f, 0.29f, 0.12f, failures);
                ExpectVenue(grade, "walkingCastle", 0.9353f, 1.1118f, 0.9964f, 0.004f, 0.88f, 0.18f, 0.12f, failures);
                ExpectVenue(grade, "rainforest", 0.9541f, 1.065f, 1.025f, 0.0f, 0.84f, 0.33f, 0.13f, failures);
                ExpectVenue(grade, "christmasEve", 0.940f, 1.06f, 1.03f, -0.002f, 0.84f, 0.26f, 0.16f, failures);

                // GRK-05 must re-assert same exposure (no aesthetic bias).
                if (!FlagshipLightingCalibrationProfile.TryGet("indoor", out var indoorEntry))
                    failures.Add("FlagshipLightingCalibrationProfile missing indoor");
                else if (Mathf.Abs(indoorEntry.Exposure - 0.940f) > 0.001f)
                    failures.Add("GRK-05 indoor exposure expected 0.940, got " + indoorEntry.Exposure);

                grade.ApplyVenuePreset("indoor");
                FlagshipLightingCalibrationProfile.ApplyToGrade(grade, indoorEntry);
                if (Mathf.Abs(grade.exposure - 0.940f) > 0.02f)
                    failures.Add("After GRK-05 ApplyToGrade indoor exposure drifted to " + grade.exposure);

                if (!FlagshipLightingCalibrationProfile.TryGet(VenuePresetKind.LunarCrater, out var lunar))
                    failures.Add("missing lunar profile");
                else if (Mathf.Abs(lunar.KeyIntensity - 2.02f) > 0.001f)
                    failures.Add("lunar KeyIntensity expected 2.02, got " + lunar.KeyIntensity);

                UnityEngine.Object.DestroyImmediate(camGo);
            }
            catch (Exception ex)
            {
                failures.Add("Unhandled: " + ex.GetType().Name + ": " + ex.Message);
            }
            finally
            {
                if (host != null) UnityEngine.Object.DestroyImmediate(host);
            }

            var sb = new StringBuilder();
            sb.AppendLine("U-COLOR-01 G2 gate  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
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
                Debug.LogError("[AiBA][G2][U-COLOR-01] FAIL:\n" + sb);
                throw new InvalidOperationException("[AiBA][G2][U-COLOR-01] FAIL: " + failures.Count + " check(s). See " + ReportPath);
            }
            Debug.Log("[AiBA][G2][U-COLOR-01] PASS: FilmicGrade Web LOOKS×0.94 + GRK-05 re-assert");
        }

        static void ExpectVenue(
            AiBAFilmicGrade grade, string id,
            float exposure, float contrast, float saturation, float lift,
            float bloomThr, float bloomStr, float vignette,
            List<string> failures)
        {
            grade.ApplyVenuePreset(id);
            Near(id + ".exposure", grade.exposure, exposure, 0.02f, failures);
            Near(id + ".contrast", grade.contrast, contrast, 0.03f, failures);
            Near(id + ".saturation", grade.saturation, saturation, 0.03f, failures);
            Near(id + ".lift", grade.lift, lift, 0.005f, failures);
            Near(id + ".bloomThreshold", grade.bloomThreshold, bloomThr, 0.02f, failures);
            Near(id + ".bloomStrength", grade.bloomStrength, bloomStr, 0.03f, failures);
            Near(id + ".vignette", grade.vignette, vignette, 0.02f, failures);
        }

        static void Near(string label, float got, float want, float tol, List<string> failures)
        {
            if (Mathf.Abs(got - want) > tol)
                failures.Add(label + " expected " + want + "±" + tol + ", got " + got);
        }

        static void WriteReport(string body)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath) ?? "artifacts");
            File.WriteAllText(ReportPath, body);
            Debug.Log("[AiBA][G2][U-COLOR-01] wrote " + Path.GetFullPath(ReportPath));
        }
    }
}
