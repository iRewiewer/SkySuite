using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

namespace SkySuite
{
    internal sealed class SkySceneryBenchmark : MonoBehaviour
    {
        const string LaunchFlag = "--skysuite-scenery-benchmark";
        const string OutputVariable = "SKYSUITE_SCRATCH";
        const float WarmupSeconds = 4f;
        const double SampleSeconds = 10d;
        string outputDirectory;

        [Serializable]
        sealed class Result
        {
            public string Game = Application.productName;
            public string Failure = "";
            public bool Passed;
            public int Frames;
            public double ElapsedSeconds;
            public double MedianFrameMilliseconds = -1d;
            public double P95FrameMilliseconds = -1d;
            public int FramesOver33Milliseconds;
            public long DrawCallsMedian = -1;
            public long BatchesMedian = -1;
            public long TrianglesMedian = -1;
            public int ActiveMeshRenderers;
            public string GraphicsDevice = SystemInfo.graphicsDeviceName;
            public string GraphicsApi = SystemInfo.graphicsDeviceType.ToString();
            public int Width;
            public int Height;
            public int AntiAliasing;
            public float ShadowDistance;
            public int ShadowCascades;
            public int VSyncCount;
            public int TargetFrameRate;
            public string Screenshot = "";
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Activate()
        {
            if (Application.platform != RuntimePlatform.WindowsPlayer ||
                Array.IndexOf(Environment.GetCommandLineArgs(), LaunchFlag) < 0)
            {
                return;
            }

            var scratch = Environment.GetEnvironmentVariable(OutputVariable);
            if (string.IsNullOrWhiteSpace(scratch))
            {
                Debug.LogError($"{LaunchFlag} requires {OutputVariable} for the result.");
                Application.Quit(2);
                return;
            }

            var benchmark = new GameObject("SkySuite scenery benchmark").AddComponent<SkySceneryBenchmark>();
            benchmark.outputDirectory = scratch;
        }

        IEnumerator Start()
        {
            var result = new Result();
            var game = FindFirstObjectByType<SkyGameBase>();
            double readyDeadline = Time.realtimeSinceStartupAsDouble + 20d;
            while (game && !game.WorldReady && Time.realtimeSinceStartupAsDouble < readyDeadline)
            {
                yield return null;
            }

            if (!game || !game.WorldReady || !game.Input || game.Input.IsXR || Application.isBatchMode ||
                SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || game.State != SkySessionState.Ready)
            {
                result.Failure = "The benchmark requires a rendered desktop player in Ready.";
                Finish(result);
                yield break;
            }

            yield return new WaitForSecondsRealtime(WarmupSeconds);

            result.Width = Screen.width;
            result.Height = Screen.height;
            result.AntiAliasing = QualitySettings.antiAliasing;
            result.ShadowDistance = QualitySettings.shadowDistance;
            result.ShadowCascades = QualitySettings.shadowCascades;
            result.VSyncCount = QualitySettings.vSyncCount;
            result.TargetFrameRate = Application.targetFrameRate;
            foreach (var renderer in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (renderer.enabled)
                {
                    result.ActiveMeshRenderers++;
                }
            }

            var frameMilliseconds = new List<double>(4096);
            var drawCalls = new List<long>(4096);
            var batches = new List<long>(4096);
            var triangles = new List<long>(4096);
            using (var drawRecorder = StartCounter("Draw Calls Count"))
            using (var batchRecorder = StartCounter("Batches Count", "Total Batches Count"))
            using (var triangleRecorder = StartCounter("Triangles Count"))
            {
                // LastValue is the most recently completed frame's render counter.
                yield return null;
                double started = Time.realtimeSinceStartupAsDouble;
                double previous = started;
                do
                {
                    yield return null;
                    if (!game || game.State != SkySessionState.Ready)
                    {
                        result.Failure = "The game left Ready during sampling.";
                        break;
                    }

                    double now = Time.realtimeSinceStartupAsDouble;
                    double milliseconds = (now - previous) * 1000d;
                    previous = now;
                    result.ElapsedSeconds = now - started;
                    if (milliseconds > 0d)
                    {
                        frameMilliseconds.Add(milliseconds);
                        if (milliseconds > 33d)
                        {
                            result.FramesOver33Milliseconds++;
                        }
                        AddCounter(drawRecorder, drawCalls);
                        AddCounter(batchRecorder, batches);
                        AddCounter(triangleRecorder, triangles);
                    }
                } while (result.ElapsedSeconds < SampleSeconds);
            }

            result.Frames = frameMilliseconds.Count;
            if (result.Failure.Length == 0)
            {
                result.Passed = result.Frames > 0;
                if (!result.Passed)
                {
                    result.Failure = "The benchmark did not collect any frame timings.";
                }
            }

            frameMilliseconds.Sort();
            drawCalls.Sort();
            batches.Sort();
            triangles.Sort();
            result.MedianFrameMilliseconds = Percentile(frameMilliseconds, .5d, -1d);
            result.P95FrameMilliseconds = Percentile(frameMilliseconds, .95d, -1d);
            result.DrawCallsMedian = Percentile(drawCalls, .5d, -1L);
            result.BatchesMedian = Percentile(batches, .5d, -1L);
            result.TrianglesMedian = Percentile(triangles, .5d, -1L);
            if (result.Passed)
            {
                yield return new WaitForEndOfFrame();
                CaptureScreenshot(result);
            }
            Finish(result);
        }

        static ProfilerRecorder? StartCounter(params string[] names)
        {
            foreach (var name in names)
            {
                try
                {
                    var recorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, name);
                    if (recorder.Valid)
                    {
                        return recorder;
                    }
                    recorder.Dispose();
                }
                catch (ArgumentException)
                {
                    // Some counters are unavailable in release players or on particular graphics APIs.
                }
            }
            return null;
        }

        static void AddCounter(ProfilerRecorder? recorder, List<long> samples)
        {
            if (recorder.HasValue)
            {
                long value = recorder.Value.LastValue;
                if (value > 0)
                {
                    samples.Add(value);
                }
            }
        }

        static T Percentile<T>(List<T> sorted, double fraction, T missing)
        {
            return sorted.Count == 0 ? missing : sorted[(int)Math.Ceiling(sorted.Count * fraction) - 1];
        }

        void CaptureScreenshot(Result result)
        {
            Texture2D texture = null;
            try
            {
                Directory.CreateDirectory(outputDirectory);
                texture = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0, false);
                texture.Apply(false);
                string fileName = $"{result.Game}-scenery-benchmark.png";
                File.WriteAllBytes(Path.Combine(outputDirectory, fileName), texture.EncodeToPNG());
                result.Screenshot = fileName;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Could not capture scenery benchmark screenshot: {exception.Message}");
            }
            finally
            {
                if (texture)
                {
                    Destroy(texture);
                }
            }
        }

        void Finish(Result result)
        {
            try
            {
                Directory.CreateDirectory(outputDirectory);
                string path = Path.Combine(outputDirectory, $"{result.Game}-scenery-benchmark.json");
                string temporaryPath = path + ".tmp";
                File.WriteAllText(temporaryPath, JsonUtility.ToJson(result));
                if (File.Exists(path))
                {
                    File.Replace(temporaryPath, path, null);
                }
                else
                {
                    File.Move(temporaryPath, path);
                }
                Debug.Log($"SKYSUITE_SCENERY_BENCHMARK {path}");
            }
            catch (Exception exception)
            {
                Debug.LogError($"Could not write scenery benchmark: {exception.Message}");
                Application.Quit(2);
                return;
            }
            Application.Quit(result.Passed ? 0 : 2);
        }
    }
}
