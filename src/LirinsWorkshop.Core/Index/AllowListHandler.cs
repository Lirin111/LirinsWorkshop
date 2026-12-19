using System.Net;

namespace LirinsWorkshop.Core.Index;

/// <summary>
/// Lets requests through only over HTTPS to GitHub and Thunderstore hosts, and follows redirects only to such hosts.
/// The inner handler must not follow redirects itself.
/// </summary>
public sealed class AllowListHandler : DelegatingHandler
{
    private static readonly string[] Hosts =
    [
        "api.github.com", "github.com", "raw.githubusercontent.com", "objects.githubusercontent.com",
        "release-assets.githubusercontent.com", "codeload.github.com", "thunderstore.io",
    ];

    public AllowListHandler(HttpMessageHandler inner) : base(inner) { }

    public static bool IsAllowed(Uri u) =>
        u.Scheme == Uri.UriSchemeHttps && (Hosts.Contains(u.Host.ToLowerInvariant()) || u.Host.EndsWith(".thunderstore.io", StringComparison.OrdinalIgnoreCase));

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        for (int hop = 0; hop < 5; hop++)
        {
            if (request.RequestUri is null || !IsAllowed(request.RequestUri))
                throw new HttpRequestException("Address not allowed: " + request.RequestUri);
            var resp = await base.SendAsync(request, ct).ConfigureAwait(false);
            if ((int)resp.StatusCode is >= 300 and < 400 && resp.StatusCode != HttpStatusCode.NotModified && resp.Headers.Location is { } loc)
            {
                var next = loc.IsAbsoluteUri ? loc : new Uri(request.RequestUri, loc);
                resp.Dispose();
                var copy = new HttpRequestMessage(request.Method, next);
                foreach (var h in request.Headers) copy.Headers.TryAddWithoutValidation(h.Key, h.Value);
                request = copy;
                continue;
            }
            return resp;
        }
        throw new HttpRequestException("Too many redirects");
    }

    public static HttpClient CreateClient(HttpMessageHandler? inner = null)
    {
        var baseHandler = inner ?? new SocketsHttpHandler { AllowAutoRedirect = false, AutomaticDecompression = DecompressionMethods.All, ConnectTimeout = TimeSpan.FromSeconds(10) };
        var c = new HttpClient(new AllowListHandler(baseHandler)) { Timeout = TimeSpan.FromSeconds(60) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("LirinsWorkshop/" + Install.AppInfo.Version);
        return c;
    }
}
