using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using AiBA.Bootstrap;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// Captures the three shipped camera presets (Match follow, first person, 90s broadcast corner)
    /// from the saved TrainingGym scene. Play Mode is entered through the real start button and audio
    /// is muted for the whole run. The output is evidence only: one original frame per preset plus the
    /// measured resolution, field of view, world position and euler angles of the live camera.
    /// Run with: -batchmode -projectPath UnityProject
    ///           -executeMethod AiBA.Tests.Presentation.CurryPreviewCameraCapture.Capture
    ///           -logFile artifacts/marvis/MARVIS-07/unity.log
    /// Optional environment variables: MARVIS07_OUT (evidence directory), MARVIS07_MIN_SHORT_SIDE
    /// (fallback render size, default 1280), MARVIS07_TIMEOUT (seconds, default 180).
    /// </summary>
    [InitializeOnLoad]
    public static class CurryPreviewCameraCapture
    {
        private const string ArmedKey = "AiBA.CurryPreviewCapture.Armed";
        private const string ScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";
        private const string LogTag = "[AiBA][MARVIS-07]";

        private static readonly GymCameraPreset[] Presets =
        {
            GymCameraPreset.Match,
            GymCameraPreset.FirstPerson,
            GymCameraPreset.BroadcastCorner
        };

        private static readonly string[] FileNames = { "match_follow.png", "first_person.png", "broadcast_corner.png" };

        [Serializable]
        private sealed class ShotRecord
        {
            public string preset;
            public string presetLabel;
            public string image;
            public string captureMethod;
            public string captureNote;
            public int imageWidth;
            public int imageHeight;
            public int screenWidth;
            public int screenHeight;
            public bool portraitViewport;
            public float fieldOfView;
            public string cameraPosition;
            public string cameraEulerAngles;
            public float cameraNearClip;
            public float cameraFarClip;
            public string capturedAtUnityTime;
            public float meanLuminance;
            public float nonBlackRatio;
        }

        [Serializable]
        private sealed class Report
        {
            public string task = "MARVIS-07";
            public string capturedAtUtc;
            public string unityVersion;
            public string colorSpace;
            public string scene;
            public string scenePath;
            public string projectPath;
            public string gitSha;
            public bool audioMuted;
            public int sessionTick;
            public string runEntry = "TrainingGym scene + TrainingGymRackRushDriver.StartInteractiveRun (shipped start button path)";
            public string evidenceOnly = "原图与实测参数仅供参考，本报告不做画面通过判定。";
            public string failure;
            public List<ShotRecord> shots = new List<ShotRecord>();
        }

        private static readonly List<ShotRecord> shots = new List<ShotRecord>();
        private static TrainingGymRackRushDriver driver;
        private static TrainingGymCameraRig rig;
        private static Camera targetCamera;
        private static string outputDir;
        private static double deadline;
        private static int captureIndex;
        private static int frameGate;
        private static bool runRequested;
        private static bool viewportApplied;
        private static bool finished;
        private static string armedPresetSnapshot = string.Empty;

        static CurryPreviewCameraCapture()
        {
            if (SessionState.GetBool(ArmedKey, false))
                Arm();
        }

        public static void Capture()
        {
            GetOutputDir();
            RemoveStaleShots();

            AudioListener.pause = true;
            AudioListener.volume = 0f;

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
                Fail("TrainingGym scene could not be opened: " + ScenePath);

            var drivers = UnityEngine.Object.FindObjectsByType<TrainingGymRackRushDriver>(FindObjectsSortMode.None);
            if (drivers.Length != 1 || !drivers[0].enabled || !drivers[0].gameObject.activeInHierarchy)
                Fail($"The saved TrainingGym scene needs exactly one enabled TrainingGymRackRushDriver, found {drivers.Length}.");

            var rigs = UnityEngine.Object.FindObjectsByType<TrainingGymCameraRig>(FindObjectsSortMode.None);
            if (rigs.Length != 1)
                Fail($"The saved TrainingGym scene needs exactly one TrainingGymCameraRig, found {rigs.Length}.");

            var camera = Camera.main;
            if (camera == null)
                Fail("TrainingGym scene has no Main Camera.");

            UnityEngine.Debug.Log($"{LogTag} scene={ScenePath} unity={Application.unityVersion} output={GetOutputDir()} audioMuted=true");
            SessionState.SetBool(ArmedKey, true);
            Arm();
            EditorApplication.EnterPlaymode();
        }

        private static void Arm()
        {
            deadline = EditorApplication.timeSinceStartup + TimeoutSeconds();
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            if (finished) return;
            try
            {
                if (EditorApplication.timeSinceStartup > deadline)
                {
                    Fail($"Capture timed out after {TimeoutSeconds():0} seconds.");
                    return;
                }

                if (!EditorApplication.isPlaying || !EditorApplication.isPlayingOrWillChangePlaymode) return;

                AudioListener.pause = true;
                AudioListener.volume = 0f;

                driver = UnityEngine.Object.FindFirstObjectByType<TrainingGymRackRushDriver>();
                rig = UnityEngine.Object.FindFirstObjectByType<TrainingGymCameraRig>();
                targetCamera = Camera.main;
                if (driver == null || rig == null || targetCamera == null) return;

                if (!runRequested)
                {
                    if (!viewportApplied)
                    {
                        ApplyViewportOverride();
                        viewportApplied = true;
                        frameGate = 4;
                        return;
                    }

                    if (frameGate > 0)
                    {
                        frameGate--;
                        return;
                    }

                    PersistenceLeaderboardBridge.RegisterService(() => new LocalSandboxPersistenceStore());
                    driver.StartInteractiveRun();
                    if (driver.IsInMenu)
                    {
                        Fail("The shipped start button did not leave the menu (IsInMenu still true after StartInteractiveRun).");
                        return;
                    }

                    runRequested = true;
                    armedPresetSnapshot = rig.ActivePreset.ToString();
                    frameGate = 6;
                    UnityEngine.Debug.Log($"{LogTag} run started runId={driver.Session.Current.runId} defaultPreset={armedPresetSnapshot} screen={Screen.width}x{Screen.height}");
                    return;
                }

                if (frameGate > 0)
                {
                    frameGate--;
                    return;
                }

                if (captureIndex >= Presets.Length)
                {
                    Complete();
                    return;
                }

                if (frameGate == 0 && !PresetApplied(captureIndex))
                {
                    rig.SetCameraPreset(Presets[captureIndex]);
                    frameGate = 3;
                    return;
                }

                CaptureCurrentPreset();
                captureIndex++;
                frameGate = 3;
            }
            catch (Exception exception)
            {
                Fail(exception.ToString());
            }
        }

        private static bool PresetApplied(int index) => rig != null && rig.ActivePreset == Presets[index];

        private static void ApplyViewportOverride()
        {
            var before = $"{Screen.width}x{Screen.height}";
            var requestedWidth = EnvInt("MARVIS07_SCREEN_W", 0);
            var requestedHeight = EnvInt("MARVIS07_SCREEN_H", 0);
            if (requestedWidth >= 16 && requestedHeight >= 16)
            {
                Screen.SetResolution(requestedWidth, requestedHeight, false);
                UnityEngine.Debug.Log($"{LogTag} viewport requested={requestedWidth}x{requestedHeight} before={before} after={Screen.width}x{Screen.height}");
            }
            else
            {
                UnityEngine.Debug.Log($"{LogTag} viewport kept as reported by the editor: {before}");
            }
        }

        private static int EnvInt(string name, int fallback)
        {
            var raw = Environment.GetEnvironmentVariable(name);
            return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : fallback;
        }

        private static void CaptureCurrentPreset()
        {
            var preset = Presets[captureIndex];
            var fileName = FileNames[captureIndex];
            var path = Path.Combine(GetOutputDir(), fileName);
            var record = new ShotRecord
            {
                preset = preset.ToString(),
                presetLabel = rig.ActivePresetLabel,
                image = fileName,
                screenWidth = Screen.width,
                screenHeight = Screen.height,
                portraitViewport = Screen.height > Screen.width,
                fieldOfView = targetCamera.fieldOfView,
                cameraPosition = Format(targetCamera.transform.position),
                cameraEulerAngles = Format(targetCamera.transform.eulerAngles),
                cameraNearClip = targetCamera.nearClipPlane,
                cameraFarClip = targetCamera.farClipPlane,
                capturedAtUnityTime = Time.time.ToString("0.###", CultureInfo.InvariantCulture)
            };

            Texture2D image = null;
            string method;
            string note;
            if (TryCaptureScreen(out image, out method, out note))
            {
                record.captureMethod = method;
                record.captureNote = note;
            }
            else
            {
                image = CaptureWithRenderTexture(targetCamera, out var width, out var height);
                record.captureMethod = "Camera.Render -> RenderTexture";
                record.captureNote = string.IsNullOrEmpty(note)
                    ? "ScreenCapture produced no usable frame in batch mode; camera was rendered into a RenderTexture instead."
                    : note;
            }

            if (image == null)
                throw new InvalidOperationException($"No image could be produced for preset {preset}.");

            record.imageWidth = image.width;
            record.imageHeight = image.height;
            ComputeStats(image, out record.meanLuminance, out record.nonBlackRatio);
            File.WriteAllBytes(path, image.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(image);

            record.captureNote = string.IsNullOrEmpty(record.captureNote) ? string.Empty : record.captureNote;
            shots.Add(record);
            UnityEngine.Debug.Log(
                $"{LogTag} {record.preset} label={record.presetLabel} image={path} size={record.imageWidth}x{record.imageHeight} " +
                $"screen={record.screenWidth}x{record.screenHeight} portrait={record.portraitViewport} fov={record.fieldOfView:0.##} " +
                $"pos={record.cameraPosition} euler={record.cameraEulerAngles} method={record.captureMethod} " +
                $"mean={record.meanLuminance:0.###} nonBlack={record.nonBlackRatio:0.###}");
        }

        private static bool TryCaptureScreen(out Texture2D image, out string method, out string note)
        {
            image = null;
            method = "ScreenCapture.CaptureScreenshotAsTexture";
            note = string.Empty;
            try
            {
                image = ScreenCapture.CaptureScreenshotAsTexture();
            }
            catch (Exception exception)
            {
                note = "ScreenCapture failed: " + exception.GetType().Name + " " + exception.Message;
                return false;
            }

            if (image == null)
            {
                note = "ScreenCapture returned no texture in batch mode.";
                return false;
            }

            ComputeStats(image, out var mean, out var nonBlack);
            if (mean < 0.01f || nonBlack < 0.01f)
            {
                note = $"ScreenCapture produced a blank frame (mean={mean:0.####}, nonBlack={nonBlack:0.####}).";
                UnityEngine.Object.DestroyImmediate(image);
                image = null;
                return false;
            }

            return true;
        }

        private static Texture2D CaptureWithRenderTexture(Camera camera, out int width, out int height)
        {
            var shortSide = MinShortSide();
            // Keep the captured aspect identical to the live viewport so the recorded FOV matches the frame.
            if (Screen.width >= 16 && Screen.height >= 16)
            {
                var scale = shortSide / (float)Mathf.Min(Screen.width, Screen.height);
                width = Mathf.Max(64, Mathf.RoundToInt(Screen.width * scale));
                height = Mathf.Max(64, Mathf.RoundToInt(Screen.height * scale));
            }
            else
            {
                width = 1280;
                height = 720;
            }

            var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            try
            {
                camera.targetTexture = texture;
                camera.Render();
                RenderTexture.active = texture;
                var image = new Texture2D(width, height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();
                return image;
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                texture.Release();
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        private static void ComputeStats(Texture2D image, out float mean, out float nonBlack)
        {
            var pixels = image.GetPixels32();
            var step = Mathf.Max(1, pixels.Length / 20000);
            double sum = 0;
            var counted = 0;
            var lit = 0;
            for (var i = 0; i < pixels.Length; i += step)
            {
                var p = pixels[i];
                var luminance = (p.r * 0.2126f + p.g * 0.7152f + p.b * 0.0722f) / 255f;
                sum += luminance;
                counted++;
                if (luminance > 0.02f) lit++;
            }

            mean = counted > 0 ? (float)(sum / counted) : 0f;
            nonBlack = counted > 0 ? lit / (float)counted : 0f;
        }

        private static void Complete()
        {
            finished = true;
            EditorApplication.update -= Tick;
            SessionState.SetBool(ArmedKey, false);
            AudioListener.pause = false;
            AudioListener.volume = 0f;
            Time.timeScale = 1f;

            var report = BuildReport(null);
            var reportPath = Path.Combine(GetOutputDir(), "capture-report.json");
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
            UnityEngine.Debug.Log($"{LogTag} captured {shots.Count}/{Presets.Length} presets -> {GetOutputDir()}");
            EditorApplication.Exit(shots.Count == Presets.Length ? 0 : 1);
        }

        private static void Fail(string message)
        {
            if (finished) return;
            finished = true;
            EditorApplication.update -= Tick;
            SessionState.SetBool(ArmedKey, false);
            AudioListener.pause = false;
            AudioListener.volume = 0f;

            UnityEngine.Debug.LogError($"{LogTag} FAIL {message}");
            try
            {
                var report = BuildReport(message);
                File.WriteAllText(Path.Combine(GetOutputDir(), "capture-report.json"), JsonUtility.ToJson(report, true));
            }
            catch (Exception exception)
            {
                UnityEngine.Debug.LogError($"{LogTag} could not write failure report: {exception}");
            }

            EditorApplication.Exit(1);
        }

        private static Report BuildReport(string failure)
        {
            return new Report
            {
                capturedAtUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                unityVersion = Application.unityVersion,
                colorSpace = QualitySettings.activeColorSpace.ToString(),
                scene = "TrainingGym",
                scenePath = ScenePath,
                projectPath = Directory.GetParent(Application.dataPath)?.FullName,
                gitSha = Environment.GetEnvironmentVariable("MARVIS07_SHA") ?? string.Empty,
                audioMuted = true,
                sessionTick = driver != null && driver.Session != null ? driver.Session.Current.tick : -1,
                failure = failure ?? string.Empty,
                shots = shots
            };
        }

        private static string GetOutputDir()
        {
            if (string.IsNullOrEmpty(outputDir))
                outputDir = ResolveOutputDir();
            Directory.CreateDirectory(outputDir);
            return outputDir;
        }

        private static string ResolveOutputDir()
        {
            var fromEnv = Environment.GetEnvironmentVariable("MARVIS07_OUT");
            if (!string.IsNullOrEmpty(fromEnv)) return Path.GetFullPath(fromEnv);

            var assetsParent = Directory.GetParent(Application.dataPath);
            var projectRoot = string.Equals(assetsParent.Name, "UnityProject", StringComparison.OrdinalIgnoreCase)
                ? assetsParent.Parent.FullName
                : assetsParent.FullName;
            return Path.Combine(projectRoot, "artifacts", "marvis", "MARVIS-07");
        }

        private static void RemoveStaleShots()
        {
            foreach (var fileName in FileNames)
            {
                var path = Path.Combine(GetOutputDir(), fileName);
                if (File.Exists(path)) File.Delete(path);
            }
        }

        private static int MinShortSide()
        {
            var raw = Environment.GetEnvironmentVariable("MARVIS07_MIN_SHORT_SIDE");
            return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) && value >= 240
                ? value
                : 1280;
        }

        private static double TimeoutSeconds()
        {
            var raw = Environment.GetEnvironmentVariable("MARVIS07_TIMEOUT");
            return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && value >= 30
                ? value
                : 180;
        }

        private static string Format(Vector3 value) => string.Format(
            CultureInfo.InvariantCulture, "({0:0.###}, {1:0.###}, {2:0.###})", value.x, value.y, value.z);
    }
}
