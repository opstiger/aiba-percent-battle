using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace AiBA.Runtime
{
    /// <summary>
    /// Exposes the synced app marketing version and iOS build number (e.g. "1.0.28 (38)").
    /// Automatically reflects CFBundleShortVersionString + CFBundleVersion on iOS devices and
    /// PlayerSettings.iOS.buildNumber inside the Unity Editor without manual code edits.
    /// </summary>
    public static class AiBABuildVersion
    {
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern string AibaGetIosBuildNumber();

        private static string cachedIosBuildNumber;
#endif

        public static string ShortVersion
        {
            get
            {
                string ver = Application.version;
                return string.IsNullOrWhiteSpace(ver) ? "0.0.0" : ver.Trim();
            }
        }

        public static string BuildNumber
        {
            get
            {
#if UNITY_IOS && !UNITY_EDITOR
                if (cachedIosBuildNumber == null)
                {
                    try
                    {
                        string raw = AibaGetIosBuildNumber();
                        cachedIosBuildNumber = string.IsNullOrWhiteSpace(raw) ? string.Empty : raw.Trim();
                    }
                    catch
                    {
                        cachedIosBuildNumber = string.Empty;
                    }
                }
                return cachedIosBuildNumber;
#elif UNITY_EDITOR
                string raw = UnityEditor.PlayerSettings.iOS.buildNumber;
                return string.IsNullOrWhiteSpace(raw) ? string.Empty : raw.Trim();
#else
                return string.Empty;
#endif
            }
        }

        public static string FullVersion =>
            string.IsNullOrEmpty(BuildNumber) ? ShortVersion : $"{ShortVersion} ({BuildNumber})";

        public static string DisplayTag => "v" + FullVersion;
    }
}
