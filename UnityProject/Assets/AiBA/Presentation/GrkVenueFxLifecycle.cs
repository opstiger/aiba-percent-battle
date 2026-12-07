using AiBA.Bootstrap;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// GRK-22 · Shared venue FX lifecycle helpers for Grok exclusive auto-mount controllers.
    /// Enforces: hide non-active venue roots with SetActive(false) + Stop/Clear particles + disable lights;
    /// pause via TrainingGymRackRushDriver.IsGameplayPaused || IsInMenu (PIT-02, never timeScale).
    /// Not a second FX controller — call sites stay the sole owner of their visuals (PIT-04).
    /// </summary>
    public static class GrkVenueFxLifecycle
    {
        public static bool IsGameplayFrozen(TrainingGymRackRushDriver driver) =>
            driver != null && (driver.IsGameplayPaused || driver.IsInMenu);

        public static bool IsGameplayFrozenInScene()
        {
            var driver = Object.FindFirstObjectByType<TrainingGymRackRushDriver>();
            return IsGameplayFrozen(driver);
        }

        /// <summary>
        /// Stop emitting, clear residual particles, disable child lights, then deactivate the root.
        /// Safe to call when root is already inactive.
        /// </summary>
        public static void HideRoot(GameObject root)
        {
            if (root == null) return;
            // Clear residual particles while the hierarchy is still reachable, then deactivate.
            // Do NOT permanently disable Light.enabled — SetActive(false) already hides lights,
            // and flipping enabled would leave them dark after the next SetActive(true).
            StopAndClearParticlesUnder(root);
            if (root.activeSelf) root.SetActive(false);
        }

        public static void StopAndClearParticlesUnder(GameObject root)
        {
            if (root == null) return;
            var systems = root.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < systems.Length; i++)
                StopAndClear(systems[i]);
        }

        public static void StopAndClear(ParticleSystem ps)
        {
            if (ps == null) return;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.Clear(true);
        }

        public static void DisableLightsUnder(GameObject root)
        {
            if (root == null) return;
            var lights = root.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null) lights[i].enabled = false;
            }
        }

        public static int CountParticlesUnder(GameObject root)
        {
            if (root == null) return 0;
            int total = 0;
            var systems = root.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < systems.Length; i++)
            {
                if (systems[i] == null) continue;
                total += systems[i].particleCount;
            }
            return total;
        }

        public static void GateParticleSimulation(ParticleSystem ps, bool simulate)
        {
            if (ps == null) return;
            var emission = ps.emission;
            emission.enabled = simulate;
            if (!simulate) ps.Pause(true);
            else if (!ps.isPlaying) ps.Play(true);
        }
    }
}
