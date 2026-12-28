using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace LostCompound.Tools.Launch;

internal static class GitHubUpdate
{
    private const string Repo = "https://github.com/buffmort/LostCompound";
    private const long Limit = 256L * 1024 * 1024;
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromMinutes(5) };
    private static Release _available;
    internal static Version Current => typeof(GitHubUpdate).Assembly.GetName().Version;
    internal static bool Enabled
    {
        get
        {
#if WIN_RELEASE_UPDATE
            return OperatingSystem.IsWindows() && !Console.IsInputRedirected && !Console.IsOutputRedirected
                && !UI.TerminalPlay.Enabled && Environment.GetEnvironmentVariable("LOSTCOMPOUND_NO_UPDATE") != "1"
                && string.Equals(Path.GetFileName(Environment.ProcessPath), "LostCompound.exe", StringComparison.OrdinalIgnoreCase);
#else
            return false;
#endif
        }
    }

    internal record Release(string Tag, Version Version, string File, long Size, byte[] Digest);

    internal static Release SelectRelease(JsonElement releases, Version current)
    {
        Release best = null;
        foreach (var entry in releases.EnumerateArray())
        {
            if (entry.GetProperty("draft").GetBoolean()) continue;
            string tag = entry.GetProperty("tag_name").GetString();
            if (tag is not ['v', ..] || !Version.TryParse(tag[1..], out var v) || tag != "v" + v) continue;
            v = new Version(v.Major, v.Minor, Math.Max(v.Build, 0), Math.Max(v.Revision, 0));
            if (v <= current || (best != null && v <= best.Version)) continue;
            string name = $"LostCompound-{tag}-win-x64.zip";
            foreach (var asset in entry.GetProperty("assets").EnumerateArray())
            {
                if (asset.GetProperty("name").GetString() != name) continue;
                long size = asset.GetProperty("size").GetInt64();
                if (size is <= 0 or > Limit || !asset.TryGetProperty("digest", out var value)) continue;
                string digest = value.GetString();
                if (digest?.Length != 71 || !digest.StartsWith("sha256:", StringComparison.Ordinal)
                    || !digest[7..].All(Uri.IsHexDigit)) continue;
                best = new(tag, v, name, size, Convert.FromHexString(digest[7..]));
            }
        }
        return best;
    }

    internal static async Task<Release> CheckAsync(bool manual = false)
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(manual ? 15 : 4));
            using var request = new HttpRequestMessage(HttpMethod.Get,
                "https://api.github.com/repos/buffmort/LostCompound/releases?per_page=20");
            request.Headers.UserAgent.ParseAdd($"LostCompound/{Current}");
            using var response = await Client.SendAsync(request, timeout.Token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            using var data = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(timeout.Token).ConfigureAwait(false));
            var release = SelectRelease(data.RootElement, Current);
            if (manual && release == null) Console.WriteLine("没有可安装的新版本。");
            return _available = release;
        }
        catch (Exception ex)
        {
            if (manual)
            {
                Console.WriteLine($"无法检查更新：{ex.Message}");
                Console.WriteLine($"可手动下载：{Repo}/releases");
            }
            return null;
        }
    }

    internal static bool ConfirmAndInstall()
    {
        var release = _available ?? CheckAsync(true).GetAwaiter().GetResult();
        if (release == null) return false;
        Console.WriteLine($"从 GitHub 下载 {release.Tag}（{release.Size / 1048576.0:F1} MB），替换游戏并退出？");
        Console.WriteLine("新版可能不兼容旧存档。输入 y 确认，其他输入取消。");
        if (!string.Equals(Console.ReadLine()?.Trim(), "y", StringComparison.OrdinalIgnoreCase)) return false;
        string exe = Environment.ProcessPath;
        string temp = exe + "." + Guid.NewGuid().ToString("N");
        try
        {
            Console.WriteLine("正在下载并校验更新……");
            using (var zip = new FileStream(temp + ".zip", FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
                using var response = Client.GetAsync($"{Repo}/releases/download/{release.Tag}/{release.File}",
                    HttpCompletionOption.ResponseHeadersRead, timeout.Token).GetAwaiter().GetResult();
                response.EnsureSuccessStatusCode();
                using var input = response.Content.ReadAsStream(timeout.Token);
                byte[] buffer = new byte[81920];
                int read;
                while ((read = input.ReadAsync(buffer.AsMemory(), timeout.Token).AsTask().GetAwaiter().GetResult()) > 0)
                {
                    if (zip.Length + read > release.Size) throw new InvalidDataException("下载超出预期大小。");
                    zip.Write(buffer, 0, read);
                }
                Extract(zip, release, temp);
            }
            Replace(exe, temp);
            Console.WriteLine("更新完成。请重新打开 LostCompound.exe，旧版保留为 LostCompound.exe.bak。");
            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"更新失败：{ex.Message}");
            return false;
        }
        finally
        {
            foreach (string path in new[] { temp, temp + ".zip" })
                try { File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    internal static void Extract(Stream zip, Release release, string destination)
    {
        zip.Position = 0;
        if (zip.Length != release.Size || !SHA256.HashData(zip).SequenceEqual(release.Digest))
            throw new InvalidDataException("更新包校验失败。");
        zip.Position = 0;
        using var archive = new ZipArchive(zip, ZipArchiveMode.Read, leaveOpen: true);
        var file = archive.Entries.Single(e => e.FullName == "LostCompound.exe");
        if (file.Length is <= 0 or > Limit) throw new InvalidDataException("程序大小异常。");
        using (var source = file.Open())
        using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            source.CopyTo(output);
        var info = FileVersionInfo.GetVersionInfo(destination);
        if (new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart, info.FilePrivatePart) != release.Version)
            throw new InvalidDataException("程序版本与发布标签不符。");
    }

    internal static void Replace(string exe, string staged)
    {
        string backup = exe + ".bak";
        File.Move(exe, backup, overwrite: true);
        try { File.Move(staged, exe); }
        catch
        {
            File.Move(backup, exe);
            throw;
        }
    }
}
