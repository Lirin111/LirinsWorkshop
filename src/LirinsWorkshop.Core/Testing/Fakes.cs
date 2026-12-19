using System.Net;
using LirinsWorkshop.Core.Install;
using LirinsWorkshop.Core.Util;

namespace LirinsWorkshop.Core.Testing;

/// <summary>
/// Serves https requests from files: https://host/path is read from root\host\path.
/// A missing file answers 404. Used by --test-mode and the tests; nothing goes to the network.
/// Extra behaviour (errors, redirects, rate limits) can be added with Override.
/// </summary>
public sealed class FakeWebHandler : HttpMessageHandler
{
    private readonly string _root;
    public Func<HttpRequestMessage, HttpResponseMessage?>? Override { get; set; }
    public List<string> Requests { get; } = [];
    public bool Offline { get; set; }

    public FakeWebHandler(string root) => _root = root;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var uri = request.RequestUri!;
        lock (Requests) Requests.Add(uri.ToString());
        if (Offline) throw new HttpRequestException("No internet (test)");
        var o = Override?.Invoke(request);
        if (o is not null) return Task.FromResult(o);
        var path = uri.AbsolutePath.TrimStart('/');
        // Query strings are part of the file name with ? replaced, so API pages can be stored too.
        if (!string.IsNullOrEmpty(uri.Query)) path += "__" + uri.Query.TrimStart('?').Replace('&', '_').Replace('=', '-');
        var rel = FileUtil.SafeRelative(uri.Host + "/" + Uri.UnescapeDataString(path));
        var file = rel is null ? null : Path.Combine(_root, rel);
        if (file is null || !File.Exists(file))
        {
            // Directory-style API paths may be stored as index.json.
            var idx = rel is null ? null : Path.Combine(_root, rel, "index.json");
            if (idx is null || !File.Exists(idx)) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound) { RequestMessage = request });
            file = idx;
        }
        var bytes = File.ReadAllBytes(file);
        long start = 0;
        var resp = new HttpResponseMessage(HttpStatusCode.OK) { RequestMessage = request };
        if (request.Headers.Range?.Ranges.FirstOrDefault() is { From: { } from } && from > 0 && from < bytes.Length)
        {
            start = from;
            resp.StatusCode = HttpStatusCode.PartialContent;
        }
        resp.Content = new ByteArrayContent(bytes, (int)start, bytes.Length - (int)start);
        resp.Headers.ETag = new System.Net.Http.Headers.EntityTagHeaderValue("\"" + FileUtil.Sha256Bytes(bytes)[..16] + "\"");
        if (request.Headers.IfNoneMatch.Any(t => t.Tag == resp.Headers.ETag.Tag))
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotModified) { RequestMessage = request });
        return Task.FromResult(resp);
    }
}

/// <summary>Simulates setup programs. The behaviour gets the program path and arguments and returns an exit code.</summary>
public sealed class FakeProcessRunner : IProcessRunner
{
    private readonly Func<string, string, int?> _behaviour;
    public List<(string file, string args)> Runs { get; } = [];

    public FakeProcessRunner(Func<string, string, int?> behaviour) => _behaviour = behaviour;

    public Task<int?> RunAsync(string file, string arguments, string workingDirectory, bool elevate, CancellationToken ct)
    {
        Runs.Add((file, arguments));
        return Task.FromResult(_behaviour(file, arguments));
    }

    /// <summary>
    /// Test-mode behaviour from setup-sim.json in the data folder:
    /// [ { "exe": "GibbousAccessSetup.exe", "exitCode": 0, "copyFrom": "setup-sim/gibbous", "gameDir": "{data}/games/Gibbous" } ].
    /// Files of copyFrom are copied into gameDir when the setup "runs".
    /// </summary>
    public static FakeProcessRunner FromDataFolder(string dataDir)
    {
        var file = Path.Combine(dataDir, "setup-sim.json");
        var sims = File.Exists(file) ? Json.Deserialize<List<SetupSim>>(File.ReadAllText(file)) ?? [] : [];
        return new FakeProcessRunner((exe, args) =>
        {
            var sim = sims.FirstOrDefault(s => string.Equals(s.Exe, Path.GetFileName(exe), StringComparison.OrdinalIgnoreCase));
            if (sim is null) return 0;
            if (sim.CopyFrom is not null && sim.GameDir is not null)
            {
                var from = Path.Combine(dataDir, sim.CopyFrom);
                var to = sim.GameDir.Replace("{data}", dataDir);
                foreach (var f in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
                {
                    var t = Path.Combine(to, Path.GetRelativePath(from, f));
                    Directory.CreateDirectory(Path.GetDirectoryName(t)!);
                    File.Copy(f, t, true);
                }
            }
            return sim.ExitCode;
        });
    }

    public sealed class SetupSim
    {
        public string Exe { get; set; } = "";
        public int ExitCode { get; set; }
        public string? CopyFrom { get; set; }
        public string? GameDir { get; set; }
    }
}
