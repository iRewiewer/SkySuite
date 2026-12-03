using System;
using System.Collections;
using System.Collections.Concurrent;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace SkySuite
{
    /// <summary>Local launcher transport. Gameplay commands run only on Unity's main thread.</summary>
    [DefaultExecutionOrder(200)]
    public sealed class SkyLauncherConnection : MonoBehaviour
    {
        sealed class Request
        {
            public string Json;
            public readonly DateTime Deadline = DateTime.UtcNow.AddSeconds(2);
            public int State;
            public readonly TaskCompletionSource<string> Response = new TaskCompletionSource<string>();
        }

        readonly ConcurrentQueue<Request> requests = new ConcurrentQueue<Request>();
        readonly object streamLock = new object();
        volatile bool stopping;
        NamedPipeServerStream activeStream;
        SkyOperatorBridge bridge;
        string gameName;
        Thread worker;
        static SkyLauncherConnection instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ClearInstance() => instance = null;

        public static bool TryRunOnConnection(IEnumerator routine)
        {
            if (!instance)
            {
                return false;
            }
            instance.StartCoroutine(routine);
            return true;
        }

        public static string Argument(string name)
        {
            var arguments = Environment.GetCommandLineArgs();
            for (int i = 1; i < arguments.Length - 1; i++)
                if (arguments[i] == name) return arguments[i + 1];
            return null;
        }

        public static void Bind(SkyOperatorBridge controller)
        {
            string pipe = Argument("--skysuite-pipe");
            if (string.IsNullOrWhiteSpace(pipe)) return;
            if (!pipe.StartsWith("SkySuite-", StringComparison.Ordinal) || pipe.Length > 100 ||
                pipe.IndexOfAny(new[] { '/', '\\', ':' }) >= 0)
            {
                Debug.LogError("Invalid launcher pipe name.");
                return;
            }
            if (!instance)
            {
                var host = new GameObject("SkySuite launcher connection");
                instance = host.AddComponent<SkyLauncherConnection>();
                DontDestroyOnLoad(host);
                instance.ListenInBackground(pipe);
            }
            instance.bridge = controller;
            instance.gameName = controller.Game.GameTitle;
        }

        void ListenInBackground(string pipe)
        {
            Application.runInBackground = true;
            worker = new Thread(() => Listen(pipe)) { IsBackground = true, Name = "SkySuite launcher" };
            worker.Start();
        }

        void Listen(string pipe)
        {
            while (!stopping)
            {
                try
                {
                    using (var stream = new NamedPipeServerStream(pipe, PipeDirection.InOut, 1,
                        PipeTransmissionMode.Byte, PipeOptions.None))
                    {
                        lock (streamLock)
                        {
                            if (stopping) return;
                            activeStream = stream;
                        }
                        stream.WaitForConnection();
                        using (var reader = new StreamReader(stream, new UTF8Encoding(false), false, 4096, true))
                        using (var writer = new StreamWriter(stream, new UTF8Encoding(false), 4096, true) { AutoFlush = true })
                        {
                            string json = reader.ReadLine();
                            if (string.IsNullOrWhiteSpace(json) || json.Length > 32768) continue;
                            var request = new Request { Json = json };
                            requests.Enqueue(request);
                            if (!request.Response.Task.Wait(2500) || stopping)
                            {
                                Interlocked.CompareExchange(ref request.State, 2, 0);
                                continue;
                            }
                            writer.WriteLine(request.Response.Task.Result);
                        }
                    }
                }
                catch (IOException) { if (!stopping) Thread.Sleep(20); }
                catch (ObjectDisposedException) { if (stopping) return; }
                catch (Exception exception)
                {
                    if (!stopping) Debug.LogWarning("Launcher connection: " + exception.Message);
                    return;
                }
                finally { lock (streamLock) activeStream = null; }
            }
        }

        void Update()
        {
            while (requests.TryDequeue(out var request))
            {
                if (DateTime.UtcNow > request.Deadline || Interlocked.CompareExchange(ref request.State, 1, 0) != 0)
                {
                    request.Response.TrySetResult("{\"ok\":false,\"error\":\"Command expired before it could run.\"}");
                    continue;
                }
                request.Response.TrySetResult(bridge ? bridge.ApplyCommand(request.Json) : UnboundResponse(request.Json));
            }
        }

        string UnboundResponse(string json)
        {
            try
            {
                if ((string)JObject.Parse(json)["command"] == "state")
                {
                    return new JObject
                    {
                        ["ok"] = true,
                        ["game"] = gameName,
                        ["state"] = "Loading",
                        ["sceneResetting"] = true,
                        ["notice"] = "Resetting scene…"
                    }.ToString(Formatting.None);
                }
            }
            catch (JsonException)
            {
                // Reject malformed commands along with regular edits while the scene is unbound.
            }
            return "{\"ok\":false,\"error\":\"Wait for the scene to finish resetting.\"}";
        }

        void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
            stopping = true;
            lock (streamLock) activeStream?.Dispose();
            while (requests.TryDequeue(out var request))
                request.Response.TrySetResult("{\"ok\":false,\"error\":\"Game is closing.\"}");
        }
    }
}
