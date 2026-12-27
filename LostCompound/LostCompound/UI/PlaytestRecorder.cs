using System.Diagnostics;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace LostCompound.UI;

/// <summary>Optional, local playtest recording. Independent of terminal adapter mode.</summary>
internal static class PlaytestRecorder
{
    private static readonly object Gate = new();
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };
    private static volatile StreamWriter _writer;
    internal static bool Enabled => _writer != null;

    internal static void Initialize()
    {
        string path = System.Environment.GetEnvironmentVariable("LOSTCOMPOUND_PLAYTEST_LOG");
        if (string.IsNullOrWhiteSpace(path)) return;

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        _writer = new StreamWriter(path, append: true, new UTF8Encoding(false)) { AutoFlush = true };
        Record("SESSION_START", new { utc = DateTimeOffset.UtcNow, version = 2 });
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Finish();
    }

    internal static void Record(string category, object data)
    {
        if (!Enabled) return;
        lock (Gate)
        {
            if (_writer == null) return;
            try
            {
                _writer.WriteLine(JsonSerializer.Serialize(new
                {
                    ms = Clock.ElapsedMilliseconds,
                    type = category,
                    data
                }, JsonOptions));
            }
            catch (IOException ex)
            {
                // A recording failure must not interrupt gameplay.
                Console.Error.WriteLine($"Playtest recording failed: {ex.Message}");
                try { _writer.Dispose(); } catch (IOException) { }
                _writer = null;
            }
        }
    }

    private static void Finish()
    {
        lock (Gate)
        {
            if (_writer == null) return;
            Record("SESSION_END", new { utc = DateTimeOffset.UtcNow });
            try { _writer?.Dispose(); } catch (IOException) { }
            _writer = null;
        }
    }
}
