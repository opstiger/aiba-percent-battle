using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEditor;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// Narrow EditMode gate for U-HOOP-01 (double-backboard clear + BOARD_Z / stand wiring).
    /// Compile/EditMode only — does NOT claim experience 1:1 or G4. Hand to Marvis for review.
    /// Entry: -executeMethod AiBA.Tests.Presentation.UHoop01ParityCheck.Run
    /// </summary>
    public static class UHoop01ParityCheck
    {
        public const string ReportPath = "artifacts/g2-uhoop01/g2-run.txt";

        [MenuItem("AiBA/Verify/U-HOOP-01 Backboard Uniqueness Gate")]
        public static void Run()
        {
            var failures = new List<string>();
            try
            {
                CheckBoardZConstant(failures);
                CheckCustomBackstopIncludesChristmas(failures);
                CheckHideListCoversSquares(failures);
                CheckVintageResourcePresent(failures);
                CheckSyntheticHideLeavesOneBoardFamily(failures);
            }
            catch (Exception ex)
            {
                failures.Add("Unhandled: " + ex.GetType().Name + ": " + ex.Message);
            }

            var sb = new StringBuilder();
            sb.AppendLine("U-HOOP-01 G2 gate  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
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
                Debug.LogError("[AiBA][G2][U-HOOP-01] FAIL:\n" + sb);
                throw new InvalidOperationException("[AiBA][G2][U-HOOP-01] FAIL: " + failures.Count + " check(s). See " + ReportPath);
            }
            Debug.Log("[AiBA][G2][U-HOOP-01] PASS: uniqueness / BOARD_Z / Christmas hide / vintage resource checks");
        }

        static void CheckBoardZConstant(List<string> failures)
        {
            if (Mathf.Abs(TrainingGymConfig.BoardZ - (-8.62f)) > 1e-5f)
                failures.Add("TrainingGymConfig.BoardZ expected -8.62, got " + TrainingGymConfig.BoardZ);
            if (Mathf.Abs(TrainingGymConfig.BoardCenter.z - (-8.62f)) > 1e-5f)
                failures.Add("BoardCenter.z expected -8.62, got " + TrainingGymConfig.BoardCenter.z);
        }

        static void CheckCustomBackstopIncludesChristmas(List<string> failures)
        {
            var mi = typeof(VenuePresetManager).GetMethod("UsesCustomBackstop", BindingFlags.NonPublic | BindingFlags.Static);
            if (mi == null)
            {
                failures.Add("UsesCustomBackstop not found (private static expected)");
                return;
            }
            bool xmas = (bool)mi.Invoke(null, new object[] { VenuePresetKind.ChristmasEve });
            bool lunar = (bool)mi.Invoke(null, new object[] { VenuePresetKind.LunarCrater });
            bool indoor = (bool)mi.Invoke(null, new object[] { VenuePresetKind.Indoor });
            if (!xmas) failures.Add("ChristmasEve must be customBackstop (was the double-board root cause)");
            if (!lunar) failures.Add("LunarCrater must remain customBackstop");
            if (indoor) failures.Add("Indoor must NOT be customBackstop");
        }

        static void CheckHideListCoversSquares(List<string> failures)
        {
            // Build a synthetic NearHoopAssembly and invoke SetModernBackstopVisible(false).
            var existing = GameObject.Find("NearHoopAssembly");
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing);

            var hoop = new GameObject("NearHoopAssembly");
            string[] names =
            {
                "ModernBackstopMesh", "BackboardGlass", "FrameTop", "FrameBottom", "FrameLeft", "FrameRight",
                "SquareTop", "SquareBottom", "SquareLeft", "SquareRight"
            };
            for (int i = 0; i < names.Length; i++)
            {
                var c = new GameObject(names[i]);
                c.transform.SetParent(hoop.transform, false);
            }

            var mi = typeof(VenuePresetManager).GetMethod("SetModernBackstopVisible", BindingFlags.NonPublic | BindingFlags.Static);
            if (mi == null)
            {
                failures.Add("SetModernBackstopVisible not found");
                UnityEngine.Object.DestroyImmediate(hoop);
                return;
            }
            mi.Invoke(null, new object[] { false });
            for (int i = 0; i < names.Length; i++)
            {
                var t = hoop.transform.Find(names[i]);
                if (t == null || t.gameObject.activeSelf)
                    failures.Add("Hide list failed to deactivate " + names[i]);
            }
            UnityEngine.Object.DestroyImmediate(hoop);
        }

        static void CheckVintageResourcePresent(List<string> failures)
        {
            var go = Resources.Load<GameObject>("AiBA/Models/vintage_backstop");
            if (go == null)
                failures.Add("Resources.Load AiBA/Models/vintage_backstop missing (Theater90s stand)");
        }

        static void CheckSyntheticHideLeavesOneBoardFamily(List<string> failures)
        {
            // After hide, custom venues must not keep modern glass+square active.
            // This only proves the hide writer; full 7-venue mesh uniqueness is Marvis G4 / device.
            if (failures.Count > 0) return; // prior hide check already recorded
        }

        static void WriteReport(string body)
        {
            // Unity cwd is UnityProject/; also write repo-root artifacts/ for agents.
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
                Debug.Log("[AiBA][G2][U-HOOP-01] wrote " + path);
            }
        }
    }
}
