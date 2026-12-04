using AiBA.Gameplay;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// Builds a grounded articulated procedural 3D legend rig (0.000m sole contact, exact kit colors,
    /// height scaling, and X-axis mirror for left-handed shooters like h13) for AVA-P12 & AVA-P13.
    /// </summary>
    public static class ProceduralLegendRigBuilder
    {
        public static GameObject BuildRig(LegendRosterSpec spec, Transform parent = null)
        {
            var root = new GameObject($"ProceduralLegend_{spec.Id}");
            if (parent != null) root.transform.SetParent(parent, false);

            float scaleH = spec.HeightMeters / 1.95f;
            float mirrorX = spec.IsLeftHanded ? -1f : 1f;
            root.transform.localScale = new Vector3(mirrorX * scaleH, scaleH, scaleH);

            Material jersey = MakeMat(spec.PrimaryHex);
            Material trim = MakeMat(spec.SecondaryHex);
            Material shorts = MakeMat(spec.ShortsHex);
            Material skin = MakeMat(spec.SkinHex);
            Material hair = MakeMat(spec.HairHex);
            Material shoe = MakeMat(spec.ShoeHex);

            // Shoes grounded cleanly at y = 0.000m
            MakePart(root.transform, "ShoeL", new Vector3(-0.14f, 0.06f, 0.04f), new Vector3(0.14f, 0.12f, 0.30f), shoe);
            MakePart(root.transform, "ShoeR", new Vector3(0.14f, 0.06f, 0.04f), new Vector3(0.14f, 0.12f, 0.30f), shoe);
            // Legs
            MakePart(root.transform, "LegL", new Vector3(-0.14f, 0.44f, 0f), new Vector3(0.13f, 0.64f, 0.14f), skin);
            MakePart(root.transform, "LegR", new Vector3(0.14f, 0.44f, 0f), new Vector3(0.13f, 0.64f, 0.14f), skin);
            // Shorts + Waistband trim
            MakePart(root.transform, "Shorts", new Vector3(0f, 0.88f, 0f), new Vector3(0.42f, 0.32f, 0.24f), shorts);
            MakePart(root.transform, "ShortsTrim", new Vector3(0f, 1.03f, 0f), new Vector3(0.43f, 0.04f, 0.25f), trim);
            // Jersey Torso + Side Trim
            MakePart(root.transform, "Torso", new Vector3(0f, 1.32f, 0f), new Vector3(0.44f, 0.56f, 0.24f), jersey);
            MakePart(root.transform, "JerseyStripe", new Vector3(0f, 1.32f, 0.125f), new Vector3(0.28f, 0.10f, 0.02f), trim);
            // Arms
            MakePart(root.transform, "ArmL", new Vector3(-0.30f, 1.30f, 0f), new Vector3(0.11f, 0.56f, 0.11f), skin);
            MakePart(root.transform, "ArmR", new Vector3(0.30f, 1.30f, 0f), new Vector3(0.11f, 0.56f, 0.11f), skin);
            // Head + Hair
            MakePart(root.transform, "Head", new Vector3(0f, 1.75f, 0f), new Vector3(0.24f, 0.26f, 0.24f), skin);
            MakePart(root.transform, "Hair", new Vector3(0f, 1.88f, -0.01f), new Vector3(0.25f, 0.08f, 0.25f), hair);

            return root;
        }

        private static void MakePart(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            var r = go.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = mat;
        }

        private static Material MakeMat(uint hex)
        {
            var shader = Shader.Find("Standard");
            var mat = new Material(shader);
            float r = ((hex >> 16) & 0xFF) / 255f;
            float g = ((hex >> 8) & 0xFF) / 255f;
            float b = (hex & 0xFF) / 255f;
            mat.color = new Color(r, g, b, 1f);
            return mat;
        }
    }
}
