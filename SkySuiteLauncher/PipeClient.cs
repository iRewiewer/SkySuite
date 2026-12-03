using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace SkySuiteLauncher;

internal sealed class PipeClient : IDisposable
{
    readonly string name;
    readonly SemaphoreSlim requests = new(1, 1);
    readonly CancellationToken lifetime;
    public PipeClient(string name, CancellationToken lifetime) { this.name = name; this.lifetime = lifetime; }

    public async Task<GameState> SendAsync(string command, GameSettings? settings = null, string game = "",
        string? participantCode = null, bool duringRound = false, bool? masterControlEnabled = null)
    {
        if (participantCode != null && (command != "configure" || duringRound || !ParticipantCodes.IsValid(participantCode)))
        {
            throw new ArgumentException("Participant code requires a valid between-round configure request.", nameof(participantCode));
        }
        if ((command == "masterControl") != masterControlEnabled.HasValue)
        {
            throw new ArgumentException("Master control requires an explicit enabled value.", nameof(masterControlEnabled));
        }
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
        timeout.CancelAfter(TimeSpan.FromSeconds(3));
        var token = timeout.Token;
        bool acquired = false;
        try
        {
            await requests.WaitAsync(token);
            acquired = true;
            using var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);
            await pipe.ConnectAsync(token);
            using var writer = new StreamWriter(pipe, new UTF8Encoding(false), 4096, true) { AutoFlush = true };
            using var reader = new StreamReader(pipe, new UTF8Encoding(false), false, 4096, true);
            var request = settings?.Fields(game, duringRound) ?? new Dictionary<string, object>();
            request["command"] = command;
            if (participantCode != null)
            {
                request["participantCode"] = participantCode;
            }
            if (masterControlEnabled.HasValue)
            {
                request["enabled"] = masterControlEnabled.Value;
            }
            await writer.WriteLineAsync(JsonSerializer.Serialize(request, WireJson.Options).AsMemory(), token);
            string? response = await reader.ReadLineAsync(token);
            if (string.IsNullOrEmpty(response)) throw new IOException("The game closed the control connection without a response.");
            return JsonSerializer.Deserialize<GameState>(response, WireJson.Options) ?? throw new IOException("The game returned an empty state.");
        }
        catch (OperationCanceledException) when (!lifetime.IsCancellationRequested)
        {
            throw new TimeoutException("The game did not respond within 3 seconds.");
        }
        finally { if (acquired) requests.Release(); }
    }

    // In-flight requests own the semaphore until they observe lifetime cancellation.
    public void Dispose() { }
}
