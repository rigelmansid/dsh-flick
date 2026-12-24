using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace DSHFlick.Tests
{
    internal static class Program
    {
        private static int _failed;

        private static async Task<int> Main(string[] args)
        {
            // NativeText evaluates the locale once. Keep the assertions stable.
            Environment.SetEnvironmentVariable("DSH_FLICK_LANGUAGE", "en");
            if (args.Contains("--live")) return await RunLiveDiscoveryAsync();

            await Run("mini JSON parses and writes bridge payloads", TestMiniJson);
            await Run("credentials YAML secret extraction", TestSecretExtraction);
            await Run("cookie minting matches the DSH v1 envelope", TestCookieMinting);
            await Run("discovery finds authenticated DSH and bridge works", TestDiscoveryAndBridge);

            Console.WriteLine(_failed == 0 ? "All Windows core tests passed." : _failed + " test(s) failed.");
            return _failed == 0 ? 0 : 1;
        }

        /// <summary>
        /// Optional smoke test against a really running DSH desktop app (not part
        /// of the hermetic suite). Run with: dotnet run ... -- --live
        /// It prints the port, never the secret or cookie.
        /// </summary>
        private static async Task<int> RunLiveDiscoveryAsync()
        {
            try
            {
                using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20)))
                {
                    var connection = await new DshDiscovery().DiscoverAsync(timeout.Token);
                    Console.WriteLine("LIVE discovery OK - port " + connection.Port
                        + ", cookie expires " + connection.CookieExpiresAtUtc.ToString("u"));
                    try
                    {
                        var ping = await new BridgeClient(connection).PingAsync();
                        Console.WriteLine("LIVE bridge ping OK - version " + ping.Version
                            + ", clientReady " + ping.ClientReady + ", approvals " + ping.ApprovalCount);
                    }
                    catch (BridgeException error)
                    {
                        Console.WriteLine("LIVE bridge not active - " + error.Message + " (status " + error.StatusCode + ")");
                    }
                    return 0;
                }
            }
            catch (DiscoveryException error)
            {
                Console.WriteLine("LIVE discovery failed - " + error.Code);
                return 1;
            }
            catch (Exception error)
            {
                Console.WriteLine("LIVE discovery failed - " + error.Message);
                return 1;
            }
        }

        private static async Task Run(string name, Func<Task> test)
        {
            try
            {
                await test();
                Console.WriteLine("PASS  " + name);
            }
            catch (Exception error)
            {
                _failed++;
                Console.WriteLine("FAIL  " + name);
                Console.WriteLine("      " + error);
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception("assertion failed: " + message);
        }

        private static void Equal<T>(T expected, T actual, string where)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new Exception("assertion failed: " + where + " expected <" + expected + "> got <" + actual + ">");
            }
        }

        private static Task TestMiniJson()
        {
            var value = MiniJson.ParseObject("{\"a\":[1,2,{\"b\":\"x\\ny\"}],\"ok\":true,\"nothing\":null}");
            Assert(MiniJson.GetBool(value, "ok"), "boolean");
            Assert(MiniJson.GetNumber(value, "missing") == null, "missing number");
            var array = (List<object>)value["a"];
            Equal(3, array.Count, "array count");
            Equal(1d, (double)array[0], "number");
            var inner = (Dictionary<string, object>)array[2];
            Equal("x\ny", MiniJson.GetString(inner, "b"), "string escape");

            var text = MiniJson.Stringify(new Dictionary<string, object>
            {
                { "action", "new-session" },
                { "utf8", "你好" },
                { "quote", "a\"b\\c\n" },
            });
            var roundTrip = MiniJson.ParseObject(text);
            Equal("new-session", MiniJson.GetString(roundTrip, "action"), "round trip action");
            Equal("你好", MiniJson.GetString(roundTrip, "utf8"), "round trip utf8");
            Equal("a\"b\\c\n", MiniJson.GetString(roundTrip, "quote"), "round trip quote");
            return Task.CompletedTask;
        }

        private static Task TestSecretExtraction()
        {
            var secret = new byte[32];
            for (var i = 0; i < secret.Length; i++) secret[i] = (byte)(i * 7 + 3);
            var encoded = DshDiscovery.Base64Url(secret);

            var yaml = "version: 1\nrecords:\n"
                + "  client-connection/browser-session:\n"
                + "    kind: grant\n"
                + "    payload:\n"
                + "      version: 1\n"
                + "      secret: " + encoded + "  # base64url signing key\n"
                + "  client-remote-connection/browser-session:\n"
                + "    payload:\n"
                + "      secret: should-not-be-returned\n";
            Equal(encoded, DshDiscovery.ExtractBrowserSessionSecret(yaml), "first secret");

            var quoted = "records:\r\n  client-connection/browser-session:\r\n    payload:\r\n      secret: \"" + encoded + "\"\r\n";
            Equal(encoded, DshDiscovery.ExtractBrowserSessionSecret(quoted), "quoted CRLF secret");

            var onlyRemote = "records:\n  client-remote-connection/browser-session:\n    payload:\n      secret: " + encoded + "\n";
            Equal(null, DshDiscovery.ExtractBrowserSessionSecret(onlyRemote), "must not read the remote-connection record");
            Equal(32, DshDiscovery.DecodeBase64Url(encoded).Length, "secret byte length");
            return Task.CompletedTask;
        }

        private static Task TestCookieMinting()
        {
            var secret = new byte[32];
            for (var i = 0; i < secret.Length; i++) secret[i] = (byte)(255 - i);

            const string authority = "127.0.0.1:54321";
            const long issued = 1700000000000;
            const long lifetime = 29L * 24 * 60 * 60 * 1000;
            var cookie = DshDiscovery.MintCookie(secret, authority, issued, lifetime);

            var parts = cookie.Value.Split('.');
            Equal(3, parts.Length, "cookie envelope parts");
            Equal("v1", parts[0], "cookie envelope version");
            Equal(issued + lifetime, cookie.ExpiresAtMs, "cookie expiry");

            var payloadJson = Encoding.UTF8.GetString(DshDiscovery.DecodeBase64Url(parts[1]));
            var payload = MiniJson.ParseObject(payloadJson);
            Equal(1d, (double)payload["version"], "payload version");
            Equal(authority, MiniJson.GetString(payload, "authority"), "payload authority");
            Equal((double)issued, (double)payload["issuedAt"], "payload issuedAt");
            Equal((double)(issued + lifetime), (double)payload["expiresAt"], "payload expiresAt");
            Assert(payloadJson.StartsWith("{\"authority\":", StringComparison.Ordinal), "sorted-key payload");

            using (var hmac = new HMACSHA256(secret))
            {
                var expected = DshDiscovery.Base64Url(hmac.ComputeHash(Encoding.ASCII.GetBytes(parts[1])));
                Equal(expected, parts[2], "cookie signature");
            }

            using (var sha = SHA256.Create())
            {
                var expectedName = "dsh-auth-" + DshDiscovery.Base64Url(sha.ComputeHash(Encoding.UTF8.GetBytes(authority)));
                Equal(expectedName, cookie.Name, "cookie name");
            }
            return Task.CompletedTask;
        }

        private static async Task TestDiscoveryAndBridge()
        {
            var secret = new byte[32];
            for (var i = 0; i < secret.Length; i++) secret[i] = (byte)(i * 11 + 5);
            var home = Path.Combine(Path.GetTempPath(), "dsh-flick-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(home);
            var previousHome = Environment.GetEnvironmentVariable("DSH_HOME");
            var previousFlHint = Environment.GetEnvironmentVariable("DSH_FLICK_WEB_URL");
            var previousWeb = Environment.GetEnvironmentVariable("DSH_WEB_URL");
            var server = new FakeDshServer();

            try
            {
                File.WriteAllText(
                    Path.Combine(home, ".credentials.yaml"),
                    "version: 1\nrecords:\n"
                    + "  client-connection/browser-session:\n"
                    + "    kind: grant\n"
                    + "    payload:\n"
                    + "      version: 1\n"
                    + "      secret: " + DshDiscovery.Base64Url(secret) + "\n");
                Environment.SetEnvironmentVariable("DSH_HOME", home);
                Environment.SetEnvironmentVariable("DSH_FLICK_WEB_URL", "http://127.0.0.1:" + server.Port + "/");
                Environment.SetEnvironmentVariable("DSH_WEB_URL", null);

                var discovery = new DshDiscovery();
                using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20)))
                {
                    var connection = await discovery.DiscoverAsync(timeout.Token);
                    Equal(server.Port, connection.Port, "discovered port");
                    Equal("127.0.0.1:" + server.Port, connection.Authority, "authority");
                    Assert(connection.CookieValue.StartsWith("v1.", StringComparison.Ordinal), "minted cookie");

                    var client = new BridgeClient(connection);
                    var ping = await client.PingAsync();
                    Assert(ping.Ok, "ping ok");
                    Equal("test-version", ping.Version, "ping version");
                    Assert(ping.ClientReady, "ping clientReady");
                    Equal(1, ping.ApprovalCount, "ping approval count");

                    var recent = await client.RecentAsync(5);
                    Equal(2, recent.Count, "recent items count");
                    Equal("First session", recent[0].Title, "recent title");
                    Equal("repo", recent[0].Detail, "recent detail");

                    var approvals = await client.ApprovalsAsync();
                    Assert(approvals.AutoOpen, "autoOpen");
                    Equal(1, approvals.Items.Count, "approval count");
                    var approval = approvals.Items[0];
                    Equal("k1", approval.Key, "approval key");
                    Equal("c1", approval.ClientId, "approval clientId");
                    Equal("Hello session", approval.DisplayTitle(), "approval display title");
                    Equal("Run the command", approval.DetailText(), "approval display reason");
                    Equal("c1:k1", approval.Id, "approval id");
                    Equal("bash", approval.ToolLabel(), "approval tool");

                    await client.AnswerApprovalAsync("k1", "allowed-once", "c1");
                    await WaitForQueue(server.AnswerBodies, 1, "approval-answer body");
                    var answer = MiniJson.ParseObject(server.AnswerBodies.ToArray()[0]);
                    Equal("k1", MiniJson.GetString(answer, "key"), "answer key");
                    Equal("allowed-once", MiniJson.GetString(answer, "decision"), "answer decision");
                    Equal("c1", MiniJson.GetString(answer, "clientId"), "answer clientId");

                    await client.SendActionAsync("new-session");
                    await WaitForQueue(server.ActionBodies, 1, "action body");
                    var action = MiniJson.ParseObject(server.ActionBodies.ToArray()[0]);
                    Equal("new-session", MiniJson.GetString(action, "action"), "new-session action");

                    await client.SendActionAsync("open-session", "sess-1");
                    await WaitForQueue(server.ActionBodies, 2, "open-session body");
                    var open = MiniJson.ParseObject(server.ActionBodies.ToArray()[1]);
                    Equal("open-session", MiniJson.GetString(open, "action"), "open-session action");
                    Equal("sess-1", MiniJson.GetString(open, "sessionId"), "open-session id");
                }
            }
            finally
            {
                await server.DisposeAsync();
                Environment.SetEnvironmentVariable("DSH_HOME", previousHome);
                Environment.SetEnvironmentVariable("DSH_FLICK_WEB_URL", previousFlHint);
                Environment.SetEnvironmentVariable("DSH_WEB_URL", previousWeb);
                try { Directory.Delete(home, true); } catch { }
            }
        }

        private static async Task WaitForQueue(ConcurrentQueue<string> queue, int count, string what)
        {
            for (var i = 0; i < 100; i++)
            {
                if (queue.Count >= count) return;
                await Task.Delay(50);
            }
            throw new Exception("timed out waiting for " + what);
        }

        private sealed class FakeDshServer : IAsyncDisposable
        {
            private readonly TcpListener _listener;
            private readonly CancellationTokenSource _cancel = new CancellationTokenSource();
            private readonly Task _loop;
            public readonly int Port;
            public readonly ConcurrentQueue<string> ActionBodies = new ConcurrentQueue<string>();
            public readonly ConcurrentQueue<string> AnswerBodies = new ConcurrentQueue<string>();

            public FakeDshServer()
            {
                _listener = new TcpListener(IPAddress.Loopback, 0);
                _listener.Start();
                Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
                _loop = Task.Run(AcceptLoopAsync);
            }

            private async Task AcceptLoopAsync()
            {
                while (!_cancel.IsCancellationRequested)
                {
                    TcpClient client;
                    try
                    {
                        client = await _listener.AcceptTcpClientAsync(_cancel.Token).ConfigureAwait(false);
                    }
                    catch
                    {
                        break;
                    }
                    _ = Task.Run(() => HandleAsync(client));
                }
            }

            private async Task HandleAsync(TcpClient client)
            {
                try
                {
                    using (client)
                    using (var stream = client.GetStream())
                    {
                        var headerBytes = new MemoryStream();
                        var buffer = new byte[8192];
                        var headerEnd = -1;
                        while (headerEnd < 0)
                        {
                            var read = await stream.ReadAsync(buffer, 0, buffer.Length, _cancel.Token).ConfigureAwait(false);
                            if (read <= 0) return;
                            headerBytes.Write(buffer, 0, read);
                            headerEnd = FindHeaderEnd(headerBytes.GetBuffer(), (int)headerBytes.Length);
                        }
                        var all = headerBytes.ToArray();
                        var headText = Encoding.ASCII.GetString(all, 0, headerEnd);
                        var lines = headText.Split(new[] { "\r\n" }, StringSplitOptions.None);
                        var first = lines[0].Split(' ');
                        if (first.Length < 2) return;
                        var method = first[0];
                        var target = first[1];
                        var path = target.Split('?')[0];
                        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        for (var i = 1; i < lines.Length; i++)
                        {
                            var colon = lines[i].IndexOf(':');
                            if (colon <= 0) continue;
                            headers[lines[i].Substring(0, colon).Trim()] = lines[i].Substring(colon + 1).Trim();
                        }

                        var contentLength = 0;
                        string lengthText;
                        if (headers.TryGetValue("Content-Length", out lengthText)) int.TryParse(lengthText, out contentLength);
                        var bodyBytes = new List<byte>();
                        var remainingStart = headerEnd + 4;
                        if (all.Length > remainingStart) bodyBytes.AddRange(all.Skip(remainingStart));
                        while (bodyBytes.Count < contentLength)
                        {
                            var read = await stream.ReadAsync(buffer, 0, buffer.Length, _cancel.Token).ConfigureAwait(false);
                            if (read <= 0) break;
                            bodyBytes.AddRange(buffer.Take(read));
                        }
                        var body = Encoding.UTF8.GetString(bodyBytes.ToArray(), 0, Math.Min(contentLength, bodyBytes.Count));

                        var hasCookie = false;
                        string cookieText;
                        if (headers.TryGetValue("Cookie", out cookieText))
                        {
                            hasCookie = cookieText.Contains("dsh-auth-") && cookieText.Contains("v1.");
                        }

                        if (path == "/")
                        {
                            if (hasCookie) await RespondAsync(stream, 200, "text/html", "<!doctype html><html><body>__DSH_BOOT__</body></html>");
                            else await RespondAsync(stream, 401, "text/plain", "dsh web authentication required\n");
                            return;
                        }
                        if (!hasCookie)
                        {
                            await RespondAsync(stream, 401, "text/plain", "dsh web authentication required\n");
                            return;
                        }

                        switch (path)
                        {
                            case "/dsh-flick/api/ping":
                                await RespondAsync(stream, 200, "application/json",
                                    "{\"ok\":true,\"version\":\"test-version\",\"language\":\"en\",\"clientReady\":true,"
                                    + "\"autoOpenApprovals\":true,\"approvalCount\":1,\"lastAckAction\":null,\"lastAckAt\":0}");
                                break;
                            case "/dsh-flick/api/recent":
                                await RespondAsync(stream, 200, "application/json",
                                    "{\"ok\":true,\"items\":[{\"id\":\"sess-1\",\"title\":\"First session\",\"detail\":\"repo\",\"createdAt\":1700000000000},"
                                    + "{\"id\":\"sess-2\",\"title\":null,\"detail\":null,\"createdAt\":null}]}");
                                break;
                            case "/dsh-flick/api/approvals":
                                await RespondAsync(stream, 200, "application/json",
                                    "{\"ok\":true,\"autoOpen\":true,\"items\":[{\"key\":\"k1\",\"clientId\":\"c1\",\"sessionId\":\"sess-1\","
                                    + "\"sessionTitle\":\"Hello session\",\"cwd\":\"C:\\\\work\",\"toolName\":\"bash\",\"reason\":\"raw reason\","
                                    + "\"displayReason\":{\"en\":\"Run the command\",\"zh\":\"运行命令\"},\"isSubagent\":false,"
                                    + "\"createdAt\":1700000000000,\"firstSeenAt\":1700000001000}]}");
                                break;
                            case "/dsh-flick/api/action":
                                ActionBodies.Enqueue(body);
                                await RespondAsync(stream, 200, "application/json", "{\"ok\":true}");
                                break;
                            case "/dsh-flick/api/approval-answer":
                                AnswerBodies.Enqueue(body);
                                await RespondAsync(stream, 200, "application/json", "{\"ok\":true}");
                                break;
                            default:
                                await RespondAsync(stream, 404, "application/json", "{\"ok\":false,\"message\":\"not found\"}");
                                break;
                        }
                    }
                }
                catch
                {
                    // Test server: a dead/closed test connection is not interesting.
                }
            }

            private static int FindHeaderEnd(byte[] data, int length)
            {
                for (var i = 0; i <= length - 4; i++)
                {
                    if (data[i] == 13 && data[i + 1] == 10 && data[i + 2] == 13 && data[i + 3] == 10) return i;
                }
                return -1;
            }

            private static async Task RespondAsync(NetworkStream stream, int status, string contentType, string body)
            {
                var bytes = Encoding.UTF8.GetBytes(body);
                var reason = status == 200 ? "OK" : status == 401 ? "Unauthorized" : "Not Found";
                var head = "HTTP/1.1 " + status + " " + reason + "\r\n"
                    + "Content-Type: " + contentType + "; charset=utf-8\r\n"
                    + "Content-Length: " + bytes.Length + "\r\n"
                    + "Connection: close\r\n\r\n";
                var headBytes = Encoding.ASCII.GetBytes(head);
                await stream.WriteAsync(headBytes, 0, headBytes.Length);
                await stream.WriteAsync(bytes, 0, bytes.Length);
                await stream.FlushAsync();
            }

            public async ValueTask DisposeAsync()
            {
                _cancel.Cancel();
                try { _listener.Stop(); } catch { }
                try { await _loop; } catch { }
                _cancel.Dispose();
            }
        }
    }
}
