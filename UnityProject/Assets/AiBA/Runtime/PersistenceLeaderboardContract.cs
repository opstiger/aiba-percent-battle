using System;
using System.Collections.Generic;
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

        public static void RegisterService(Func<IPersistenceLeaderboardService> serviceFactory)
        {
            factory = serviceFactory;
            instance = null;
        }

        public static IPersistenceLeaderboardService Current =>
            instance ??= (factory != null ? factory.Invoke() : new LocalSandboxPersistenceStore(LeaderboardEnvironment.Sandbox, true));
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

        private readonly PlayerSaveProfile profile = new PlayerSaveProfile();
        private readonly HashSet<string> seenKeys = new HashSet<string>();
        private readonly List<RunRecordSubmission> pendingQueue = new List<RunRecordSubmission>();

        public LeaderboardEnvironment ActiveEnvironment { get; }
        public bool IsTestBuild { get; }
        public bool SimulateOffline { get; set; }

        public LocalSandboxPersistenceStore(LeaderboardEnvironment env = LeaderboardEnvironment.Sandbox, bool isTestBuild = true)
        {
            ActiveEnvironment = env;
            IsTestBuild = isTestBuild;
        }

        public PlayerSaveProfile GetProfile()
        {
            profile.pendingRetryCount = pendingQueue.Count;
            return profile;
        }

        public SubmissionReceipt SubmitRun(RunRecordSubmission submission)
        {
            if (submission.runId <= 0)
            {
                return new SubmissionReceipt
                {
                    state = SubmissionSyncState.Failed,
                    runId = submission.runId,
                    message = "Invalid runId.",
                    pendingCount = pendingQueue.Count
                };
            }

            // Hard NAT-03 guard: test/dev clients may never write to Production leaderboard.
            if ((IsTestBuild || submission.isTestBuild) && submission.targetEnvironment == LeaderboardEnvironment.Production)
            {
                return new SubmissionReceipt
                {
                    state = SubmissionSyncState.BlockedTestBuild,
                    runId = submission.runId,
                    message = "Blocked: test build cannot write to Production leaderboard.",
                    pendingCount = pendingQueue.Count
                };
            }

            string key = string.IsNullOrEmpty(submission.idempotencyKey)
                ? $"run-{submission.runId}"
                : submission.idempotencyKey;

            if (seenKeys.Contains(key) || profile.submittedRunIds.Contains(submission.runId))
            {
                return new SubmissionReceipt
                {
                    state = SubmissionSyncState.DuplicateIgnored,
                    runId = submission.runId,
                    message = "Already recorded (duplicate ignored).",
                    pendingCount = pendingQueue.Count
                };
            }

            // Update local best & run count immediately so offline progress is never lost.
            if (submission.totalScore > profile.bestRackRushScore)
                profile.bestRackRushScore = submission.totalScore;
            profile.totalRuns++;

            if (SimulateOffline)
            {
                for (int i = 0; i < pendingQueue.Count; i++)
                {
                    if (pendingQueue[i].runId == submission.runId)
                    {
                        return new SubmissionReceipt
                        {
                            state = SubmissionSyncState.DuplicateIgnored,
                            runId = submission.runId,
                            message = "Already queued offline.",
                            pendingCount = pendingQueue.Count
                        };
                    }
                }
                pendingQueue.Add(submission);
                profile.pendingRetryCount = pendingQueue.Count;
                return new SubmissionReceipt
                {
                    state = SubmissionSyncState.OfflineQueued,
                    runId = submission.runId,
                    message = $"Saved locally · {pendingQueue.Count} pending sync",
                    pendingCount = pendingQueue.Count
                };
            }

            seenKeys.Add(key);
            profile.submittedRunIds.Add(submission.runId);
            profile.pendingRetryCount = pendingQueue.Count;
            return new SubmissionReceipt
            {
                state = SubmissionSyncState.Synced,
                runId = submission.runId,
                message = $"Synced ({ActiveEnvironment})",
                pendingCount = pendingQueue.Count
            };
        }

        public SubmissionReceipt RetryPending()
        {
            if (pendingQueue.Count == 0)
            {
                return new SubmissionReceipt
                {
                    state = SubmissionSyncState.Idle,
                    message = "No pending records.",
                    pendingCount = 0
                };
            }

            if (SimulateOffline)
            {
                return new SubmissionReceipt
                {
                    state = SubmissionSyncState.OfflineQueued,
                    runId = pendingQueue[0].runId,
                    message = $"Still offline · {pendingQueue.Count} pending",
                    pendingCount = pendingQueue.Count
                };
            }

            int syncedCount = 0;
            long lastRun = 0;
            for (int i = 0; i < pendingQueue.Count; i++)
            {
                var item = pendingQueue[i];
                if ((IsTestBuild || item.isTestBuild) && item.targetEnvironment == LeaderboardEnvironment.Production)
                    continue;
                string key = string.IsNullOrEmpty(item.idempotencyKey) ? $"run-{item.runId}" : item.idempotencyKey;
                if (seenKeys.Add(key) && !profile.submittedRunIds.Contains(item.runId))
                {
                    profile.submittedRunIds.Add(item.runId);
                }
                lastRun = item.runId;
                syncedCount++;
            }
            pendingQueue.Clear();
            profile.pendingRetryCount = 0;

            return new SubmissionReceipt
            {
                state = SubmissionSyncState.Synced,
                runId = lastRun,
                message = $"Synced {syncedCount} queued run(s) ({ActiveEnvironment})",
                pendingCount = 0
            };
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
                if (legacy == null) return false;
                if (!string.IsNullOrEmpty(legacy.playerId)) profile.playerId = legacy.playerId;
                if (!string.IsNullOrEmpty(legacy.displayName)) profile.displayName = legacy.displayName;
                if (legacy.bestRackRushScore > profile.bestRackRushScore)
                    profile.bestRackRushScore = legacy.bestRackRushScore;
                if (legacy.totalRuns > profile.totalRuns)
                    profile.totalRuns = legacy.totalRuns;
                profile.schemaVersion = CurrentSchemaVersion;
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
