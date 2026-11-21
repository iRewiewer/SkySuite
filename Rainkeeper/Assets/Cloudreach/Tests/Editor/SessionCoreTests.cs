using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Cloudreach.Tests
{
    public sealed class SessionCoreTests
    {
        private static readonly DateTime StartUtc = new DateTime(2026, 9, 5, 10, 0, 0, DateTimeKind.Utc);
        private static SessionEngine NewEngine(double duration = 20, int maximum = 20)
        {
            var engine = new SessionEngine();
            engine.Start(new ResolvedSettings { SessionDuration = duration, MaxActiveTargets = maximum },
                CalibrationSnapshot.Capture(new Vector3(0, 1.2f, 0), Quaternion.Euler(-90, 0, 0), Vector3.zero, CloudPosture.LyingDown, StartUtc),
                StartUtc, "DesktopSimulation");
            return engine;
        }
        private static CloudResult Cloud(string id, float lifetime = 12) => new CloudResult
        {
            CloudId = id, Zone = CloudZone.CenterMid, Lifetime = lifetime, Scale = 0.38f,
            SpawnLocalPosition = new Vector3(0, 0, 2), SpawnWorldPosition = new Vector3(0, 3.2f, 0), RelativeDirection = Vector3.forward
        };

        [Test]
        public void CalibrationKeepsFullLyingPoseAndDoesNotFollowChangedInputs()
        {
            var position = new Vector3(2, 1, 5);
            var rotation = Quaternion.Euler(-90, 25, 17);
            var snapshot = CalibrationSnapshot.Capture(position, rotation, new Vector3(0.1f, 0.2f, 0.3f), CloudPosture.LyingDown, StartUtc);
            Vector3 expected = position + rotation * (snapshot.Offset + new Vector3(0, 0, 2));
            Vector3 result = snapshot.ToWorld(new Vector3(0, 0, 2));
            Assert.That(Vector3.Distance(expected, result), Is.LessThan(0.00001f));
            Assert.That(Vector3.Distance(snapshot.ToLocal(result), new Vector3(0, 0, 2)), Is.LessThan(0.00001f));
            position = Vector3.zero; rotation = Quaternion.identity;
            Assert.That(Vector3.Distance(snapshot.ToWorld(new Vector3(0, 0, 2)), result), Is.LessThan(0.00001f));
            Assert.That(Mathf.Abs(snapshot.Rotation.x), Is.GreaterThan(0.1f));
        }

        [Test]
        public void AngularZonesUsePositiveUpAndRightWithinResolvedDistance()
        {
            var settings = new ResolvedSettings();
            Vector3 low = ZoneSampler.SampleLocal(settings, CloudZone.LeftLow, 0.5f, 0.5f, 0.5f);
            Vector3 high = ZoneSampler.SampleLocal(settings, CloudZone.RightHigh, 0.5f, 0.5f, 0.5f);
            Assert.That(low.x, Is.LessThan(0)); Assert.That(low.y, Is.LessThan(0));
            Assert.That(high.x, Is.GreaterThan(0)); Assert.That(high.y, Is.GreaterThan(0));
            Assert.That(high.z, Is.GreaterThan(0)); Assert.That(high.magnitude, Is.EqualTo(2).Within(0.0001));
        }

        [Test]
        public void ManualRequestsStayWithinPostureAndEmptyIntersectionsRejectStart()
        {
            var posture = ScriptableObject.CreateInstance<CloudreachPostureProfile>();
            var difficulty = ScriptableObject.CreateInstance<CloudreachDifficultyProfile>();
            try
            {
                posture.ApplyPreset(CloudPosture.LyingDown); difficulty.ApplyPreset("Hard");
                var resolved = ConfigurationResolver.Resolve(posture, difficulty, new SettingsOverrides { HorizontalMin = -70, TargetScale = 0.5f });
                Assert.That(resolved.HorizontalMin, Is.EqualTo(-25)); Assert.That(resolved.HorizontalMax, Is.EqualTo(25));
                Assert.That(resolved.TargetScale, Is.EqualTo(0.5f)); Assert.That(resolved.Adjustments.Count, Is.GreaterThan(0));
                Assert.That(resolved.RequestedSettings.Overrides.HorizontalMin, Is.EqualTo(-70));
                Assert.Throws<ArgumentException>(() => ConfigurationResolver.Resolve(posture, difficulty, new SettingsOverrides { DistanceMin = 8, DistanceMax = 9 }));
                posture.Zones = new[] { CloudZone.LeftLow };
                Assert.Throws<ArgumentException>(() => ConfigurationResolver.Resolve(posture, difficulty, new SettingsOverrides { Zones = new[] { CloudZone.RightHigh } }));
            }
            finally { UnityEngine.Object.DestroyImmediate(posture); UnityEngine.Object.DestroyImmediate(difficulty); }
        }

        [Test]
        public void SettingsAndCalibrationAreCopiedAtStart()
        {
            var settings = new ResolvedSettings { SessionDuration = 5 };
            var calibration = CalibrationSnapshot.Capture(Vector3.one, Quaternion.Euler(-90, 0, 0), Vector3.zero, CloudPosture.LyingDown, StartUtc);
            var engine = new SessionEngine(); engine.Start(settings, calibration, StartUtc, "DesktopSimulation");
            settings.SessionDuration = 200; settings.Zones[0] = CloudZone.RightHigh; calibration.Position = Vector3.zero;
            Assert.That(engine.Record.ConfiguredDuration, Is.EqualTo(5));
            Assert.That(engine.Record.ResolvedSettings.Zones[0], Is.EqualTo(CloudZone.LeftLow));
            Assert.That(engine.Record.Calibration.Position, Is.EqualTo(Vector3.one));
            engine.Tick(5); Assert.That(engine.IsRunning, Is.False);
        }

        [Test]
        public void SixSelectedTwoExpiredThreeCancelledProduceSeventyFivePercent()
        {
            SessionEngine engine = NewEngine();
            for (int i = 0; i < 11; i++) engine.Spawn(Cloud("c" + i, i == 6 || i == 7 ? 2 : 100), 0);
            for (int i = 0; i < 6; i++)
            {
                engine.TargetEnter("c" + i, 0.1 + i * 0.1);
                Assert.That(engine.TrySelect("c" + i, SelectionMethod.Trigger, 0.1 + i * 0.1), Is.True);
            }
            engine.Tick(2); engine.Tick(20);
            SessionStats stats = engine.Stats;
            Assert.That(stats.SelectedCount, Is.EqualTo(6)); Assert.That(stats.ExpiredCount, Is.EqualTo(2));
            Assert.That(stats.CancelledCount, Is.EqualTo(3)); Assert.That(stats.TotalSpawned, Is.EqualTo(11));
            Assert.That(stats.AccuracyPercent, Is.EqualTo(75));
            Assert.That(stats.TriggerSelections + stats.DwellSelections, Is.EqualTo(stats.SelectedCount));
            Assert.That(stats.ByZone[CloudZone.CenterMid].AccuracyPercent, Is.EqualTo(75));
        }

        [Test]
        public void DeadlineCancelsBeforeExpiryOrSelectionAndLateCallbacksDoNothing()
        {
            SessionEngine engine = NewEngine(5);
            engine.Spawn(Cloud("deadline", 5), 0); engine.TargetEnter("deadline", 1);
            Assert.That(engine.TrySelect("deadline", SelectionMethod.Trigger, 5), Is.False);
            CloudResult result = engine.Find("deadline");
            Assert.That(result.Outcome, Is.EqualTo(CloudOutcome.Cancelled));
            Assert.That(result.EndTimestamp, Is.EqualTo(5)); Assert.That(result.CumulativeTargetingTime, Is.EqualTo(4));
            Assert.That(result.TimeToSelection, Is.Null); Assert.That(engine.Stats.AccuracyPercent, Is.Null);
            string frozen = CloudreachSerialization.ToJson(engine.Record);
            engine.Tick(10); engine.End(11); engine.TargetExit("deadline", 12); engine.Log("Late", 13);
            Assert.That(engine.Spawn(Cloud("late"), 14), Is.False);
            Assert.That(CloudreachSerialization.ToJson(engine.Record), Is.EqualTo(frozen));
        }

        [Test]
        public void CallbackFirstObservedAfterDeadlineIsNeverBackdatedAsExpiry()
        {
            SessionEngine engine = NewEngine(5); engine.Spawn(Cloud("late-expiry", 2), 0);
            engine.Tick(5.1);
            Assert.That(engine.Find("late-expiry").Outcome, Is.EqualTo(CloudOutcome.Cancelled));
            Assert.That(engine.Record.ActualElapsedDuration, Is.EqualTo(5));
        }

        [Test]
        public void LifetimePrecedesSelectionDuringRunningSession()
        {
            SessionEngine engine = NewEngine(10); engine.Spawn(Cloud("expired", 2), 0); engine.TargetEnter("expired", 1);
            Assert.That(engine.TrySelect("expired", SelectionMethod.Trigger, 2), Is.False);
            Assert.That(engine.Find("expired").Outcome, Is.EqualTo(CloudOutcome.Expired));
            Assert.That(engine.Find("expired").CumulativeTargetingTime, Is.EqualTo(1));
            Assert.That(engine.Stats.AccuracyPercent, Is.EqualTo(0));
        }

        [Test]
        public void DwellRequiresContinuousHoverAndMissingTimesRemainNull()
        {
            SessionEngine engine = NewEngine(); engine.Spawn(Cloud("dwell"), 0); engine.Spawn(Cloud("never"), 0);
            engine.TargetEnter("dwell", 1); engine.TargetExit("dwell", 1.5); engine.TargetEnter("dwell", 2);
            Assert.That(engine.TrySelect("dwell", SelectionMethod.Dwell, 2.8), Is.False);
            Assert.That(engine.TrySelect("dwell", SelectionMethod.Dwell, 3.2), Is.True);
            Assert.That(engine.TrySelect("dwell", SelectionMethod.Trigger, 3.2), Is.False);
            var c = engine.Find("dwell");
            Assert.That(c.TargetingAttempts, Is.EqualTo(2)); Assert.That(c.CumulativeTargetingTime, Is.EqualTo(1.7).Within(0.0001));
            Assert.That(c.TimeToFirstTarget, Is.EqualTo(1)); Assert.That(c.TimeToSelection, Is.EqualTo(3.2));
            Assert.That(c.FirstTargetToSelection, Is.EqualTo(2.2).Within(0.0001));
            engine.End(4);
            Assert.That(engine.Find("never").FirstTargetTimestamp, Is.Null);
            Assert.That(engine.Find("never").TimeToSelection, Is.Null);
        }

        [Test]
        public void PoseCaptureIsBoundedAndTrackingLossCannotLookLikeValidOrigin()
        {
            SessionEngine engine = NewEngine();
            engine.AddPoseSample(new PoseSample { Timestamp = 1, ControllerTracked = false, ControllerPosition = Vector3.zero }, 1);
            Assert.That(engine.Record.PoseSamples[0].ControllerPosition, Is.Null);
            Assert.That(engine.AddPoseSample(new PoseSample { Timestamp = 2 }, 1), Is.False);
            Assert.That(engine.Record.Telemetry.DroppedSamples, Is.EqualTo(1));
            engine.End(3);
            Assert.That(engine.AddPoseSample(new PoseSample { Timestamp = 4 }, 1), Is.False);
            Assert.That(engine.Record.Telemetry.DroppedSamples, Is.EqualTo(1));
        }

        [Test]
        public void ReportsPreserveNullsEscapeTextAndUseInvariantNumbers()
        {
            SessionEngine engine = NewEngine(); engine.Record.ParticipantId = "<script>alert('x')</script>,\"quote\"";
            engine.Spawn(Cloud("id,\"quoted\""), 0); engine.End(1.25);
            CultureInfo previous = CultureInfo.CurrentCulture;
            string folder = Path.Combine(Path.GetTempPath(), "CloudreachCoreTests", Guid.NewGuid().ToString("N"));
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ro-RO");
                string htmlPath = CloudreachReportGenerator.Export(engine.Record, folder);
                string html = File.ReadAllText(htmlPath), csv = File.ReadAllText(Path.Combine(Path.GetDirectoryName(htmlPath), "clouds.csv"));
                var json = JObject.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(htmlPath), "session.json")));
                Assert.That(html, Does.Not.Contain("<script>")); Assert.That(html, Does.Contain("&lt;script&gt;"));
                Assert.That(html, Does.Contain("N/A")); Assert.That(csv, Does.Contain("\"1.25\""));
                Assert.That(csv, Does.Contain("\"id,\"\"quoted\"\"\""));
                Assert.That(json["CloudResults"][0]["TimeToSelection"].Type, Is.EqualTo(JTokenType.Null));
                Assert.That(json["DerivedStatistics"]["CancelledCount"].Value<int>(), Is.EqualTo(1));
                Assert.That(json["Calibration"]["Rotation"]["x"].Value<float>(), Is.LessThan(-0.5));
                Assert.That(CloudreachReportGenerator.Export(engine.Record, folder), Is.EqualTo(htmlPath));
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        [Test]
        public void ExportedRawPosesRoundTripPresentAndMissingNullableUnityValues()
        {
            SessionEngine engine = NewEngine();
            var headPosition = new Vector3(1.25f, 0.8f, -0.4f);
            var controllerPosition = new Vector3(0.3f, 1.1f, 0.6f);
            var headRotation = Quaternion.Euler(-70, 12, 8);
            var controllerRotation = Quaternion.Euler(20, -15, 35);
            var pointerOrigin = new Vector3(0.35f, 1.15f, 0.65f);
            var pointerDirection = new Vector3(0.2f, 0.8f, 0.5f).normalized;
            var hitPosition = pointerOrigin + pointerDirection * 2;
            var targetPosition = new Vector3(0.5f, 2.5f, 1.2f);
            engine.AddPoseSample(new PoseSample
            {
                Timestamp = 1, InputSource = "DesktopSimulation", ControllerSide = "simulated",
                HeadTracked = true, ControllerTracked = true, ControllerConnected = true,
                HeadPosition = headPosition, HeadRotation = headRotation,
                ControllerPosition = controllerPosition, ControllerRotation = controllerRotation,
                PointerOrigin = pointerOrigin, PointerDirection = pointerDirection,
                HitPosition = hitPosition, HitCloudId = "moving-target",
                TargetPositions = new System.Collections.Generic.Dictionary<string, Vector3> { ["moving-target"] = targetPosition }
            });
            engine.AddPoseSample(new PoseSample
            {
                Timestamp = 1.5, InputSource = "DesktopSimulation", ControllerSide = "simulated",
                HeadTracked = false, ControllerTracked = false, ControllerConnected = true
            });
            engine.End(2);
            string folder = Path.Combine(Path.GetTempPath(), "CloudreachCoreTests", Guid.NewGuid().ToString("N"));
            try
            {
                // Exercise the same complete JSON/CSV/HTML export that runs after real play.
                string report = CloudreachReportGenerator.Export(engine.Record, folder);
                string json = File.ReadAllText(Path.Combine(Path.GetDirectoryName(report), "session.json"));
                Assert.That(json, Does.Not.Contain("normalized"));
                var restored = Newtonsoft.Json.JsonConvert.DeserializeObject<CloudreachSession>(json, CloudreachSerialization.Settings);
                Assert.That(restored.PoseSamples.Count, Is.EqualTo(2));
                PoseSample present = restored.PoseSamples[0], missing = restored.PoseSamples[1];
                Assert.That(present.HeadPosition.Value, Is.EqualTo(headPosition));
                Assert.That(present.ControllerPosition.Value, Is.EqualTo(controllerPosition));
                Assert.That(Quaternion.Angle(present.HeadRotation.Value, headRotation), Is.LessThan(0.001f));
                Assert.That(Quaternion.Angle(present.ControllerRotation.Value, controllerRotation), Is.LessThan(0.001f));
                Assert.That(present.PointerOrigin.Value, Is.EqualTo(pointerOrigin));
                Assert.That(present.PointerDirection.Value, Is.EqualTo(pointerDirection));
                Assert.That(present.HitPosition.Value, Is.EqualTo(hitPosition));
                Assert.That(present.TargetPositions["moving-target"], Is.EqualTo(targetPosition));
                Assert.That(missing.HeadPosition, Is.Null); Assert.That(missing.HeadRotation, Is.Null);
                Assert.That(missing.ControllerPosition, Is.Null); Assert.That(missing.ControllerRotation, Is.Null);
                Assert.That(missing.PointerOrigin, Is.Null); Assert.That(missing.PointerDirection, Is.Null);
                Assert.That(missing.HitPosition, Is.Null); Assert.That(missing.TargetPositions, Is.Empty);
                Assert.That(missing.ControllerTracked, Is.False);
                Assert.That(File.Exists(report), Is.True);
            }
            finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        }
    }
}
