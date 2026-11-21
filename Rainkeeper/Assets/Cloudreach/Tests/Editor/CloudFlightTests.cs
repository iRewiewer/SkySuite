using NUnit.Framework;
using UnityEngine;

namespace Cloudreach.Tests
{
    public sealed class CloudFlightTests
    {
        [Test]
        public void SessionRetainsFlightPlanAndSeparatesApproachFromSelectableTiming()
        {
            var engine=new SessionEngine();
            engine.Start(new ResolvedSettings(),CalibrationSnapshot.Capture(Vector3.zero,Quaternion.identity,Vector3.zero,CloudPosture.LyingDown,System.DateTime.UtcNow),System.DateTime.UtcNow,"DesktopSimulation");
            var source=new CloudResult{CloudId="flight",Zone=CloudZone.CenterMid,SpawnLocalPosition=new Vector3(-0.1f,0,2.2f),FlightEndLocalPosition=new Vector3(0.1f,0,1.8f),
                FlightDuration=12,DriftSpeed=0.08f,VisualSpawnTimestamp=1,ApproachStartLocalPosition=new Vector3(-23,0,10),ApproachDuration=3,DepartureEndLocalPosition=new Vector3(23,0,10),DepartureDuration=3.5f};
            engine.Spawn(source,4);
            source.FlightEndLocalPosition=Vector3.zero;
            var captured=engine.Find("flight");
            Assert.That(captured.VisualSpawnTimestamp,Is.EqualTo(1));
            Assert.That(captured.SpawnTimestamp,Is.EqualTo(4));
            Assert.That(captured.FlightEndLocalPosition.z,Is.EqualTo(1.8f));
            Assert.That(captured.ApproachDuration,Is.EqualTo(3));
            Assert.That(captured.DepartureDuration,Is.EqualTo(3.5f));
            Assert.That(CloudFlight.Position(captured,2),Is.Not.EqualTo(captured.SpawnLocalPosition));
            engine.TargetEnter("flight",5);engine.TrySelect("flight",SelectionMethod.Trigger,5.5);
            Assert.That(captured.TimeToSelection,Is.EqualTo(1.5));
        }
        [Test]
        public void MovingFlightsStayInsideEnabledZonesAndSpeedLimitForTheirWholeLifetime()
        {
            var posture=ScriptableObject.CreateInstance<CloudreachPostureProfile>();
            var difficulty=ScriptableObject.CreateInstance<CloudreachDifficultyProfile>();
            try
            {
                foreach(CloudPosture p in System.Enum.GetValues(typeof(CloudPosture)))
                foreach(string level in new[]{"Easy","Medium","Hard"})
                {
                    posture.ApplyPreset(p);difficulty.ApplyPreset(level);
                    var settings=ConfigurationResolver.Resolve(posture,difficulty,new SettingsOverrides());
                    Assert.That(settings.MaxActiveTargets,Is.GreaterThan(1));
                    foreach(var zone in settings.Zones)
                    {
                        var start=ZoneSampler.SampleLocal(settings,zone,0,0.5f,1);
                        var end=ZoneSampler.SampleLocal(settings,zone,1,0.5f,0);
                        var cloud=new CloudResult{SpawnLocalPosition=start,FlightEndLocalPosition=end,DriftSpeed=settings.DriftSpeed,
                            FlightDuration=CloudFlight.Duration(start,end,settings.TargetLifetime,settings.DriftSpeed)};
                        Vector3 previous=start;
                        const float step=0.1f;
                        for(float age=step;age<settings.TargetLifetime;age+=step)
                        {
                            var current=CloudFlight.Position(cloud,age);
                            Assert.That(current.magnitude,Is.InRange(settings.DistanceMin-0.0001f,settings.DistanceMax+0.0001f));
                            float h=Mathf.Atan2(current.x,current.z)*Mathf.Rad2Deg,v=Mathf.Asin(current.normalized.y)*Mathf.Rad2Deg;
                            int col=(int)zone%3,row=(int)zone/3;
                            Assert.That(h,Is.InRange(Mathf.Lerp(settings.HorizontalMin,settings.HorizontalMax,col/3f)-0.001f,Mathf.Lerp(settings.HorizontalMin,settings.HorizontalMax,(col+1)/3f)+0.001f));
                            Assert.That(v,Is.InRange(Mathf.Lerp(settings.VerticalMin,settings.VerticalMax,row/3f)-0.001f,Mathf.Lerp(settings.VerticalMin,settings.VerticalMax,(row+1)/3f)+0.001f));
                            Assert.That(Vector3.Distance(current,previous)/step,Is.LessThanOrEqualTo(settings.DriftSpeed+0.001f));
                            previous=current;
                        }
                        Assert.That(Vector3.Distance(previous,start),Is.GreaterThan(0.05f));
                    }
                }
            }
            finally{Object.DestroyImmediate(posture);Object.DestroyImmediate(difficulty);}
        }
        [Test]
        public void ZeroSpeedOverrideRemainsStationary()
        {
            var cloud=new CloudResult{SpawnLocalPosition=new Vector3(0,0,2),FlightEndLocalPosition=Vector3.right,FlightDuration=12,DriftSpeed=0};
            Assert.That(CloudFlight.Position(cloud,5),Is.EqualTo(cloud.SpawnLocalPosition));
        }
    }
}
