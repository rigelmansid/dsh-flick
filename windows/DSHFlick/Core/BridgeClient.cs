using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace DSHFlick
{
    /// <summary>Loopback client for the bridge routes registered by plugin/index.js.</summary>
    public sealed class BridgeClient
    {
        private static readonly HttpClient Http = CreateHttpClient();
        private readonly DshConnection _connection;

        public BridgeClient(DshConnection connection)
        {
            if (connection == null) throw new ArgumentNullException("connection");
            _connection = connection;
        }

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
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "DSHFlick/0.3 (Windows; plugin bridge)");
            return client;
        }

        private string ApiBase
        {
            get { return "http://127.0.0.1:" + _connection.Port + "/dsh-flick/api/"; }
        }

        public async Task<BridgePing> PingAsync(CancellationToken cancellationToken = default(CancellationToken))
        {
            var json = await RequestAsync(HttpMethod.Get, "ping", null, cancellationToken).ConfigureAwait(false);
            return BridgePing.FromJson(json);
        }

        public async Task<List<RecentItem>> RecentAsync(int limit = 5, CancellationToken cancellationToken = default(CancellationToken))
        {
            var json = await RequestAsync(HttpMethod.Get, "recent?limit=" + limit, null, cancellationToken).ConfigureAwait(false);
            RequireOk(json, "recent");
            var result = new List<RecentItem>();
            foreach (var raw in Items(json))
            {
                var item = RecentItem.FromJson(raw);
                if (item != null) result.Add(item);
            }
            return result;
        }

        public async Task<ApprovalsResult> ApprovalsAsync(CancellationToken cancellationToken = default(CancellationToken))
        {
            var json = await RequestAsync(HttpMethod.Get, "approvals", null, cancellationToken).ConfigureAwait(false);
            RequireOk(json, "approvals");
            var result = new ApprovalsResult
            {
                AutoOpen = MiniJson.GetBool(json, "autoOpen", true),
            };
            foreach (var raw in Items(json))
            {
                var item = ApprovalItem.FromJson(raw);
                if (item != null) result.Items.Add(item);
            }
            return result;
        }

        public async Task AnswerApprovalAsync(string key, string decision, string clientId, CancellationToken cancellationToken = default(CancellationToken))
        {
            var body = new Dictionary<string, object>
            {
                { "key", key },
                { "decision", decision },
            };
            if (!string.IsNullOrEmpty(clientId)) body["clientId"] = clientId;
            var json = await RequestAsync(HttpMethod.Post, "approval-answer", body, cancellationToken).ConfigureAwait(false);
            RequireOk(json, "approval-answer");
        }

        public async Task SendActionAsync(string action, string sessionId = null, CancellationToken cancellationToken = default(CancellationToken))
        {
            var body = new Dictionary<string, object> { { "action", action } };
            if (!string.IsNullOrEmpty(sessionId)) body["sessionId"] = sessionId;
            var json = await RequestAsync(HttpMethod.Post, "action", body, cancellationToken).ConfigureAwait(false);
            RequireOk(json, "action");
        }

        private static void RequireOk(Dictionary<string, object> json, string where)
        {
            if (MiniJson.GetBool(json, "ok")) return;
            var message = MiniJson.GetString(json, "message");
            throw new BridgeException(string.IsNullOrEmpty(message) ? "bridge rejected " + where : message);
        }

        private static IEnumerable<Dictionary<string, object>> Items(Dictionary<string, object> json)
        {
            if (json == null) yield break;
            object raw;
            if (!json.TryGetValue("items", out raw)) yield break;
            var list = raw as List<object>;
            if (list == null) yield break;
            foreach (var entry in list)
            {
                var item = entry as Dictionary<string, object>;
                if (item != null) yield return item;
            }
        }

        private async Task<Dictionary<string, object>> RequestAsync(HttpMethod method, string relative, object body, CancellationToken cancellationToken)
        {
            using (var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                cts.CancelAfter(4000);
                try
                {
                    using (var request = new HttpRequestMessage(method, ApiBase + relative))
                    {
                        request.Headers.TryAddWithoutValidation("Cookie", _connection.CookieName + "=" + _connection.CookieValue);
                        request.Headers.TryAddWithoutValidation("Accept", "application/json");
                        request.Headers.TryAddWithoutValidation("Cache-Control", "no-store");
                        if (body != null)
                        {
                            request.Content = new StringContent(MiniJson.Stringify(body), Encoding.UTF8, "application/json");
                        }
                        using (var response = await Http.SendAsync(request, HttpCompletionOption.ResponseContentRead, cts.Token).ConfigureAwait(false))
                        {
                            var text = response.Content == null
                                ? ""
                                : await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                            var status = (int)response.StatusCode;
                            if (status < 200 || status >= 300)
                            {
                                var message = "";
                                try
                                {
                                    var errorJson = MiniJson.ParseObject(text);
                                    message = MiniJson.GetString(errorJson, "message") ?? "";
                                }
                                catch
                                {
                                    // The status code still identifies the failure.
                                }
                                throw new BridgeException(
                                    string.IsNullOrEmpty(message) ? "DSH plugin bridge returned HTTP " + status : message,
                                    status);
                            }
                            Dictionary<string, object> json;
                            try
                            {
                                json = MiniJson.ParseObject(text);
                            }
                            catch
                            {
                                json = null;
                            }
                            if (json == null) throw new BridgeException("invalid DSH plugin bridge response", status);
                            return json;
                        }
                    }
                }
                catch (BridgeException)
                {
                    throw;
                }
                catch (OperationCanceledException)
                {
                    if (cancellationToken.IsCancellationRequested) throw;
                    throw new BridgeException("DSH plugin bridge request timed out");
                }
                catch (HttpRequestException error)
                {
                    throw new BridgeException("DSH plugin bridge unavailable: " + error.Message);
                }
                catch (Exception error)
                {
                    throw new BridgeException("DSH plugin bridge unavailable: " + error.Message);
                }
            }
        }
    }
}
