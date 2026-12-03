using System;
using System.IO;
using UnityEngine;

namespace SkySuite
{
    // Holds only round-local counters. Reading XR input and Unity transforms stays on the game thread.
    sealed class SkyRoundQuality
    {
        double headTrackedSeconds;
        double controllerTrackedSeconds;
        double pointerTrackedSeconds;
        int frames;
        int framesOver33Milliseconds;
        float largestFrameSeconds;

        public void Observe(float delta, bool headTracked, bool controllerTracked, bool pointerTracked)
        {
            frames++;
            if (delta > 1f / 30f)
            {
                framesOver33Milliseconds++;
            }
            largestFrameSeconds = Mathf.Max(largestFrameSeconds, delta);
            if (headTracked)
            {
                headTrackedSeconds += delta;
            }
            if (controllerTracked)
            {
                controllerTrackedSeconds += delta;
            }
            if (pointerTracked)
            {
                pointerTrackedSeconds += delta;
            }
        }

        public object Snapshot() => new
        {
            ActiveFrames = frames,
            FramesOver33Milliseconds = framesOver33Milliseconds,
            LargestFrameSeconds = largestFrameSeconds,
            HeadTrackedActiveSeconds = headTrackedSeconds,
            ControllerTrackedActiveSeconds = controllerTrackedSeconds,
            PointerTrackedActiveSeconds = pointerTrackedSeconds
        };

        public static string CreateFolderPath(string persistentDataPath, DateTime startedUtc, string sessionId)
        {
            var stamp = startedUtc.ToString("yyyyMMdd_HHmmss", System.Globalization.CultureInfo.InvariantCulture);
            return Path.Combine(persistentDataPath, "Sessions", stamp + "_" + sessionId);
        }
    }
}
