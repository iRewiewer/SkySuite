using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Cloudreach;
using Newtonsoft.Json;

namespace SkySuite
{
    /// <summary>Writes one ordered, readable JSON record per line off the game thread.</summary>
    sealed class SkyRoundJournal
    {
        const int QueueCapacity = 1024;
        public const string FileName = "round.jsonl";
        readonly BlockingCollection<Entry> pending = new BlockingCollection<Entry>(QueueCapacity);
        readonly Task<Result> writer;
        readonly string sessionId;
        Entry footer;
        long sequence;
        int droppedRecords;
        bool completed;
        volatile bool failed;

        public SkyRoundJournal(string folder, string sessionId)
        {
            this.sessionId = sessionId;
            writer = Task.Factory.StartNew(() => WriteFile(folder), CancellationToken.None,
                TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }

        public void Write(string kind, double activeSeconds, double wallSeconds, float worldSeconds, object data)
        {
            var entry = NewEntry(kind, activeSeconds, wallSeconds, worldSeconds, data);
            if (failed || completed || !pending.TryAdd(entry))
            {
                Interlocked.Increment(ref droppedRecords);
            }
        }

        public Task<Result> Complete(double activeSeconds, double wallSeconds, float worldSeconds, object summary = null)
        {
            if (!completed)
            {
                completed = true;
                if (summary != null)
                {
                    footer = NewEntry("round_end", activeSeconds, wallSeconds, worldSeconds, summary);
                }
                pending.CompleteAdding();
            }
            return writer;
        }

        Entry NewEntry(string kind, double activeSeconds, double wallSeconds, float worldSeconds, object data)
        {
            return new Entry
            {
                JournalVersion = 1,
                SessionId = sessionId,
                Sequence = ++sequence,
                Kind = kind,
                ActiveSeconds = activeSeconds,
                WallSeconds = wallSeconds,
                WorldSeconds = worldSeconds,
                Data = data
            };
        }

        Result WriteFile(string folder)
        {
            long written = 0;
            string error = null;
            bool ended = false;
            try
            {
                Directory.CreateDirectory(folder);
                using (var stream = new FileStream(Path.Combine(folder, FileName), FileMode.CreateNew,
                    FileAccess.Write, FileShare.Read))
                using (var output = new StreamWriter(stream, new UTF8Encoding(false)))
                {
                    var settings = CloudreachSerialization.Settings;
                    settings.Formatting = Formatting.None;
                    var flushTime = Stopwatch.StartNew();
                    while (!pending.IsCompleted)
                    {
                        if (pending.TryTake(out var entry, 250))
                        {
                            output.WriteLine(JsonConvert.SerializeObject(entry, settings));
                            written++;
                        }
                        if (flushTime.ElapsedMilliseconds >= 1000)
                        {
                            output.Flush();
                            flushTime.Restart();
                        }
                    }
                    if (footer != null)
                    {
                        footer.Data = new { Summary = footer.Data, DroppedRecords = Volatile.Read(ref droppedRecords) };
                        output.WriteLine(JsonConvert.SerializeObject(footer, settings));
                        written++;
                    }
                    output.Flush();
                }
                ended = footer != null;
            }
            catch (Exception exception)
            {
                failed = true;
                error = exception.GetType().Name;
            }
            return new Result { EndRecordWritten = ended, WrittenRecords = written, Error = error };
        }

        public int DroppedRecords => Volatile.Read(ref droppedRecords);

        sealed class Entry
        {
            public int JournalVersion { get; set; }
            public string SessionId { get; set; }
            public long Sequence { get; set; }
            public string Kind { get; set; }
            public double ActiveSeconds { get; set; }
            public double WallSeconds { get; set; }
            public float WorldSeconds { get; set; }
            public object Data { get; set; }
        }

        public sealed class Result
        {
            public bool EndRecordWritten { get; set; }
            public long WrittenRecords { get; set; }
            public string Error { get; set; }
        }
    }
}
