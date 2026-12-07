using AiBA.Bootstrap;
using AiBA.Gameplay;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// Syncs the 3D 5-ball shooting rack meshes in TrainingGym.unity directly to
    /// live C# RackRushSession.RackStock (0..5) AND applies 1:1 ABA tricolor Money Ball
    /// styling (5th ball on normal racks; all 5 balls on 3PT Contest Money Rack Spot 3).
    /// </summary>
    public sealed class BallRackStockVisual : MonoBehaviour
    {
        [SerializeField] private TrainingGymRackRushDriver liveDriver;
        [SerializeField] private GameObject[] rackBalls = new GameObject[0];

        // Web rack-rush.js stands the passer on the outer side of the receiving groove.
        private const float AssistantLocalX = 0.26f;
        private const float AssistantLocalZ = -0.56f;
        private const float AssistantYaw = 10f;

        private Material[] defaultMaterials;
        private Material moneyBallMaterial;
        private Texture2D moneyBallTexture;
        private int lastStock = -1;
        private int lastStyleKey = -1;

        private void Awake()
        {
            if (liveDriver == null) liveDriver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            CacheDefaultMaterials();
            InstallRackGeometry();
        }

        /// <summary>
        /// Swaps the generated gray frame for the ported five-ball rack and seats the stock on the
        /// web slots. Local-space only: TrainingGymSpotSynchronizer owns the root pose.
        /// </summary>
        public void InstallRackGeometry()
        {
            CurryPreviewRackGeometry.ReplaceFrame(gameObject);

            if (rackBalls != null)
            {
                for (int i = 0; i < rackBalls.Length; i++)
                {
                    if (rackBalls[i] == null) continue;
                    var ball = rackBalls[i].transform;
                    ball.localPosition = CurryPreviewRackGeometry.SlotLocal(i);
                    ball.localRotation = Quaternion.Euler(i * 37f, i * 53f, i * 17f);
                }
            }

            var assistant = transform.Find("RackRushAssistant");
            if (assistant != null)
            {
                assistant.localPosition = new Vector3(
                    AssistantLocalX, -CurryPreviewRackGeometry.StandHeight, AssistantLocalZ);
                assistant.localRotation = Quaternion.Euler(0f, AssistantYaw, 0f);
            }
        }

        private void OnDestroy()
        {
            if (moneyBallMaterial != null)
            {
                if (Application.isPlaying) Destroy(moneyBallMaterial);
                else DestroyImmediate(moneyBallMaterial);
            }
            if (moneyBallTexture != null)
            {
                if (Application.isPlaying) Destroy(moneyBallTexture);
                else DestroyImmediate(moneyBallTexture);
            }
        }

        private void LateUpdate()
        {
            SyncStock();
        }

        public void SyncStock()
        {
            if (rackBalls == null || rackBalls.Length == 0) return;
            CacheDefaultMaterials();

            int stock = rackBalls.Length;
            GameModeKind mode = GameModeKind.RackRushClassic;
            int spotIdx = 2;

            if (liveDriver != null && liveDriver.Session != null && !liveDriver.IsInMenu)
            {
                stock = Mathf.Clamp(liveDriver.Session.RackStock, 0, rackBalls.Length);
                mode = liveDriver.Session.Mode;
                spotIdx = liveDriver.Session.ActiveSpotIndex;
            }

            bool allMoney = mode == GameModeKind.ThreePointContest && spotIdx == 3;
            bool lastIsMoney = mode != GameModeKind.FreePractice;
            int styleKey = ((int)mode << 8) | (spotIdx << 2) | (allMoney ? 2 : 0) | (lastIsMoney ? 1 : 0);

            if (stock == lastStock && styleKey == lastStyleKey) return;
            lastStock = stock;
            lastStyleKey = styleKey;

            EnsureMoneyBallMaterial();

            for (int i = 0; i < rackBalls.Length; i++)
            {
                GameObject ball = rackBalls[i];
                if (ball == null) continue;
                ball.SetActive(i < stock);

                var r = ball.GetComponentInChildren<Renderer>();
                if (r != null)
                {
                    // Index 0 is the last ball remaining when stock drops to 1 (the 5th / money ball)
                    bool useMoney = allMoney || (lastIsMoney && i == 0);
                    Material target = useMoney && moneyBallMaterial != null
                        ? moneyBallMaterial
                        : (defaultMaterials != null && i < defaultMaterials.Length ? defaultMaterials[i] : r.sharedMaterial);
                    if (target != null && r.sharedMaterial != target)
                        r.sharedMaterial = target;
                }
            }
        }

        private void CacheDefaultMaterials()
        {
            if (defaultMaterials != null || rackBalls == null || rackBalls.Length == 0) return;
            // Factory material, not the scene's bare leather asset: Awake may run before
            // TrainingGymHudPlaceholder upgrades the scene balls.
            defaultMaterials = new Material[rackBalls.Length];
            for (int i = 0; i < defaultMaterials.Length; i++)
                defaultMaterials[i] = BasketballFactory.SharedMaterial;
        }

        private void EnsureMoneyBallMaterial()
        {
            if (moneyBallMaterial != null) return;
            const int w = 128, h = 64;
            var px = new Color32[w * h];
            var red = new Color32(204, 30, 44, 255);
            var white = new Color32(244, 240, 232, 255);
            var blue = new Color32(24, 59, 122, 255);
            var seam = new Color32(24, 22, 24, 255);

            for (int y = 0; y < h; y++)
            {
                bool horizSeam = Mathf.Abs(y - h / 2) <= 1;
                for (int x = 0; x < w; x++)
                {
                    int band = (x * 6) / w;
                    bool vertSeam = (x % (w / 6)) <= 1;
                    Color32 c = (horizSeam || vertSeam) ? seam : (band % 3 == 0 ? red : (band % 3 == 1 ? white : blue));
                    px[y * w + x] = c;
                }
            }
            moneyBallTexture = new Texture2D(w, h, TextureFormat.RGBA32, true) { filterMode = FilterMode.Bilinear };
            moneyBallTexture.SetPixels32(px);
            moneyBallTexture.Apply(true);

            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            moneyBallMaterial = new Material(shader) { color = Color.white };
            if (moneyBallMaterial.HasProperty("_BaseMap")) moneyBallMaterial.SetTexture("_BaseMap", moneyBallTexture);
            if (moneyBallMaterial.HasProperty("_MainTex")) moneyBallMaterial.SetTexture("_MainTex", moneyBallTexture);
            if (moneyBallMaterial.HasProperty("_Metallic")) moneyBallMaterial.SetFloat("_Metallic", 0.04f);
            if (moneyBallMaterial.HasProperty("_Smoothness")) moneyBallMaterial.SetFloat("_Smoothness", 0.36f);
            if (moneyBallMaterial.HasProperty("_Glossiness")) moneyBallMaterial.SetFloat("_Glossiness", 0.36f);
        }
    }
}
