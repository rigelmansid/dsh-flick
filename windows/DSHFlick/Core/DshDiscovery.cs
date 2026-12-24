using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace DSHFlick
{
    public sealed class MintedCookie
    {
        public string Name;
        public string Value;
        public long ExpiresAtMs;
    }

    /// <summary>
    /// Finds the DSH desktop app's loopback web server and signs a browser-session
    /// cookie for it.
    ///
    /// DSH ≥ 0.2.2-rc.3 persists the browser-session HMAC secret in
    /// <c>$DSH_HOME/.credentials.yaml</c> (normally <c>%USERPROFILE%\.dsh</c>).
    /// The cookie is a v1 envelope bound to <c>127.0.0.1:&lt;port&gt;</c>:
    ///
    ///   dsh-auth-&lt;base64url(sha256(authority))&gt;
    ///     = v1.&lt;base64url(json payload)&gt;.&lt;base64url(hmac-sha256(body))&gt;
    ///
    /// Candidate loopback listener ports come from the advertised URL (when the
    /// host supplied one) and from GetActiveTcpListeners. An unauthenticated GET /
    /// identifies DSH by its 401 challenge or authenticated boot marker; a second
    /// GET with the minted cookie must return the boot document.
    ///
    /// All of this happens inside this process. The secret and cookie are never
    /// logged and are only sent over loopback to DSH.
    /// </summary>
    public sealed class DshDiscovery
    {
        private const string Host = "127.0.0.1";
        private const string CookiePrefix = "dsh-auth-";
        private const string BootMarker = "__DSH_BOOT__";
        private const string AuthRequiredMarker = "dsh web authentication required";
        private const string AuthPageMarker = "dsh-device-pairing";
        private const int MinimumPort = 1024;
        private const int MaximumPort = 65535;
        private static readonly TimeSpan[] LifetimeLadder =
        {
            TimeSpan.FromDays(29),
            TimeSpan.FromDays(1),
            TimeSpan.FromHours(1),
        };

        private static readonly HttpClient Http = CreateHttpClient();

        private static HttpClient CreateHttpClient()
        {
            var handler = new HttpClientHandler
            {
                UseProxy = false,
                AllowAutoRedirect = false,
                UseCookies = false,
            };
            var client = new HttpClient(handler);
            client.Timeout = Timeout.InfiniteTimeSpan;
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "DSHFlick/0.3 (Windows; loopback discovery)");
            return client;
        }

        public async Task<DshConnection> DiscoverAsync(CancellationToken cancellationToken = default(CancellationToken))
        {
            var secret = ReadBrowserSessionSecret();
            if (secret == null) throw new DiscoveryException("no-auth-cookie");

            var ports = CandidatePorts();
            if (ports.Count == 0) throw new DiscoveryException("web-server-not-found");

            var dshPorts = await FindDshPortsAsync(ports, cancellationToken).ConfigureAwait(false);
            if (dshPorts.Count == 0) throw new DiscoveryException("web-server-not-found");

            var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var sawRejected = false;
            var sawTimeout = false;
            foreach (var port in dshPorts)
            {
                var authority = Host + ":" + port;
                foreach (var lifetime in LifetimeLadder)
                {
                    var minted = MintCookie(secret, authority, now, (long)lifetime.TotalMilliseconds);
                    ProbeOutcome outcome;
                    try
                    {
                        outcome = await ProbeAuthenticatedAsync(port, minted, 3000, cancellationToken).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    if (outcome == ProbeOutcome.Success)
                    {
                        return new DshConnection
                        {
                            Port = port,
                            CookieName = minted.Name,
                            CookieValue = minted.Value,
                            CookieExpiresAtUtc = DateTimeOffset.FromUnixTimeMilliseconds(minted.ExpiresAtMs).UtcDateTime,
                            DiscoveredAtUtc = DateTime.UtcNow,
                        };
                    }
                    if (outcome == ProbeOutcome.AuthRejected) sawRejected = true;
                    if (outcome == ProbeOutcome.TimedOut) sawTimeout = true;
                }
            }

            if (sawRejected) throw new DiscoveryException("no-auth-cookie");
            if (sawTimeout) throw new DiscoveryException("timed-out");
            throw new DiscoveryException("web-server-not-found");
        }

        private enum ProbeOutcome
        {
            Success,
            AuthRejected,
            Unreachable,
            NotDsh,
            TimedOut,
        }

        private sealed class ProbeResponse
        {
            public int Status;
            public string Body;
            public bool TimedOut;
        }

        // ─── Candidate ports ─────────────────────────────────────────────

        private static List<int> CandidatePorts()
        {
            var result = new List<int>();
            var seen = new HashSet<int>();

            foreach (var hint in AdvertisedPorts())
            {
                if (hint >= 1 && hint <= MaximumPort && seen.Add(hint)) result.Add(hint);
            }

            try
            {
                var listeners = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners();
                foreach (var listener in listeners)
                {
                    var port = listener.Port;
                    if (port < MinimumPort || port > MaximumPort) continue;
                    if (seen.Add(port)) result.Add(port);
                }
            }
            catch
            {
                // GetActiveTcpListeners is unavailable on very old .NET Framework
                // builds; an advertised URL can still identify the port.
            }
            return result;
        }

        private static IEnumerable<int> AdvertisedPorts()
        {
            foreach (var key in new[] { "DSH_FLICK_WEB_URL", "DSH_WEB_URL" })
            {
                var raw = Environment.GetEnvironmentVariable(key);
                if (string.IsNullOrWhiteSpace(raw)) continue;
                raw = raw.Trim();
                Uri uri;
                if (!Uri.TryCreate(raw, UriKind.Absolute, out uri) ||
                    uri.Scheme == Uri.UriSchemeFile)
                {
                    Uri.TryCreate("http://" + raw, UriKind.Absolute, out uri);
                }
                if (uri == null || uri.Port <= 0 || uri.Port > MaximumPort) continue;
                var host = uri.Host.Trim('[', ']').ToLowerInvariant();
                if (host != "127.0.0.1" && host != "localhost" && host != "::1") continue;
                yield return uri.Port;
            }
        }

        private async Task<List<int>> FindDshPortsAsync(List<int> ports, CancellationToken cancellationToken)
        {
            var found = new List<int>();
            var gate = new SemaphoreSlim(16);
            var tasks = new List<Task>();
            foreach (var port in ports)
            {
                var captured = port;
                tasks.Add(Task.Run(async () =>
                {
                    await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
                    try
                    {
                        var response = await ProbeAsync(captured, null, 750, cancellationToken).ConfigureAwait(false);
                        if (response != null && response.Status == 401 && LooksLikeAuthChallenge(response.Body))
                        {
                            lock (found) found.Add(captured);
                        }
                        else if (response != null && response.Status == 200 && response.Body != null && response.Body.IndexOf(BootMarker, StringComparison.Ordinal) >= 0)
                        {
                            lock (found) found.Add(captured);
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch
                    {
                        // A non-HTTP local listener is simply not a DSH server.
                    }
                    finally
                    {
                        gate.Release();
                    }
                }, cancellationToken));
            }
            try
            {
                await Task.WhenAll(tasks).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                // Individual probe failures are expected for unrelated listeners.
            }
            var rank = new Dictionary<int, int>();
            for (var i = 0; i < ports.Count; i++) rank[ports[i]] = i;
            found.Sort((a, b) => rank[a].CompareTo(rank[b]));
            return found;
        }

        private async Task<ProbeOutcome> ProbeAuthenticatedAsync(int port, MintedCookie cookie, int timeoutMs, CancellationToken ct)
        {
            var cookieHeader = cookie.Name + "=" + cookie.Value;
            ProbeResponse response;
            try
            {
                response = await ProbeAsync(port, cookieHeader, timeoutMs, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            if (response == null) return ProbeOutcome.Unreachable;
            if (response.TimedOut) return ProbeOutcome.TimedOut;
            if (response.Status == 200)
            {
                return response.Body != null && response.Body.IndexOf(BootMarker, StringComparison.Ordinal) >= 0
                    ? ProbeOutcome.Success
                    : ProbeOutcome.NotDsh;
            }
            if (response.Status == 401 || response.Status == 403)
            {
                if (LooksLikeAuthChallenge(response.Body) ||
                    (response.Body != null && response.Body.IndexOf("dsh web", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    return ProbeOutcome.AuthRejected;
                }
                return ProbeOutcome.NotDsh;
            }
            return ProbeOutcome.NotDsh;
        }

        private static bool LooksLikeAuthChallenge(string body)
        {
            if (body == null) return false;
            return body.IndexOf(AuthRequiredMarker, StringComparison.Ordinal) >= 0 ||
                   body.IndexOf(AuthPageMarker, StringComparison.Ordinal) >= 0;
        }

        private static async Task<ProbeResponse> ProbeAsync(int port, string cookieHeader, int timeoutMs, CancellationToken ct)
        {
            using (var cts = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                cts.CancelAfter(timeoutMs);
                try
                {
                    using (var request = new HttpRequestMessage(HttpMethod.Get, "http://" + Host + ":" + port + "/"))
                    {
                        request.Headers.TryAddWithoutValidation("Cache-Control", "no-store");
                        if (cookieHeader != null)
                        {
                            request.Headers.TryAddWithoutValidation("Cookie", cookieHeader);
                        }
                        using (var response = await Http.SendAsync(request, HttpCompletionOption.ResponseContentRead, cts.Token).ConfigureAwait(false))
                        {
                            var body = response.Content == null
                                ? ""
                                : await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                            if (body.Length > 1024 * 1024) body = body.Substring(0, 1024 * 1024);
                            return new ProbeResponse { Status = (int)response.StatusCode, Body = body };
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    if (ct.IsCancellationRequested) throw;
                    return new ProbeResponse { TimedOut = true };
                }
                catch
                {
                    return null;
                }
            }
        }

        // ─── Cookie signing ──────────────────────────────────────────────

        public static MintedCookie MintCookie(byte[] secret, string authority, long issuedAtMs, long lifetimeMs)
        {
            if (secret == null || secret.Length != 32) throw new ArgumentException("invalid browser-session secret", "secret");
            if (string.IsNullOrEmpty(authority)) throw new ArgumentException("authority is required", "authority");

            var expiresAt = issuedAtMs + lifetimeMs;
            var json = "{\"authority\":" + MiniJson.Stringify(authority)
                + ",\"expiresAt\":" + expiresAt.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + ",\"issuedAt\":" + issuedAtMs.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + ",\"version\":1}";
            var body = Base64Url(Encoding.UTF8.GetBytes(json));
            byte[] signature;
            using (var hmac = new HMACSHA256(secret))
            {
                signature = hmac.ComputeHash(Encoding.ASCII.GetBytes(body));
            }
            var hash = SHA256.Create().ComputeHash(Encoding.UTF8.GetBytes(authority));
            return new MintedCookie
            {
                Name = CookiePrefix + Base64Url(hash),
                Value = "v1." + body + "." + Base64Url(signature),
                ExpiresAtMs = expiresAt,
            };
        }

        public static string Base64Url(byte[] data)
        {
            return Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        public static byte[] DecodeBase64Url(string value)
        {
            if (value == null) return null;
            var base64 = value.Replace('-', '+').Replace('_', '/');
            var remainder = base64.Length % 4;
            if (remainder > 0) base64 += new string('=', 4 - remainder);
            try
            {
                return Convert.FromBase64String(base64);
            }
            catch (FormatException)
            {
                return null;
            }
        }

        // ─── Credentials (read-only) ─────────────────────────────────────

        public static byte[] ReadBrowserSessionSecret()
        {
            try
            {
                var path = ResolveCredentialsFile();
                if (path == null) return null;
                string text;
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(stream, Encoding.UTF8, true))
                {
                    text = reader.ReadToEnd();
                }
                var encoded = ExtractBrowserSessionSecret(text);
                if (encoded == null) return null;
                var secret = DecodeBase64Url(encoded);
                return secret != null && secret.Length == 32 ? secret : null;
            }
            catch
            {
                return null;
            }
        }

        private static string ResolveCredentialsFile()
        {
            var candidates = new List<string>();
            var rawHome = Environment.GetEnvironmentVariable("DSH_HOME");
            if (!string.IsNullOrWhiteSpace(rawHome))
            {
                var home = ExpandHome(rawHome.Trim());
                candidates.Add(Path.Combine(home, ".credentials.yaml"));
                candidates.Add(Path.Combine(home, "dsh", ".credentials.yaml"));
            }
            var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(profile))
            {
                candidates.Add(Path.Combine(profile, ".dsh", ".credentials.yaml"));
            }
            foreach (var candidate in candidates)
            {
                if (File.Exists(candidate)) return candidate;
            }
            return null;
        }

        private static string ExpandHome(string path)
        {
            if (path == "~" || path.StartsWith("~/", StringComparison.Ordinal) || path.StartsWith("~\\", StringComparison.Ordinal))
            {
                var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (!string.IsNullOrEmpty(profile))
                {
                    return path.Length == 1 ? profile : Path.Combine(profile, path.Substring(2));
                }
            }
            return path;
        }

        /// <summary>
        /// Extracts records["client-connection/browser-session"].payload.secret
        /// from the small YAML document without taking a YAML dependency.
        /// This mirrors the macOS Swift implementation, including quote and
        /// trailing-comment handling.
        /// </summary>
        public static string ExtractBrowserSessionSecret(string text)
        {
            if (text == null) return null;
            text = text.Replace("\r\n", "\n").Replace('\r', '\n');
            int? recordIndent = null;
            foreach (var line in text.Split('\n'))
            {
                var trimmed = line.Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith("#", StringComparison.Ordinal)) continue;
                var indent = 0;
                while (indent < line.Length && (line[indent] == ' ' || line[indent] == '\t')) indent++;

                if (recordIndent.HasValue)
                {
                    if (indent > recordIndent.Value)
                    {
                        if (!trimmed.StartsWith("secret:", StringComparison.Ordinal)) continue;
                        var value = trimmed.Substring("secret:".Length).Trim();
                        var comment = value.IndexOf('#');
                        if (comment >= 0) value = value.Substring(0, comment).Trim();
                        value = value.Trim('"', '\'');
                        return value.Length == 0 ? null : value;
                    }
                    recordIndent = null;
                }

                if (trimmed.StartsWith("client-connection/browser-session:", StringComparison.Ordinal))
                {
                    recordIndent = indent;
                }
            }
            return null;
        }
    }
}
