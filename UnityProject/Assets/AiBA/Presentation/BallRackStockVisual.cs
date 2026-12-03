using AiBA.Bootstrap;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// Syncs the 3D 5-ball shooting rack meshes in TrainingGym.unity directly to
    /// the live C# RackRushSession.RackStock count (0..5).
    /// </summary>
    public sealed class BallRackStockVisual : MonoBehaviour
    {
        [SerializeField] private TrainingGymRackRushDriver liveDriver;
        [SerializeField] private GameObject[] rackBalls = new GameObject[0];

        private int lastStock = -1;

        private void Awake()
        {
            if (liveDriver == null) liveDriver = FindFirstObjectByType<TrainingGymRackRushDriver>();
        }

        private void LateUpdate()
        {
            SyncStock();
        }

        public void SyncStock()
        {
            if (rackBalls == null || rackBalls.Length == 0) return;

            int stock = rackBalls.Length;
            if (liveDriver != null && liveDriver.Session != null && !liveDriver.IsInMenu)
            {
                stock = Mathf.Clamp(liveDriver.Session.RackStock, 0, rackBalls.Length);
            }

            if (stock == lastStock) return;
            lastStock = stock;

            for (int i = 0; i < rackBalls.Length; i++)
            {
                if (rackBalls[i] != null)
                {
                    rackBalls[i].SetActive(i < stock);
                }
            }
        }
    }
}
