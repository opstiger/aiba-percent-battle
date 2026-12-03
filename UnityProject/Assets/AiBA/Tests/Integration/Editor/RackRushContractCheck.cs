using System;
using System.IO;
using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Tests.Integration
{
    public static class RackRushContractCheck
    {
        [Serializable]
        private sealed class Sample
        {
            public string schemaVersion = "";
            public string baselineWebSha = "";
            public int ticksPerSecond = 0;
            public CourtPoint hoopCenter = default;
            public double rimCenterlineRadius = 0;
            public double rimTubeRadius = 0;
            public double ballRadius = 0;
            public RackRushCommand[] commands = Array.Empty<RackRushCommand>();
            public RackRushSnapshot[] snapshots = Array.Empty<RackRushSnapshot>();
            public RackRushNotice[] events = Array.Empty<RackRushNotice>();
        }

        public static void Run()
        {
            var file = Path.Combine(Application.dataPath, "..", "TestData", "rack-rush-contract-v0.1.0.json");
            var sample = JsonUtility.FromJson<Sample>(File.ReadAllText(file));
            Require(sample.schemaVersion == ContractVersion.SchemaVersion &&
                sample.baselineWebSha == ContractVersion.BaselineWebSha && sample.ticksPerSecond == 60, "schema");
            Near(sample.hoopCenter.x, TrainingGymConfig.HoopCenter.x, "hoop x");
            Near(sample.hoopCenter.y, TrainingGymConfig.HoopCenter.y, "hoop y");
            Near(sample.hoopCenter.z, TrainingGymConfig.HoopCenter.z, "hoop z");
            Near(sample.rimCenterlineRadius, TrainingGymConfig.RimCenterlineRadius, "rim centerline");
            Near(sample.rimTubeRadius, TrainingGymConfig.RimTubeRadius, "rim tube");
            Near(sample.rimCenterlineRadius - sample.rimTubeRadius, TrainingGymConfig.RimInnerRadius, "rim opening");
            Near(sample.ballRadius, TrainingGymConfig.BallRadius, "ball radius");

            var cursor = new RackRushMessageCursor();
            Require(!cursor.TryAcceptCommand(sample.commands[0]), "unopened run");
            Require(cursor.BeginRun(sample.commands[0].runId), "begin run");
            foreach (var command in sample.commands)
            {
                Require(cursor.TryAcceptCommand(command), "new command");
                Require(!cursor.TryAcceptCommand(command), "duplicate command");
            }
            foreach (var notice in sample.events)
            {
                Require(cursor.TryAcceptNotice(notice), "new event");
                Require(!cursor.TryAcceptNotice(notice), "duplicate event");
            }

            Require(!cursor.TryAcceptCommand(sample.commands[0]), "out-of-order command");
            Require(!cursor.TryAcceptNotice(sample.events[0]), "out-of-order event");
            Require(!cursor.BeginRun(sample.commands[0].runId), "same run reset");
            Require(cursor.BeginRun(sample.commands[0].runId + 1), "retry");
            Require(!cursor.TryAcceptCommand(sample.commands[2]), "late command from previous run");
            Require(!cursor.TryAcceptNotice(sample.events[1]), "late event from previous run");
            var next = sample.commands[0];
            next.runId++;
            Require(cursor.TryAcceptCommand(next), "sequence resets with new run");

            var release = sample.events[0];
            var launched = Array.Find(sample.snapshots, frame => frame.tick == release.tick);
            Require(release.kind == RackRushEvent.BallReleased && release.shotId == launched.shotId &&
                launched.phase == RackRushPhase.Flight, "release snapshot");
            Near(release.ballPosition.x, launched.ballPosition.x, "release x");
            Near(release.ballPosition.y, launched.ballPosition.y, "release y");
            Near(release.ballPosition.z, launched.ballPosition.z, "release z");
            var result = sample.events[1];
            var final = sample.snapshots[sample.snapshots.Length - 1];
            Require(result.kind == RackRushEvent.ShotResolved && result.made && result.points == 2 &&
                result.shotId == release.shotId && final.totalScore == result.points &&
                final.tick == result.tick && final.lastEventSequence == result.sequence, "score snapshot");

            Debug.Log("[AiBA][CTR-01] PASS schema, gym geometry, release, score, duplicate and stale messages");
        }

        private static void Near(double actual, double expected, string name)
        {
            Require(Math.Abs(actual - expected) < 0.00001, name);
        }

        private static void Require(bool predicate, string name)
        {
            if (!predicate)
                throw new InvalidOperationException("[AiBA][CTR-01] " + name);
        }
    }
}
