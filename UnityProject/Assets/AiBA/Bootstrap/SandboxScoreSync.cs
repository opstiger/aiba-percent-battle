using System;
using System.Collections;
using System.Text;
using AiBA.Runtime;
using UnityEngine;
using UnityEngine.Networking;

namespace AiBA.Bootstrap
{
    public sealed class SandboxScoreSync : MonoBehaviour
    {
        [Serializable] private sealed class IdentityRequest { public string install_id; }
        [Serializable] private sealed class IdentityResponse { public string player_id; public string player_token; public bool ok; }
        [Serializable] private sealed class RunResponse { public string run_id; public bool ok; }
        [Serializable] private sealed class ScoreRequest
        {
            public string client_run_id;
            public string mode = "rack-rush";
            public string variant = "classic";
            public string difficulty = "normal";
            public string control;
            public int total;
            public int makes;
            public int attempts;
            public int elapsedMs;
        }

        private LocalSandboxPersistenceStore store;
        private Uri endpoint;
        private bool uploading;

        public void Initialize(LocalSandboxPersistenceStore localStore, Uri localEndpoint)
        {
            store = localStore;
            endpoint = localEndpoint;
        }

        private void Start() => RetryNow();

        private void OnApplicationPause(bool paused)
        {
            if (!paused) RetryNow();
        }

        public void RetryNow()
        {
            if (uploading || endpoint == null || !store.TryPeekPending(out _)) return;
            uploading = true;
            StartCoroutine(Flush());
        }

        private IEnumerator Flush()
        {
            try
            {
                string installId = store.GetOrCreateInstallId();
                if (string.IsNullOrEmpty(installId)) yield break;
                IdentityResponse identity;
                using (var request = Post("v1/players", new IdentityRequest { install_id = installId }))
                {
                    yield return request.SendWebRequest();
                    identity = Read<IdentityResponse>(request);
                }
                if (identity?.ok != true || string.IsNullOrEmpty(identity.player_id) ||
                    string.IsNullOrEmpty(identity.player_token)) yield break;

                while (store.TryPeekPending(out var run))
                {
                    var body = new ScoreRequest
                    {
                        client_run_id = run.idempotencyKey, total = run.totalScore, makes = run.makes,
                        attempts = run.attempts, elapsedMs = run.elapsedMs, control = run.control
                    };
                    using var request = Post("v1/runs", body);
                    request.SetRequestHeader("X-AIBA-Player-ID", identity.player_id);
                    request.SetRequestHeader("Authorization", "Bearer " + identity.player_token);
                    yield return request.SendWebRequest();
                    var result = Read<RunResponse>(request);
                    if (result?.ok != true || string.IsNullOrEmpty(result.run_id) || !store.Acknowledge(run.idempotencyKey))
                        yield break;
                }
            }
            finally { uploading = false; }
        }

        private UnityWebRequest Post(string path, object body)
        {
            var request = new UnityWebRequest(new Uri(endpoint, path).AbsoluteUri, "POST");
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body)));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.redirectLimit = 0;
            request.timeout = 5;
            return request;
        }

        private static T Read<T>(UnityWebRequest request) where T : class
        {
            if (request.result != UnityWebRequest.Result.Success) return null;
            try { return JsonUtility.FromJson<T>(request.downloadHandler.text); }
            catch (ArgumentException) { return null; }
        }
    }
}
