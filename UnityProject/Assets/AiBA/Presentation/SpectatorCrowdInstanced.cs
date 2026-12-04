using System;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// iOS+ Metal-friendly GPU-Instanced animated spectator crowd (AVA-P14).
    /// Renders 480+ stadium spectators in 2 draw calls via Graphics.DrawMeshInstanced + MaterialPropertyBlock
    /// with per-seat team colors and reactive cheering wave excitation on made shots & streaks.
    /// </summary>
    public sealed class SpectatorCrowdInstanced : MonoBehaviour
    {
        private const int MaxBatch = 512;

        private readonly Matrix4x4[] torsoMatrices = new Matrix4x4[MaxBatch];
        private readonly Matrix4x4[] headMatrices = new Matrix4x4[MaxBatch];
        private readonly Vector3[] basePositions = new Vector3[MaxBatch];
        private readonly float[] baseYaws = new float[MaxBatch];
        private readonly float[] phaseOffsets = new float[MaxBatch];
        private readonly Vector4[] shirtColors = new Vector4[MaxBatch];
        private readonly Vector4[] skinColors = new Vector4[MaxBatch];

        private Mesh unitCubeMesh;
        private Material instancedMat;
        private MaterialPropertyBlock torsoProps;
        private MaterialPropertyBlock headProps;
        private int activeCount;
        private float cheerEnergy;
        private float simTime;

        public int ActiveSpectatorCount => activeCount;
        public float CheerEnergy => cheerEnergy;

        public void InitializeBowlCrowd(int rows = 8, int seatsPerRow = 60, float baseRadiusX = 16.8f, float baseRadiusZ = 18.5f)
        {
            EnsureResources();
            activeCount = 0;
            var rng = new System.Random(20261205);
            Color[] palette =
            {
                new Color(0.88f, 0.72f, 0.22f), // Lakers gold
                new Color(0.36f, 0.18f, 0.56f), // Lakers purple
                new Color(0.82f, 0.84f, 0.88f), // crisp white tee
                new Color(0.18f, 0.24f, 0.34f), // dark navy jacket
                new Color(0.76f, 0.24f, 0.26f), // crimson jersey
                new Color(0.24f, 0.42f, 0.54f)  // steel blue
            };
            Color[] skins =
            {
                new Color(0.86f, 0.70f, 0.56f),
                new Color(0.68f, 0.48f, 0.34f),
                new Color(0.48f, 0.32f, 0.22f)
            };

            for (int r = 0; r < rows && activeCount < MaxBatch; r++)
            {
                float rx = baseRadiusX + r * 1.15f;
                float rz = baseRadiusZ + r * 1.15f;
                float y = 1.65f + r * 0.78f;
                for (int s = 0; s < seatsPerRow && activeCount < MaxBatch; s++)
                {
                    float a = (s / (float)seatsPerRow) * Mathf.PI * 2f;
                    float x = Mathf.Cos(a) * rx;
                    float z = Mathf.Sin(a) * rz - 3.5f;
                    basePositions[activeCount] = new Vector3(x, y, z);
                    baseYaws[activeCount] = Mathf.Atan2(-x, -3.5f - z) * Mathf.Rad2Deg;
                    phaseOffsets[activeCount] = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                    Color sc = palette[rng.Next(palette.Length)];
                    Color sk = skins[rng.Next(skins.Length)];
                    shirtColors[activeCount] = new Vector4(sc.r, sc.g, sc.b, 1f);
                    skinColors[activeCount] = new Vector4(sk.r, sk.g, sk.b, 1f);
                    activeCount++;
                }
            }

            torsoProps.SetVectorArray("_Color", shirtColors);
            headProps.SetVectorArray("_Color", skinColors);
            UpdateMatrices(0f);
        }

        public void TriggerCheerWave(float intensity = 1.0f)
        {
            cheerEnergy = Mathf.Clamp01(Mathf.Max(cheerEnergy, intensity));
        }

        public void StepAndRender(float dt, bool render = true)
        {
            simTime += dt;
            cheerEnergy = Mathf.Max(0f, cheerEnergy - dt * 0.45f);
            UpdateMatrices(simTime);
            if (render && activeCount > 0 && unitCubeMesh != null && instancedMat != null)
            {
                Graphics.DrawMeshInstanced(unitCubeMesh, 0, instancedMat, torsoMatrices, activeCount, torsoProps);
                Graphics.DrawMeshInstanced(unitCubeMesh, 0, instancedMat, headMatrices, activeCount, headProps);
            }
        }

        private void Update()
        {
            if (activeCount > 0) StepAndRender(Time.deltaTime, true);
        }

        private void UpdateMatrices(float t)
        {
            for (int i = 0; i < activeCount; i++)
            {
                float idleBob = Mathf.Sin(t * 1.8f + phaseOffsets[i]) * 0.03f;
                float cheerJump = cheerEnergy > 0.01f
                    ? Mathf.Abs(Mathf.Sin(t * 7.5f + phaseOffsets[i])) * 0.32f * cheerEnergy
                    : 0f;
                Vector3 p = basePositions[i];
                Quaternion rot = Quaternion.Euler(0f, baseYaws[i], 0f);
                torsoMatrices[i] = Matrix4x4.TRS(p + Vector3.up * (0.36f + idleBob + cheerJump), rot, new Vector3(0.42f, 0.56f, 0.24f));
                headMatrices[i] = Matrix4x4.TRS(p + Vector3.up * (0.78f + idleBob + cheerJump), rot, new Vector3(0.24f, 0.24f, 0.24f));
            }
        }

        private void EnsureResources()
        {
            if (unitCubeMesh == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                unitCubeMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                if (Application.isPlaying) Destroy(tmp);
                else DestroyImmediate(tmp);
            }
            if (instancedMat == null)
            {
                Shader sh = Shader.Find("Standard");
                instancedMat = new Material(sh) { enableInstancing = true };
            }
            if (torsoProps == null) torsoProps = new MaterialPropertyBlock();
            if (headProps == null) headProps = new MaterialPropertyBlock();
        }

        private void OnDestroy()
        {
            if (instancedMat != null)
            {
                if (Application.isPlaying) Destroy(instancedMat);
                else DestroyImmediate(instancedMat);
            }
        }
    }
}
