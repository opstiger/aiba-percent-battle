using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace AiBA.Runtime
{
    public enum LeaderboardEnvironment
    {
        Sandbox = 0,
        Development = 1,
        Production = 2
    }

    public enum SubmissionSyncState
    {
        Idle = 0,
        Synced = 1,
        OfflineQueued = 2,
        Retrying = 3,
        DuplicateIgnored = 4,
        BlockedTestBuild = 5,
        Failed = 6
    }

    [Serializable]
    public struct RunRecordSubmission
    {
        public int schemaVersion;
        public long runId;
        public string modeId;
        public int levelReached;
        public int totalScore;
        public int makes;
        public int attempts;
        public int elapsedMs;
        public string control;
        public bool isTestBuild;
        public LeaderboardEnvironment targetEnvironment;
        public string idempotencyKey;
    }

    [Serializable]
    public struct SubmissionReceipt
    {
        public SubmissionSyncState state;
        public long runId;
        public string message;
        public int pendingCount;
    }

    [Serializable]
    public sealed class PlayerSaveProfile
    {
        public int schemaVersion = LocalSandboxPersistenceStore.CurrentSchemaVersion;
        public string playerId = "local-guest";
        public string displayName = "Player";
        public int bestRackRushScore;
        public int totalRuns;
        public int pendingRetryCount;
        public List<long> submittedRunIds = new List<long>();
    }

    /// <summary>
    /// NAT-03 presentation-to-platform contract for local persistence, identity, and
    /// isolated leaderboard submissions. Codex's NAT-03 native/backend service plugs in via
    /// PersistenceLeaderboardBridge.RegisterService(...).
    /// </summary>
    public interface IPersistenceLeaderboardService
    {
        LeaderboardEnvironment ActiveEnvironment { get; }
        bool IsTestBuild { get; }
        PlayerSaveProfile GetProfile();
        SubmissionReceipt SubmitRun(RunRecordSubmission submission);
        SubmissionReceipt RetryPending();
        bool MigrateFromJson(string legacyJson);
    }

    public static class PersistenceLeaderboardBridge
    {
        private static Func<IPersistenceLeaderboardService> factory;
        private static IPersistenceLeaderboardService instance;
        public static Uri LocalWorkerUrl
        {
            get
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                string configured = Environment.GetEnvironmentVariable("AIBA_SANDBOX_LEADERBOARD_URL");
                if (Uri.TryCreate(configured, UriKind.Absolute, out var url) && url.IsLoopback &&
                    url.Scheme == Uri.UriSchemeHttp && url.AbsolutePath == "/" &&
                    string.IsNullOrEmpty(url.Query) && string.IsNullOrEmpty(url.Fragment) && string.IsNullOrEmpty(url.UserInfo))
                    return url;
#endif
                return null;
            }
        }

        public static void RegisterService(Func<IPersistenceLeaderboardService> serviceFactory)
        {
            factory = serviceFactory;
            instance = null;
        }

        public static IPersistenceLeaderboardService Current =>
            instance ??= (factory != null ? factory.Invoke() : new LocalSandboxPersistenceStore(LeaderboardEnvironment.Sandbox, true,
                Path.Combine(Application.persistentDataPath, "rack-rush-sandbox.json"), queueForUpload: true));
    }

    /// <summary>
    /// Deterministic local/sandbox implementation enforcing NAT-03 safety invariants:
    /// 1) Test/dev builds are strictly blocked from writing to Production leaderboards.
    /// 2) Duplicate runId / idempotencyKey submissions are ignored.
    /// 3) Offline or failed submissions queue cleanly and flush on RetryPending().
    /// 4) Legacy v0/v1 JSON save payloads migrate cleanly to CurrentSchemaVersion without data loss.
    /// </summary>
    public sealed class LocalSandboxPersistenceStore : IPersistenceLeaderboardService
    {
        public const int CurrentSchemaVersion = 2;

        [Serializable]
        private sealed class SaveData
        {
            public int formatVersion = CurrentSchemaVersion;
            public string installId;
            public PlayerSaveProfile profile = new PlayerSaveProfile();
            public List<string> keys = new List<string>();
            public List<RunRecordSubmission> recentRuns = new List<RunRecordSubmission>();
            public List<RunRecordSubmission> pending = new List<RunRecordSubmission>();
        }

        private readonly string savePath;
        private readonly bool queueForUpload;
        private SaveData data = new SaveData();
        private bool loadFailed;

        public LeaderboardEnvironment ActiveEnvironment { get; }
        public bool IsTestBuild { get; }
        public bool SimulateOffline { get; set; }

        public LocalSandboxPersistenceStore(LeaderboardEnvironment env = LeaderboardEnvironment.Sandbox,
            bool isTestBuild = true, string savePath = null, bool queueForUpload = false)
        {
            ActiveEnvironment = env;
            IsTestBuild = isTestBuild;
            this.savePath = savePath;
            this.queueForUpload = queueForUpload;
            if (savePath == null || !File.Exists(savePath)) return;
            try
            {
                string saved = File.ReadAllText(savePath);
                var loaded = JsonUtility.FromJson<SaveData>(saved);
                if (loaded?.profile != null && loaded.formatVersion == CurrentSchemaVersion &&
                    loaded.profile.schemaVersion == CurrentSchemaVersion && loaded.pending != null &&
                    loaded.keys != null && loaded.recentRuns != null && loaded.profile.submittedRunIds != null)
                {
                    data = loaded;
                    data.profile.pendingRetryCount = data.pending.Count;
                }
                else if (!MigrateFromJson(saved))
                {
                    loadFailed = true;
                }
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException)
            {
                loadFailed = true;
                Debug.LogWarning("[AiBA][NAT-03] Local results could not be opened.");
            }
        }

        public PlayerSaveProfile GetProfile() => data.profile;

        public SubmissionReceipt SubmitRun(RunRecordSubmission submission)
        {
            if (submission.runId <= 0)
                return Receipt(SubmissionSyncState.Failed, "Invalid run ID.", submission.runId);
            if (ActiveEnvironment == LeaderboardEnvironment.Production ||
                submission.targetEnvironment == LeaderboardEnvironment.Production)
                return Receipt(SubmissionSyncState.BlockedTestBuild, "Production sync is disabled in this build.", submission.runId);

            string key = string.IsNullOrEmpty(submission.idempotencyKey)
                ? $"run-{submission.runId}"
                : submission.idempotencyKey;
            if (data.keys.Contains(key))
                return Receipt(SubmissionSyncState.DuplicateIgnored, "Score already saved.", submission.runId);

            var next = CopyData();
            submission.idempotencyKey = key;
            next.keys.Add(key);
            next.recentRuns.Insert(0, submission);
            if (next.recentRuns.Count > 50) next.recentRuns.RemoveAt(50);
            next.profile.totalRuns++;
            next.profile.bestRackRushScore = Math.Max(next.profile.bestRackRushScore, submission.totalScore);
            bool offline = SimulateOffline || (savePath != null && Application.internetReachability == NetworkReachability.NotReachable);
            if (offline || queueForUpload) next.pending.Add(submission);
            else next.profile.submittedRunIds.Add(submission.runId);

            if (!Commit(next)) return Receipt(SubmissionSyncState.Failed, "Could not save this score.", submission.runId);
            return offline || queueForUpload
                ? Receipt(SubmissionSyncState.OfflineQueued, PersistenceLeaderboardBridge.LocalWorkerUrl != null
                    ? $"Saved locally · {data.pending.Count} pending" : "Score saved locally.", submission.runId)
                : Receipt(SubmissionSyncState.Synced, "Score saved locally.", submission.runId);
        }

        public SubmissionReceipt RetryPending()
        {
            if (data.pending.Count == 0) return Receipt(SubmissionSyncState.Idle, "No pending scores.");
            if (SimulateOffline || (savePath != null && Application.internetReachability == NetworkReachability.NotReachable))
                return Receipt(SubmissionSyncState.OfflineQueued, $"Still offline · {data.pending.Count} pending");

            if (queueForUpload)
                return PersistenceLeaderboardBridge.LocalWorkerUrl != null
                    ? Receipt(SubmissionSyncState.Retrying, "Retrying sandbox upload…")
                    : Receipt(SubmissionSyncState.OfflineQueued, "Saved locally · Sandbox unavailable.");

            var next = CopyData();
            foreach (var run in next.pending) next.profile.submittedRunIds.Add(run.runId);
            next.pending.Clear();
            return Commit(next)
                ? Receipt(SubmissionSyncState.Synced, "Sandbox queue cleared.")
                : Receipt(SubmissionSyncState.Failed, "Could not save pending scores.");
        }

        public string GetOrCreateInstallId()
        {
            if (!string.IsNullOrEmpty(data.installId)) return data.installId;
            var next = CopyData();
            next.installId = Guid.NewGuid().ToString("N");
            return Commit(next) ? data.installId : null;
        }

        public bool TryPeekPending(out RunRecordSubmission submission)
        {
            submission = data.pending.Count > 0 ? data.pending[0] : default;
            return queueForUpload && submission.runId > 0 && submission.targetEnvironment != LeaderboardEnvironment.Production;
        }

        public bool Acknowledge(string key)
        {
            if (!queueForUpload || !TryPeekPending(out var run) || run.idempotencyKey != key) return false;
            var next = CopyData();
            next.pending.RemoveAt(0);
            next.profile.submittedRunIds.Add(run.runId);
            return Commit(next);
        }

        [Serializable]
        private sealed class LegacyProfileV1
        {
            public int schemaVersion;
            public string playerId;
            public string displayName;
            public int bestRackRushScore;
            public int totalRuns;
        }

        public bool MigrateFromJson(string legacyJson)
        {
            if (string.IsNullOrWhiteSpace(legacyJson)) return false;
            try
            {
                var legacy = JsonUtility.FromJson<LegacyProfileV1>(legacyJson);
                if (legacy == null || legacy.schemaVersion < 0 || legacy.schemaVersion > 1) return false;
                if (string.IsNullOrEmpty(legacy.playerId) && legacy.schemaVersion != 1) return false;
                var next = CopyData();
                if (!string.IsNullOrEmpty(legacy.playerId)) next.profile.playerId = legacy.playerId;
                if (!string.IsNullOrEmpty(legacy.displayName)) next.profile.displayName = legacy.displayName;
                next.profile.bestRackRushScore = Math.Max(next.profile.bestRackRushScore, legacy.bestRackRushScore);
                next.profile.totalRuns = Math.Max(next.profile.totalRuns, legacy.totalRuns);
                return Commit(next);
            }
            catch (ArgumentException) { return false; }
        }

        private SaveData CopyData() => JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));

        private bool Commit(SaveData next)
        {
            if (loadFailed) return false;
            next.profile.pendingRetryCount = next.pending.Count;
            if (savePath != null)
            {
                try
                {
                    string temporary = savePath + ".tmp";
                    File.WriteAllText(temporary, JsonUtility.ToJson(next));
                    if (File.Exists(savePath)) File.Replace(temporary, savePath, null);
                    else File.Move(temporary, savePath);
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
                {
                    Debug.LogWarning("[AiBA][NAT-03] Local results could not be saved.");
                    return false;
                }
            }
            data = next;
            return true;
        }

        private SubmissionReceipt Receipt(SubmissionSyncState state, string message, long runId = 0) =>
            new SubmissionReceipt { state = state, message = message, runId = runId, pendingCount = data.pending.Count };
    }
}
