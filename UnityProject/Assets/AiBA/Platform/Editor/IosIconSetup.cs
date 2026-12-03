using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace AiBA.Platform.Editor
{
    public static class IosIconSetup
    {
        public static void Apply()
        {
            const string iconPath = "Assets/AiBA/Platform/Icons/AppIcon.png";
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(iconPath);
            if (icon == null || icon.width != 1024 || icon.height != 1024)
                throw new InvalidOperationException("The iOS app icon must be a 1024 x 1024 texture.");

            var kinds = PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.iOS);
            foreach (var kind in kinds)
            {
                var slots = PlayerSettings.GetPlatformIcons(NamedBuildTarget.iOS, kind);
                foreach (var slot in slots) slot.SetTexture(icon);
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.iOS, kind, slots);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[AiBA][iOS] App icon assigned to iOS icon slots.");
        }
    }
}
