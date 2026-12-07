using System.Collections.Generic;
using AiBA.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Presentation
{
    /// <summary>
    /// Five-ball shooting rack ported from the frozen web baseline 71d3509:
    /// src/rendering/model-detail.js (rack, rackSlotLocal) and src/rendering/props.js (placeRacks, rackSlotWorld).
    /// The stand frame is origin-on-floor at the mount pose, local +X points at the hoop and +Y is up.
    /// Slot 0 is the high/back end; slot 4 is the low/front end the player takes first.
    /// Geometry, mount pose and slot mapping only; stock, ball visuals and scene wiring stay with the runtime owner.
    /// </summary>
    public static class CurryPreviewRackGeometry
    {
        public enum RackPart
        {
            Skirt = 0,
            Coat = 1,
            Steel = 2,
            DarkSteel = 3,
            Rubber = 4,
            AdLong = 5,
            AdEnd = 6
        }

        public const int PartCount = 7;
        public const int SlotCount = 5;                                      // RACK_SLOTS
        public const float SlotSpacing = 0.30f;                              // RACK_SLOT_DX
        public const float SlotRise = 0.042f;                                // RACK_SLOT_DROP per slot toward the back
        public const float BallCenterHeight = 0.41f;                         // RACK_BALL_Y at the middle slot
        public const float StandHeight = 0.45f;                              // stand.position.y
        public const float BodyWidth = 1.46f;                                // BW, local X
        public const float BodyHeight = 0.52f;                               // BH
        public const float BodyDepth = 0.46f;                                // BD, local Z
        public const float BodyCenterY = -0.10f;                             // BY
        public const float RailDrop = 0.115f;
        public const float RackLateralOffset = TrainingGymConfig.RackLateralOffset; // perp offset in placeRacks
        public const float RackBehindOffset = TrainingGymConfig.RackBehindOffset;   // back offset in placeRacks
        public const float FrontSlotOffset = -RackBehindOffset + (SlotCount - 1) * 0.5f * SlotSpacing; // 0.33 m
        public const float LowestSlotWorldHeight = StandHeight + BallCenterHeight - (SlotCount - 1) * 0.5f * SlotRise; // 0.776 m
        public const float HighestSlotWorldHeight = StandHeight + BallCenterHeight + (SlotCount - 1) * 0.5f * SlotRise; // 0.944 m

        public static readonly Color DefaultTeamColor = new Color(0.133f, 0.333f, 0.667f); // #2255aa

        private static Mesh sharedMesh;

        public static Mesh SharedMesh => sharedMesh != null ? sharedMesh : (sharedMesh = BuildMesh());

        /// <summary>Slot centre in stand space. Slot 4 is front/low and is picked up first.</summary>
        public static Vector3 SlotLocal(int slot)
        {
            slot = Mathf.Clamp(slot, 0, SlotCount - 1);
            float k = (SlotCount - 1) * 0.5f;
            return new Vector3((slot - k) * SlotSpacing, BallCenterHeight + (k - slot) * SlotRise, 0f);
        }

        /// <summary>World slot centre for a mount placed by <see cref="Mount"/> or <see cref="MountToHoop"/>.</summary>
        public static Vector3 SlotWorld(Transform rackMount, int slot) => rackMount.TransformPoint(SlotLocal(slot));

        /// <summary>
        /// Matches the web ball order used by BallRackStockVisual (index 0 is the money ball, hidden last).
        /// Remaining balls always shift down to the front/low slots, as in props.js seatRackBalls.
        /// Returns -1 when the ball is already consumed for this stock.
        /// </summary>
        public static int SlotForStockBall(int ballIndex, int stock)
        {
            int visible = Mathf.Clamp(stock, 0, SlotCount);
            if (ballIndex < 0 || ballIndex >= visible) return -1;
            return Mathf.Clamp(ballIndex + SlotCount - visible, 0, SlotCount - 1);
        }

        /// <summary>Web placeRacks pose: rack beside the helper hand, low end 0.33 m in front of the spot.</summary>
        public static void Mount(Vector3 shootingSpot, Vector3 hoopCenter, int rackSide,
            out Vector3 mountPosition, out Quaternion mountRotation)
        {
            TrainingGymConfig.RackMount(shootingSpot, hoopCenter, rackSide, out mountPosition, out mountRotation);
        }

        public static void MountToHoop(Vector3 shootingSpot, int rackSide,
            out Vector3 mountPosition, out Quaternion mountRotation)
        {
            Mount(shootingSpot, TrainingGymConfig.HoopCenter, rackSide,
                out mountPosition, out mountRotation);
        }

        public static Mesh BuildMesh()
        {
            var b = new Builder();
            Vector3 hi = SlotLocal(0);
            Vector3 lo = SlotLocal(SlotCount - 1);
            float halfW = BodyWidth * 0.5f;
            float halfD = BodyDepth * 0.5f;
            float top = BodyCenterY + BodyHeight * 0.5f;
            float bottom = BodyCenterY - BodyHeight * 0.5f;

            // Body core, four ad panels offset 6 mm to avoid coplanar faces.
            b.Box(RackPart.Skirt, new Vector3(0f, BodyCenterY, 0f), new Vector3(BodyWidth, BodyHeight, BodyDepth));
            float adHalfH = BodyHeight * 0.74f * 0.5f;
            float adLongHalf = BodyWidth * 0.92f * 0.5f;
            float adEndHalf = BodyDepth * 0.84f * 0.5f;
            float adY = BodyCenterY + 0.015f;
            b.Panel(RackPart.AdLong, new Vector3(0f, adY, halfD + 0.006f), Vector3.right * adLongHalf, Vector3.up * adHalfH);
            b.Panel(RackPart.AdLong, new Vector3(0f, adY, -halfD - 0.006f), Vector3.left * adLongHalf, Vector3.up * adHalfH);
            b.Panel(RackPart.AdEnd, new Vector3(halfW + 0.006f, adY, 0f), Vector3.back * adEndHalf, Vector3.up * adHalfH);
            b.Panel(RackPart.AdEnd, new Vector3(-halfW - 0.006f, adY, 0f), Vector3.forward * adEndHalf, Vector3.up * adHalfH);

            // Painted top coat, steel trim, dark bottom skirt.
            b.Box(RackPart.Coat, new Vector3(0f, top + 0.02f, 0f), new Vector3(BodyWidth + 0.045f, 0.052f, BodyDepth + 0.045f));
            b.Box(RackPart.Steel, new Vector3(0f, top - 0.01f, 0f), new Vector3(BodyWidth + 0.052f, 0.016f, BodyDepth + 0.052f));
            b.Box(RackPart.DarkSteel, new Vector3(0f, bottom - 0.014f, 0f), new Vector3(BodyWidth + 0.03f, 0.056f, BodyDepth + 0.03f));
            b.Box(RackPart.Coat, new Vector3(0f, top - 0.052f, 0f), new Vector3(BodyWidth + 0.055f, 0.018f, BodyDepth + 0.055f));

            // Corner bump posts, inner steel posts and push handles.
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                b.Box(RackPart.DarkSteel,
                    new Vector3(sx * (halfW - 0.008f), BodyCenterY, sz * (halfD - 0.008f)),
                    new Vector3(0.052f, BodyHeight + 0.10f, 0.052f));
                b.Box(RackPart.Steel,
                    new Vector3(sx * (halfW + 0.014f), BodyCenterY + 0.01f, sz * (halfD + 0.014f)),
                    new Vector3(0.032f, BodyHeight * 0.68f, 0.032f));
            }
            for (int sx = -1; sx <= 1; sx += 2)
            {
                b.Box(RackPart.Steel,
                    new Vector3(sx * (halfW + 0.025f), top + 0.01f, 0f),
                    new Vector3(0.026f, 0.026f, BodyDepth * 0.56f));
            }

            // Four casters: wheel centre -0.40, radius 0.05, so world min.y is exactly 0.
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                var wheel = new Vector3(sx * 0.60f, -0.40f, sz * 0.17f);
                b.CylinderX(RackPart.Rubber, wheel, 0.05f, 0.045f, 12);
                b.CylinderX(RackPart.Steel, wheel, 0.024f, 0.048f, 8);
                b.Box(RackPart.Steel, new Vector3(sx * 0.60f, -0.335f, sz * 0.17f), new Vector3(0.054f, 0.088f, 0.054f));
            }

            // Two steel ball rails plus painted wings, both sloping down toward the front/low end.
            var railA = new Vector3(hi.x - 0.10f, hi.y - RailDrop, 0f);
            var railB = new Vector3(lo.x + 0.10f, lo.y - RailDrop, 0f);
            for (int sz = -1; sz <= 1; sz += 2)
            {
                var a = new Vector3(railA.x, railA.y, sz * 0.14f);
                var end = new Vector3(railB.x, railB.y, sz * 0.14f);
                b.Beam(RackPart.Steel, a, end, 0.046f, 0.046f);
            }
            for (int sz = -1; sz <= 1; sz += 2)
            {
                var a = new Vector3(railA.x, railA.y + 0.01f, sz * 0.195f);
                var end = new Vector3(railB.x, railB.y + 0.01f, sz * 0.195f);
                b.Beam(RackPart.Coat, a, end, 0.028f, 0.058f);
            }

            // Rail support posts from the body top to the sloping rail.
            float postTop = top + 0.045f;
            float[] postX = { -0.52f, 0f, 0.52f };
            foreach (float kx in postX)
            {
                float ty = railA.y + (railB.y - railA.y) * ((kx + 0.60f) / 1.20f);
                float h = Mathf.Max(0.03f, ty - postTop);
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    b.Box(RackPart.DarkSteel,
                        new Vector3(kx, postTop + h * 0.5f, sz * 0.14f),
                        new Vector3(0.032f, h, 0.032f));
                }
            }

            // Low-end stop plate, rubber bumper and five slot separators.
            b.Box(RackPart.Coat, new Vector3(lo.x + 0.19f, railB.y + 0.055f, 0f), new Vector3(0.05f, 0.15f, 0.42f));
            b.Box(RackPart.Rubber, new Vector3(lo.x + 0.162f, railB.y + 0.06f, 0f), new Vector3(0.022f, 0.11f, 0.36f));
            for (int i = 0; i < SlotCount; i++)
            {
                var p = SlotLocal(i);
                b.Box(RackPart.Rubber,
                    new Vector3(p.x - SlotSpacing * 0.5f, p.y - RailDrop + 0.018f, 0f),
                    new Vector3(0.024f, 0.052f, 0.34f));
            }

            return b.ToMesh();
        }

        public static Material[] CreateDefaultMaterials(Color teamColor)
        {
            return new[]
            {
                CreateMaterial("AiBA Rack Skirt", new Color32(0x11, 0x17, 0x22, 0xFF), 0.28f, 0.44f),
                CreateMaterial("AiBA Rack Coat", teamColor, 0.22f, 0.32f),
                CreateMaterial("AiBA Rack Steel", new Color32(0x8c, 0x98, 0xa8, 0xFF), 0.78f, 0.25f),
                CreateMaterial("AiBA Rack Dark Steel", new Color32(0x28, 0x30, 0x3d, 0xFF), 0.58f, 0.38f),
                CreateMaterial("AiBA Rack Rubber", new Color32(0x18, 0x1c, 0x22, 0xFF), 0.08f, 0.76f),
                CreateMaterial("AiBA Rack Long Ad", new Color32(0x0d, 0x18, 0x2e, 0xFF), 0.10f, 0.60f),
                CreateMaterial("AiBA Rack End Ad", new Color32(0x0d, 0x18, 0x2e, 0xFF), 0.10f, 0.60f)
            };
        }

        public static GameObject Build(Transform parent, Color teamColor, string name = "ShootingRack_5Ball")
            => Build(parent, CreateDefaultMaterials(teamColor), name);

        public static GameObject Build(Transform parent, Material[] partMaterials, string name = "ShootingRack_5Ball")
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = SharedMesh;

            if (partMaterials == null || partMaterials.Length != PartCount)
            {
                if (partMaterials != null)
                    Debug.LogWarning($"CurryPreviewRackGeometry needs {PartCount} materials, got {partMaterials.Length}; using defaults.");
                partMaterials = CreateDefaultMaterials(DefaultTeamColor);
            }
            go.AddComponent<MeshRenderer>().sharedMaterials = partMaterials;
            return go;
        }

        /// <summary>
        /// Swaps the generated TrainingGym placeholder frame (ShootingBallRack/RackFrame) for the ported mesh
        /// and applies the web mount pose. RackBall_* children are left untouched; seat them with
        /// SlotForStockBall + SlotWorld. The root scale is expected to stay 1.
        /// </summary>
        public static GameObject ReplacePlaceholder(GameObject placeholderRack, Vector3 shootingSpot,
            int rackSide = 1, Material[] partMaterials = null)
        {
            if (placeholderRack == null) return null;

            MountToHoop(shootingSpot, rackSide, out var position, out var rotation);
            placeholderRack.transform.SetPositionAndRotation(position, rotation);
            return ReplaceFrame(placeholderRack, partMaterials);
        }

        /// <summary>
        /// Swaps the placeholder frame in local space only. The spot synchronizer keeps owning the root pose.
        /// </summary>
        public static GameObject ReplaceFrame(GameObject rackRoot, Material[] partMaterials = null)
        {
            if (rackRoot == null) return null;

            var frame = FindDescendant(rackRoot.transform, "RackFrame");
            if (frame != null) DestroyObject(frame.gameObject);

            var existing = rackRoot.transform.Find("RackGeometry");
            if (existing != null) return existing.gameObject;

            var geometry = Build(rackRoot.transform, partMaterials);
            geometry.name = "RackGeometry";
            return geometry;
        }

        private static Material CreateMaterial(string name, Color color, float metallic, float roughness)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material = new Material(shader) { name = name };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            float smoothness = Mathf.Clamp01(1f - roughness);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
            return material;
        }

        private static Transform FindDescendant(Transform root, string partName)
        {
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
                if (child != root && child.name == partName) return child;
            return null;
        }

        private static void DestroyObject(Object target)
        {
            if (target == null) return;
            if (Application.isPlaying) Object.Destroy(target);
            else Object.DestroyImmediate(target);
        }

        private sealed class Builder
        {
            private readonly List<Vector3> vertices = new();
            private readonly List<Vector3> normals = new();
            private readonly List<Vector2> uvs = new();
            private readonly List<int>[] triangles = new List<int>[PartCount];

            public Builder()
            {
                for (int i = 0; i < PartCount; i++) triangles[i] = new List<int>();
            }

            public void Box(RackPart part, Vector3 center, Vector3 size)
                => Box(part, center, size, Quaternion.identity);

            public void Box(RackPart part, Vector3 center, Vector3 size, Quaternion rotation)
            {
                Vector3 hx = rotation * Vector3.right * (size.x * 0.5f);
                Vector3 hy = rotation * Vector3.up * (size.y * 0.5f);
                Vector3 hz = rotation * Vector3.forward * (size.z * 0.5f);
                Panel(part, center + hx, hy, hz);
                Panel(part, center - hx, hz, hy);
                Panel(part, center + hy, hz, hx);
                Panel(part, center - hy, hx, hz);
                Panel(part, center + hz, hx, hy);
                Panel(part, center - hz, hy, hx);
            }

            public void Beam(RackPart part, Vector3 a, Vector3 b, float width, float depth)
            {
                var delta = b - a;
                if (delta.sqrMagnitude < 1e-10f) return;
                var rotation = Quaternion.FromToRotation(Vector3.up, delta.normalized);
                Box(part, (a + b) * 0.5f, new Vector3(width, delta.magnitude, depth), rotation);
            }

            public void CylinderX(RackPart part, Vector3 center, float radius, float length, int segments)
            {
                int count = Mathf.Max(3, segments);
                float half = length * 0.5f;
                var list = triangles[(int)part];

                for (int i = 0; i < count; i++)
                {
                    float a0 = i / (float)count * Mathf.PI * 2f;
                    float a1 = (i + 1) / (float)count * Mathf.PI * 2f;
                    var r0 = new Vector3(0f, Mathf.Cos(a0), Mathf.Sin(a0));
                    var r1 = new Vector3(0f, Mathf.Cos(a1), Mathf.Sin(a1));
                    var p0 = center + r0 * radius - Vector3.right * half;
                    var p1 = center + r1 * radius - Vector3.right * half;
                    var p2 = center + r1 * radius + Vector3.right * half;
                    var p3 = center + r0 * radius + Vector3.right * half;
                    float u0 = i / (float)count;
                    float u1 = (i + 1) / (float)count;

                    int i0 = AddVertex(p0, r0, new Vector2(u0, 0f));
                    int i1 = AddVertex(p1, r1, new Vector2(u1, 0f));
                    int i2 = AddVertex(p2, r1, new Vector2(u1, 1f));
                    int i3 = AddVertex(p3, r0, new Vector2(u0, 1f));
                    list.Add(i0); list.Add(i1); list.Add(i2);
                    list.Add(i0); list.Add(i2); list.Add(i3);
                }

                AddCap(part, center + Vector3.right * half, radius, count, 1f);
                AddCap(part, center - Vector3.right * half, radius, count, -1f);
            }

            private void AddCap(RackPart part, Vector3 center, float radius, int count, float facing)
            {
                var list = triangles[(int)part];
                var normal = new Vector3(facing, 0f, 0f);
                int c = AddVertex(center, normal, new Vector2(0.5f, 0.5f));
                int prev = -1;
                for (int i = 0; i <= count; i++)
                {
                    float angle = (i % count) / (float)count * Mathf.PI * 2f;
                    var radial = new Vector3(0f, Mathf.Cos(angle), Mathf.Sin(angle));
                    int index = AddVertex(center + radial * radius, normal,
                        new Vector2(radial.y * 0.5f + 0.5f, radial.z * 0.5f + 0.5f));
                    if (i > 0)
                    {
                        if (facing > 0f)
                        {
                            list.Add(c); list.Add(prev); list.Add(index);
                        }
                        else
                        {
                            list.Add(c); list.Add(index); list.Add(prev);
                        }
                    }
                    prev = index;
                }
            }

            public void Panel(RackPart part, Vector3 center, Vector3 u, Vector3 v)
            {
                var p0 = center - u - v;
                var p1 = center + u - v;
                var p2 = center + u + v;
                var p3 = center - u + v;
                var normal = Vector3.Cross(p1 - p0, p2 - p0).normalized;
                int i = vertices.Count;
                AddVertex(p0, normal, new Vector2(0f, 0f));
                AddVertex(p1, normal, new Vector2(1f, 0f));
                AddVertex(p2, normal, new Vector2(1f, 1f));
                AddVertex(p3, normal, new Vector2(0f, 1f));

                var list = triangles[(int)part];
                list.Add(i); list.Add(i + 1); list.Add(i + 2);
                list.Add(i); list.Add(i + 2); list.Add(i + 3);
            }

            private int AddVertex(Vector3 position, Vector3 normal, Vector2 uv)
            {
                vertices.Add(position);
                normals.Add(normal);
                uvs.Add(uv);
                return vertices.Count - 1;
            }

            public Mesh ToMesh()
            {
                var mesh = new Mesh { name = "AiBA_ShootingRack_5Ball" };
                if (vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.subMeshCount = PartCount;
                for (int i = 0; i < PartCount; i++)
                    mesh.SetTriangles(triangles[i], i, false);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
