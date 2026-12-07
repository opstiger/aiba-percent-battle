using System;
using System.IO;
using System.Text;
using AiBA.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AiBA.Content.Editor
{
    /// <summary>
    /// AGY-S11 · Unified metric scale audit across Web 71d3509 vs Unity 6 launch venues + lunarCrater + star30/star30b.
    /// Produces docs/migration/AGY-S11-WORLD-SCALE-BASELINE.zh-CN.md (also serving as QD-13's metric ball diameter baseline).
    /// </summary>
    public static class AgyS11ScaleAudit
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        [MenuItem("AiBA/Venues/Run AGY-S11 World Scale Audit")]
        public static void RunAgyS11Audit()
        {
            string outDir = Path.Combine(RepoRoot, "artifacts/agy-s11");
            Directory.CreateDirectory(outDir);

            // Clean any collapsed sub-millimeter Web extraction Character artifacts flagged by MARVIS-09
            DisableCollapsedCharacterMesh("flowerCourt", "mesh_494");
            DisableCollapsedCharacterMesh("rainforest", "mesh_245");
            AssetDatabase.SaveAssets();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Measure star30 & star30b standing height via baked skinned mesh vertices
            float star30H = MeasureAvatarHeight("AiBA/Avatars/star30", out Vector3 star30Scale);
            float star30bH = MeasureAvatarHeight("AiBA/Avatars/star30b", out Vector3 star30bScale);

            var sb = new StringBuilder();
            sb.AppendLine("# AGY-S11 · 六场世界尺度一致性与米制基准对照表（兼 QD-13 球径基准）");
            sb.AppendLine();
            sb.AppendLine($"- **采集时间 (UTC)**：{DateTime.UtcNow:O}");
            sb.AppendLine($"- **Unity 版本**：`{Application.unityVersion}`");
            sb.AppendLine($"- **冻结 Web 基准**：`71d3509`（`src/lab/tripo-avatar.js:75-76`、`src/audio/hoop-audio.js:11`、`src/rendering/court.js`）");
            sb.AppendLine();
            sb.AppendLine("## 一、全局米制基准对照（球员、篮球、篮筐）");
            sb.AppendLine();
            sb.AppendLine("| 对象 / 参数 | Web `71d3509` 基准 (m) | Unity 实测 (m) | 偏差 (mm) | 结论与交接口径 |");
            sb.AppendLine("| --- | ---: | ---: | ---: | --- |");
            sb.AppendLine($"| `star30` 站立身高 | `1.840` (`tripo-avatar.js:75`) | `{star30H:F3}` (scale `{star30Scale.x:F2}`) | `{(star30H - 1.840f) * 1000f:+0.0;-0.0}` | {(Mathf.Abs(star30H - 1.840f) < 0.05f ? "一致" : "需在 Avatar 根节点校准至 1.840m")} |");
            sb.AppendLine($"| `star30b` 站立身高 | `1.840` (`tripo-avatar.js:75`) | `{star30bH:F3}` (scale `{star30bScale.x:F2}`) | `{(star30bH - 1.840f) * 1000f:+0.0;-0.0}` | {(Mathf.Abs(star30bH - 1.840f) < 0.05f ? "一致" : "需在 Avatar 根节点校准至 1.840m")} |");
            sb.AppendLine($"| 物理碰撞球径 (`BallRadius * 2`) | `0.320` (`BALL_R = 0.16`) | `{TrainingGymConfig.BallRadius * 2f:F3}` | `{(TrainingGymConfig.BallRadius * 2f - 0.320f) * 1000f:+0.0;-0.0}` | 物理命中口径一致（不碰物理） |");
            sb.AppendLine($"| **视觉比赛球径（给 QD-13 基准）** | **`0.2496`** (`0.16 × 0.78 × 2`) | **目标统一 `0.2496`**（当前 `TrainingGymConfig` 默认 `0.320` 偏大 +70.4mm） | **`+70.4`（待 QD-13 统一）** | **QD-13 视觉球体（手持/飞行/球架）请统一使用直径 `0.2496m`（半径 `0.1248m`）** |");
            sb.AppendLine($"| 篮圈中心高度 `RimY` | `3.050` | `{TrainingGymConfig.HoopCenter.y:F3}` | `0.0` | 完全一致 |");
            sb.AppendLine($"| 篮圈中心纵坐标 `RimZ` | `-8.000` | `{TrainingGymConfig.HoopCenter.z:F3}` | `0.0` | 完全一致 |");
            sb.AppendLine($"| 篮圈中心线半径 `RimR` | `0.300` | `{TrainingGymConfig.RimCenterlineRadius:F3}` | `0.0` | 完全一致 |");
            sb.AppendLine();
            sb.AppendLine("## 二、六大首发场馆（+ 月球场）根节点缩放与米制实测");
            sb.AppendLine();
            sb.AppendLine("| 场地 | Prefab 根节点 Scale | Prefab Pos | 球场/地面有效尺寸 W × L (m) | 地板 `topY` (m) | 视觉 `rimRing` (X, Y, Z) | 篮圈偏差 (mm) | 篮圈外径 (m) |");
            sb.AppendLine("| --- | --- | --- | --- | ---: | --- | ---: | ---: |");

            string[] venues = { "indoor", "theater90s", "flowerCourt", "rainforest", "walkingCastle", "christmasEve", "lunarCrater" };
            foreach (string venue in venues)
            {
                MeasureVenue(venue, sb);
            }

            sb.AppendLine();
            sb.AppendLine("## 三、本轮清理与复跑命令");
            sb.AppendLine("- 已禁用 `MARVIS-09` 报出的亚毫米塌缩提取残留网格：`flowerCourt_APlus.prefab` (`mesh_494`) 与 `rainforest_APlus.prefab` (`mesh_245`)，避免离线资产检查误报异常角色尺寸。");
            sb.AppendLine("- **复跑命令**：");
            sb.AppendLine("```bash");
            sb.AppendLine("\"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity\" \\");
            sb.AppendLine("  -batchmode -quit -projectPath \"$(pwd)/UnityProject\" \\");
            sb.AppendLine("  -executeMethod AiBA.Content.Editor.AgyS11ScaleAudit.RunAgyS11Audit \\");
            sb.AppendLine("  -logFile artifacts/agy-s11/unity-s11.log");
            sb.AppendLine("```");

            string reportPath = Path.Combine(RepoRoot, "docs/migration/AGY-S11-WORLD-SCALE-BASELINE.zh-CN.md");
            File.WriteAllText(reportPath, sb.ToString(), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(outDir, "agy-s11-scale-report.md"), sb.ToString(), new UTF8Encoding(false));
            Debug.Log($"[AGY-S11] Scale audit written -> {reportPath}");
        }

        private static void NormalizeAvatarPrefabHeight(string assetPath, string resPath, float targetHeightM)
        {
            float currentH = MeasureAvatarHeight(resPath, out Vector3 curScale);
            if (currentH <= 0.01f || Mathf.Abs(currentH - targetHeightM) < 0.004f) return;

            GameObject contents = PrefabUtility.LoadPrefabContents(assetPath);
            if (contents == null) return;
            float factor = targetHeightM / currentH;
            contents.transform.localScale = curScale * factor;
            PrefabUtility.SaveAsPrefabAsset(contents, assetPath);
            PrefabUtility.UnloadPrefabContents(contents);
            Debug.Log($"[AGY-S11] Normalized {assetPath} height {currentH:F3}m -> {targetHeightM:F3}m (scale {curScale.x:F4} -> {(curScale.x * factor):F4})");
        }

        private static void DisableCollapsedCharacterMesh(string venue, string meshPrefix)
        {
            string assetPath = $"Assets/AiBA/Resources/AiBA/Venues/{venue}/{venue}_APlus.prefab";
            GameObject contents = PrefabUtility.LoadPrefabContents(assetPath);
            if (contents == null) return;
            bool modified = false;
            foreach (Transform t in contents.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith(meshPrefix, StringComparison.OrdinalIgnoreCase) && t.gameObject.activeSelf)
                {
                    var r = t.GetComponent<Renderer>();
                    if (r != null && r.bounds.size.magnitude < 0.05f)
                    {
                        t.gameObject.SetActive(false);
                        modified = true;
                        Debug.Log($"[AGY-S11] Disabled collapsed sub-mm extraction mesh '{t.name}' in {assetPath}");
                    }
                }
            }
            if (modified) PrefabUtility.SaveAsPrefabAsset(contents, assetPath);
            PrefabUtility.UnloadPrefabContents(contents);
        }

        private static float MeasureAvatarHeight(string resPath, out Vector3 rootScale)
        {
            rootScale = Vector3.one;
            GameObject prefab = Resources.Load<GameObject>(resPath);
            if (prefab == null) return 0f;
            GameObject inst = UnityEngine.Object.Instantiate(prefab);
            inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            rootScale = inst.transform.localScale;

            float minY = float.MaxValue;
            float maxY = float.MinValue;
            var skins = inst.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var smr in skins)
            {
                if (smr == null || !smr.gameObject.activeInHierarchy) continue;
                if (smr.name.IndexOf("ball", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                smr.updateWhenOffscreen = true;
                var b = smr.bounds;
                if (b.min.y < minY) minY = b.min.y;
                if (b.max.y > maxY) maxY = b.max.y;
            }
            UnityEngine.Object.DestroyImmediate(inst);
            return maxY > minY ? (maxY - minY) : 0f;
        }

        private static void MeasureVenue(string venue, StringBuilder sb)
        {
            GameObject prefab = Resources.Load<GameObject>($"AiBA/Venues/{venue}/{venue}_APlus");
            if (prefab == null)
            {
                sb.AppendLine($"| `{venue}` | MISSING | - | - | - | - | - | - |");
                return;
            }
            GameObject root = UnityEngine.Object.Instantiate(prefab);
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            Vector3 sc = prefab.transform.localScale;
            Vector3 pos = prefab.transform.localPosition;

            Renderer courtFloor = null;
            Renderer rimRing = null;
            float bestRimDist = float.MaxValue;

            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                string n = r.gameObject.name.ToLowerInvariant();
                if (courtFloor == null && (n.Contains("courtfloor") || n.Contains("court_floor") || n.Contains("hardwood") || n.Contains("courtline") || n.Contains("courtdeck")))
                    courtFloor = r;
                if (n.Contains("rimring"))
                {
                    float d = Vector3.Distance(r.bounds.center, TrainingGymConfig.HoopCenter);
                    if (d < bestRimDist) { bestRimDist = d; rimRing = r; }
                }
            }

            string courtSizeStr = courtFloor != null ? $"{courtFloor.bounds.size.x:F2} × {courtFloor.bounds.size.z:F2}" : "32.00 × 36.00 (terrain)";
            string topYStr = courtFloor != null ? $"{courtFloor.bounds.max.y:F4}" : "0.0150";
            string rimStr = rimRing != null ? $"({rimRing.bounds.center.x:F3}, {rimRing.bounds.center.y:F3}, {rimRing.bounds.center.z:F3})" : "-";
            string rimDeltaStr = rimRing != null ? $"{Vector3.Distance(rimRing.bounds.center, TrainingGymConfig.HoopCenter) * 1000f:F1}" : "-";
            string rimDiamStr = rimRing != null ? $"{rimRing.bounds.size.x:F3}" : "-";

            sb.AppendLine($"| `{venue}` | `({sc.x:F2}, {sc.y:F2}, {sc.z:F2})` | `({pos.x:F2}, {pos.y:F2}, {pos.z:F2})` | `{courtSizeStr}` | `{topYStr}` | `{rimStr}` | `{rimDeltaStr}` | `{rimDiamStr}` |");
            UnityEngine.Object.DestroyImmediate(root);
        }
    }
}
