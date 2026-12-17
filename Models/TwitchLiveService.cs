using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace ASTStudio.Models;

public sealed record TwitchEventItem(
    string Badge,
    string ColorHex,
    string User,
    string Detail,
    DateTime Timestamp);

public sealed record TwitchStreamSnapshot(
    bool IsLive,
    int ViewerCount,
    string Title,
    string GameName,
    DateTime StartedAtUtc);

public sealed class TwitchLiveService : IDisposable
{
    private const string RedirectUri = "http://localhost:3000";
    private const string EventSubUri = "wss://eventsub.wss.twitch.tv/ws";
    private const string Scopes =
        "channel:manage:broadcast clips:edit moderator:read:followers " +
        "channel:read:subscriptions bits:read channel:read:redemptions " +
        "channel:edit:commercial moderator:manage:chat_settings " +
        "moderator:manage:announcements moderator:manage:shoutouts " +
        "channel:manage:raids channel:manage:polls channel:manage:predictions";

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

    private CancellationTokenSource? _wsCts;
    private ClientWebSocket? _ws;

    public bool IsEventSubConnected { get; private set; }

    public event Action<string, bool>? ConnectionStateChanged;
    public event Action<TwitchEventItem>? LiveEventReceived;
    public event Action<bool>? StreamOnlineStateChanged;
    public event Action<int, int, int, int, int>? SessionMetricDelta;

    public async Task<(bool Ok, string Token, string Error)> AuthenticateViaBrowserAsync(string clientId)
    {
        if (string.IsNullOrWhiteSpace(clientId))
            return (false, string.Empty, "Preenche primeiro o Twitch Client ID em Definicoes.");

        using var listener = new HttpListener();
        listener.Prefixes.Add("http://localhost:3000/");

        try
        {
            listener.Start();
        }
        catch (Exception ex)
        {
            return (false, string.Empty, $"Nao foi possivel abrir porta local 3000: {ex.Message}");
        }

        string authUrl =
            $"https://id.twitch.tv/oauth2/authorize" +
            $"?client_id={Uri.EscapeDataString(clientId.Trim())}" +
            $"&redirect_uri={Uri.EscapeDataString(RedirectUri)}" +
            $"&response_type=token" +
            $"&scope={Uri.EscapeDataString(Scopes)}";

        try
        {
            Process.Start(new ProcessStartInfo(authUrl) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            return (false, string.Empty, $"Erro ao abrir navegador: {ex.Message}");
        }

        using var timeoutCts = new CancellationTokenSource(TimeSpan.FromMinutes(2));

        try
        {
            while (!timeoutCts.IsCancellationRequested)
            {
                var ctxTask = listener.GetContextAsync();
                var completed = await Task.WhenAny(ctxTask, Task.Delay(Timeout.Infinite, timeoutCts.Token));
                if (completed != ctxTask)
                    return (false, string.Empty, "Tempo limite excedido (2 min) a aguardar autorizacao no browser.");

                var ctx = await ctxTask;
                string path = ctx.Request.Url?.AbsolutePath ?? "/";

                if (path.Equals("/callback", StringComparison.OrdinalIgnoreCase))
                {
                    string? token = ctx.Request.QueryString["token"];
                    string? err = ctx.Request.QueryString["error"];

                    string doneHtml = string.IsNullOrEmpty(token)
                        ? "<html><body style='background:#0B0D12;color:#F87171;font-family:Segoe UI;text-align:center;padding:60px'><h2>Autorizacao cancelada ou falhou</h2><p>Podes fechar esta aba e tentar novamente no AST Studio.</p></body></html>"
                        : "<html><body style='background:#0B0D12;color:#10B981;font-family:Segoe UI;text-align:center;padding:60px'><h2>AST Studio ligado a Twitch!</h2><p style='color:#94A3B8'>Podes fechar esta aba e voltar ao AST Studio.</p></body></html>";

                    await WriteHtmlResponseAsync(ctx.Response, doneHtml);

                    return !string.IsNullOrEmpty(token)
                        ? (true, token, string.Empty)
                        : (false, string.Empty, string.IsNullOrEmpty(err) ? "Autorizacao recusada." : err);
                }
                else
                {
                    // Captura o #access_token do fragmento URL e envia para /callback
                    const string bridgeHtml = """
                        <!DOCTYPE html>
                        <html><body style="background:#0B0D12;color:#F1F5F9;font-family:Segoe UI;text-align:center;padding:60px">
                        <h3>A concluir ligacao com AST Studio...</h3>
                        <script>
                          const params = new URLSearchParams(window.location.hash.substring(1));
                          const token = params.get('access_token');
                          const q = new URLSearchParams(window.location.search);
                          const err = q.get('error_description') || q.get('error') || '';
                          if (token) {
                            window.location.replace('/callback?token=' + encodeURIComponent(token));
                          } else {
                            window.location.replace('/callback?error=' + encodeURIComponent(err || 'Token nao encontrado'));
                          }
                        </script>
                        </body></html>
                        """;
                    await WriteHtmlResponseAsync(ctx.Response, bridgeHtml);
                }
            }
        }
        catch (Exception ex)
        {
            return (false, string.Empty, ex.Message);
        }

        return (false, string.Empty, "Autorizacao interrompida.");
    }

    private static async Task WriteHtmlResponseAsync(HttpListenerResponse response, string html)
    {
        var bytes = Encoding.UTF8.GetBytes(html);
        response.ContentType = "text/html; charset=utf-8";
        response.ContentLength64 = bytes.Length;
        await response.OutputStream.WriteAsync(bytes);
        response.Close();
    }

    private static HttpRequestMessage CreateHelixRequest(HttpMethod method, string url, string clientId, string token)
    {
        var req = new HttpRequestMessage(method, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Trim());
        req.Headers.Add("Client-Id", clientId.Trim());
        return req;
    }

    public async Task<(bool Ok, string UserId, string Login, string DisplayName, string Error)> GetAuthenticatedUserAsync(
        string clientId, string token)
    {
        try
        {
            using var req = CreateHelixRequest(HttpMethod.Get, "https://api.twitch.tv/helix/users", clientId, token);
            using var resp = await Http.SendAsync(req);
            if (!resp.IsSuccessStatusCode)
                return (false, "", "", "", $"Twitch recusou o token (HTTP {(int)resp.StatusCode}).");

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            var data = doc.RootElement.GetProperty("data");
            if (data.GetArrayLength() == 0)
                return (false, "", "", "", "Nenhum utilizador devolvido pela Twitch.");

            var u = data[0];
            return (true,
                GetStr(u, "id"),
                GetStr(u, "login"),
                GetStr(u, "display_name"),
                string.Empty);
        }
        catch (Exception ex)
        {
            return (false, "", "", "", ex.Message);
        }
    }

    public async Task<(bool Ok, string Title, string GameName, string TagsCsv)> GetChannelInfoAsync(
        string clientId, string token, string broadcasterId)
    {
        try
        {
            using var req = CreateHelixRequest(HttpMethod.Get,
                $"https://api.twitch.tv/helix/channels?broadcaster_id={broadcasterId}", clientId, token);
            using var resp = await Http.SendAsync(req);
            if (!resp.IsSuccessStatusCode) return (false, "", "", "");

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            var data = doc.RootElement.GetProperty("data");
            if (data.GetArrayLength() == 0) return (false, "", "", "");

            var c = data[0];
            string tagsCsv = string.Empty;
            if (c.TryGetProperty("tags", out var tagsEl) && tagsEl.ValueKind == JsonValueKind.Array)
            {
                tagsCsv = string.Join(", ", tagsEl.EnumerateArray().Select(t => t.GetString()).Where(s => !string.IsNullOrWhiteSpace(s)));
            }

            return (true, GetStr(c, "title"), GetStr(c, "game_name"), tagsCsv);
        }
        catch
        {
            return (false, "", "", "");
        }
    }

    public async Task<(bool Ok, string Message)> UpdateChannelInfoAsync(
        string clientId, string token, string broadcasterId, string title, string categoryName, string tagsCsv)
    {
        try
        {
            var body = new Dictionary<string, object>();
            if (!string.IsNullOrWhiteSpace(title))
                body["title"] = title.Trim();

            string matchedGame = categoryName;
            if (!string.IsNullOrWhiteSpace(categoryName))
            {
                var (found, gameId, exactName) = await SearchCategoryIdAsync(clientId, token, categoryName.Trim());
                if (found && !string.IsNullOrEmpty(gameId))
                {
                    body["game_id"] = gameId;
                    matchedGame = exactName;
                }
            }

            if (!string.IsNullOrWhiteSpace(tagsCsv))
            {
                var tags = tagsCsv
                    .Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .Select(t => t.Trim().Replace(" ", ""))
                    .Where(t => t.Length > 0 && t.Length <= 25)
                    .Take(10)
                    .ToArray();
                if (tags.Length > 0)
                    body["tags"] = tags;
            }

            using var req = CreateHelixRequest(HttpMethod.Patch,
                $"https://api.twitch.tv/helix/channels?broadcaster_id={broadcasterId}", clientId, token);
            req.Content = JsonContent.Create(body);

            using var resp = await Http.SendAsync(req);
            if (!resp.IsSuccessStatusCode)
            {
                var errTxt = await resp.Content.ReadAsStringAsync();
                return (false, $"Erro Twitch HTTP {(int)resp.StatusCode}: {errTxt}");
            }

            return (true, $"Canal atualizado na Twitch! (Categoria: {matchedGame})");
        }
        catch (Exception ex)
        {
            return (false, $"Erro ao atualizar Twitch: {ex.Message}");
        }
    }

    private async Task<(bool Found, string GameId, string ExactName)> SearchCategoryIdAsync(
        string clientId, string token, string query)
    {
        try
        {
            using var req = CreateHelixRequest(HttpMethod.Get,
                $"https://api.twitch.tv/helix/search/categories?query={Uri.EscapeDataString(query)}&first=5", clientId, token);
            using var resp = await Http.SendAsync(req);
            if (!resp.IsSuccessStatusCode) return (false, "", "");

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            var data = doc.RootElement.GetProperty("data");
            if (data.GetArrayLength() == 0) return (false, "", "");

            foreach (var item in data.EnumerateArray())
            {
                var name = GetStr(item, "name");
                if (string.Equals(name, query, StringComparison.OrdinalIgnoreCase))
                    return (true, GetStr(item, "id"), name);
            }

            var first = data[0];
            return (true, GetStr(first, "id"), GetStr(first, "name"));
        }
        catch
        {
            return (false, "", "");
        }
    }

    public async Task<TwitchStreamSnapshot> GetStreamSnapshotAsync(string clientId, string token, string broadcasterId)
    {
        try
        {
            using var req = CreateHelixRequest(HttpMethod.Get,
                $"https://api.twitch.tv/helix/streams?user_id={broadcasterId}", clientId, token);
            using var resp = await Http.SendAsync(req);
            if (!resp.IsSuccessStatusCode)
                return new TwitchStreamSnapshot(false, 0, "", "", DateTime.MinValue);

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            var data = doc.RootElement.GetProperty("data");
            if (data.GetArrayLength() == 0)
                return new TwitchStreamSnapshot(false, 0, "", "", DateTime.MinValue);

            var s = data[0];
            DateTime.TryParse(GetStr(s, "started_at"), out var startedUtc);
            return new TwitchStreamSnapshot(
                IsLive: string.Equals(GetStr(s, "type"), "live", StringComparison.OrdinalIgnoreCase),
                ViewerCount: GetInt(s, "viewer_count"),
                Title: GetStr(s, "title"),
                GameName: GetStr(s, "game_name"),
                StartedAtUtc: startedUtc.ToUniversalTime());
        }
        catch
        {
            return new TwitchStreamSnapshot(false, 0, "", "", DateTime.MinValue);
        }
    }

    public async Task<int?> GetTotalFollowersAsync(string clientId, string token, string broadcasterId)
    {
        try
        {
            using var req = CreateHelixRequest(HttpMethod.Get,
                $"https://api.twitch.tv/helix/channels/followers?broadcaster_id={broadcasterId}&first=1", clientId, token);
            using var resp = await Http.SendAsync(req);
            if (!resp.IsSuccessStatusCode) return null;

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            return GetInt(doc.RootElement, "total");
        }
        catch
        {
            return null;
        }
    }

    public async Task<(bool Ok, string Message)> CreateStreamMarkerAsync(
        string clientId, string token, string broadcasterId, string description)
    {
        try
        {
            string desc = description.Length > 140 ? description[..140] : description;
            using var req = CreateHelixRequest(HttpMethod.Post, "https://api.twitch.tv/helix/streams/markers", clientId, token);
            req.Content = JsonContent.Create(new { user_id = broadcasterId, description = desc });

            using var resp = await Http.SendAsync(req);
            return resp.IsSuccessStatusCode
                ? (true, "Marcador sincronizado na Twitch!")
                : (false, $"Marcador guardado localmente (Twitch HTTP {(int)resp.StatusCode}).");
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    public async Task<(bool Ok, string EditUrl, string Message)> CreateClipAsync(
        string clientId, string token, string broadcasterId)
    {
        try
        {
            using var req = CreateHelixRequest(HttpMethod.Post,
                $"https://api.twitch.tv/helix/clips?broadcaster_id={broadcasterId}", clientId, token);
            using var resp = await Http.SendAsync(req);
            if (!resp.IsSuccessStatusCode)
                return (false, "", $"So e possivel criar clips quando a stream esta em direto (HTTP {(int)resp.StatusCode}).");

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            var data = doc.RootElement.GetProperty("data");
            if (data.GetArrayLength() == 0)
                return (false, "", "Resposta de clip vazia.");

            string editUrl = GetStr(data[0], "edit_url");
            return (true, editUrl, "Clip criado! Link de edicao copiado.");
        }
        catch (Exception ex)
        {
            return (false, "", ex.Message);
        }
    }

    // ==================== EVENTSUB WEBSOCKET ====================

    public void StartEventSub(string clientId, string token, string broadcasterId)
    {
        StopEventSub();
        _wsCts = new CancellationTokenSource();
        var ct = _wsCts.Token;
        _ = Task.Run(() => RunEventSubLoopAsync(clientId, token, broadcasterId, ct), ct);
    }

    public void StopEventSub()
    {
        IsEventSubConnected = false;
        try { _wsCts?.Cancel(); } catch { }
        try { _ws?.Dispose(); } catch { }
        _ws = null;
        _wsCts?.Dispose();
        _wsCts = null;
    }

    private async Task RunEventSubLoopAsync(string clientId, string token, string broadcasterId, CancellationToken ct)
    {
        string targetUri = EventSubUri;

        while (!ct.IsCancellationRequested)
        {
            try
            {
                _ws?.Dispose();
                _ws = new ClientWebSocket();
                await _ws.ConnectAsync(new Uri(targetUri), ct);

                var buffer = new byte[16384];
                var sb = new StringBuilder();

                while (_ws.State == WebSocketState.Open && !ct.IsCancellationRequested)
                {
                    sb.Clear();
                    WebSocketReceiveResult result;
                    do
                    {
                        result = await _ws.ReceiveAsync(buffer, ct);
                        if (result.MessageType == WebSocketMessageType.Close)
                        {
                            IsEventSubConnected = false;
                            ConnectionStateChanged?.Invoke("EventSub desconectado — a tentar religar...", false);
                            break;
                        }
                        sb.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
                    } while (!result.EndOfMessage);

                    if (result.MessageType == WebSocketMessageType.Close)
                        break;

                    var reconnectUrl = await HandleEventSubMessageAsync(sb.ToString(), clientId, token, broadcasterId);
                    if (!string.IsNullOrEmpty(reconnectUrl))
                    {
                        targetUri = reconnectUrl;
                        break;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                IsEventSubConnected = false;
                ConnectionStateChanged?.Invoke($"EventSub erro: {ex.Message}", false);
            }

            if (!ct.IsCancellationRequested)
            {
                try { await Task.Delay(5000, ct); } catch { break; }
                targetUri = EventSubUri;
            }
        }
    }

    private async Task<string?> HandleEventSubMessageAsync(string json, string clientId, string token, string broadcasterId)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var meta = root.GetProperty("metadata");
            string msgType = GetStr(meta, "message_type");

            if (msgType == "session_welcome")
            {
                string sessionId = root.GetProperty("payload").GetProperty("session").GetProperty("id").GetString() ?? "";
                if (!string.IsNullOrEmpty(sessionId))
                {
                    int okSubs = await SubscribeAllEventsAsync(clientId, token, broadcasterId, sessionId);
                    IsEventSubConnected = true;
                    ConnectionStateChanged?.Invoke($"EventSub ativo ({okSubs} eventos em escuta)", true);
                }
            }
            else if (msgType == "session_reconnect")
            {
                return root.GetProperty("payload").GetProperty("session").GetProperty("reconnect_url").GetString();
            }
            else if (msgType == "notification")
            {
                var payload = root.GetProperty("payload");
                string subType = payload.GetProperty("subscription").GetProperty("type").GetString() ?? "";
                var ev = payload.GetProperty("event");
                DispatchEventSubNotification(subType, ev);
            }
        }
        catch { }

        return null;
    }

    private async Task<int> SubscribeAllEventsAsync(string clientId, string token, string broadcasterId, string sessionId)
    {
        var specs = new (string Type, string Version, object Condition)[]
        {
            ("stream.online", "1", new { broadcaster_user_id = broadcasterId }),
            ("stream.offline", "1", new { broadcaster_user_id = broadcasterId }),
            ("channel.follow", "2", new { broadcaster_user_id = broadcasterId, moderator_user_id = broadcasterId }),
            ("channel.subscribe", "1", new { broadcaster_user_id = broadcasterId }),
            ("channel.subscription.gift", "1", new { broadcaster_user_id = broadcasterId }),
            ("channel.subscription.message", "1", new { broadcaster_user_id = broadcasterId }),
            ("channel.cheer", "1", new { broadcaster_user_id = broadcasterId }),
            ("channel.raid", "1", new { to_broadcaster_user_id = broadcasterId }),
            ("channel.channel_points_custom_reward_redemption.add", "1", new { broadcaster_user_id = broadcasterId })
        };

        int count = 0;
        foreach (var (type, version, condition) in specs)
        {
            try
            {
                using var req = CreateHelixRequest(HttpMethod.Post, "https://api.twitch.tv/helix/eventsub/subscriptions", clientId, token);
                req.Content = JsonContent.Create(new
                {
                    type,
                    version,
                    condition,
                    transport = new { method = "websocket", session_id = sessionId }
                });
                using var resp = await Http.SendAsync(req);
                if (resp.IsSuccessStatusCode) count++;
            }
            catch { }
        }
        return count;
    }

    private void DispatchEventSubNotification(string subType, JsonElement ev)
    {
        var now = DateTime.Now;
        switch (subType)
        {
            case "stream.online":
                StreamOnlineStateChanged?.Invoke(true);
                LiveEventReceived?.Invoke(new TwitchEventItem("LIVE", "#EF4444", "Stream", "Transmissao iniciada na Twitch!", now));
                break;

            case "stream.offline":
                StreamOnlineStateChanged?.Invoke(false);
                LiveEventReceived?.Invoke(new TwitchEventItem("OFFLINE", "#64748B", "Stream", "Transmissao terminada na Twitch.", now));
                break;

            case "channel.follow":
                SessionMetricDelta?.Invoke(1, 0, 0, 0, 0);
                LiveEventReceived?.Invoke(new TwitchEventItem("FOLLOW", "#38BDF8", GetStr(ev, "user_name"), "comecou a seguir o canal", now));
                break;

            case "channel.subscribe":
                if (!GetBool(ev, "is_gift"))
                {
                    SessionMetricDelta?.Invoke(0, 1, 0, 0, 0);
                    LiveEventReceived?.Invoke(new TwitchEventItem("SUB", "#10B981", GetStr(ev, "user_name"), $"subscreveu ({FormatTier(GetStr(ev, "tier"))})", now));
                }
                break;

            case "channel.subscription.gift":
                int total = Math.Max(1, GetInt(ev, "total"));
                string gifter = GetBool(ev, "is_anonymous") ? "Anonimo" : GetStr(ev, "user_name");
                SessionMetricDelta?.Invoke(0, 0, total, 0, 0);
                LiveEventReceived?.Invoke(new TwitchEventItem("GIFT", "#A970FF", gifter, $"ofereceu {total} sub(s) ({FormatTier(GetStr(ev, "tier"))})", now));
                break;

            case "channel.subscription.message":
                int months = GetInt(ev, "cumulative_months");
                string msg = ev.TryGetProperty("message", out var msgObj) ? GetStr(msgObj, "text") : "";
                SessionMetricDelta?.Invoke(0, 1, 0, 0, 0);
                LiveEventReceived?.Invoke(new TwitchEventItem("RESUB", "#10B981", GetStr(ev, "user_name"),
                    $"resub {months} meses{(string.IsNullOrWhiteSpace(msg) ? "" : $" — \"{msg}\"")}", now));
                break;

            case "channel.cheer":
                int bits = GetInt(ev, "bits");
                string cheerUser = GetBool(ev, "is_anonymous") ? "Anonimo" : GetStr(ev, "user_name");
                string cheerMsg = GetStr(ev, "message");
                SessionMetricDelta?.Invoke(0, 0, 0, bits, 0);
                LiveEventReceived?.Invoke(new TwitchEventItem("BITS", "#F59E0B", cheerUser,
                    $"enviou {bits} Bits{(string.IsNullOrWhiteSpace(cheerMsg) ? "" : $" — \"{cheerMsg}\"")}", now));
                break;

            case "channel.raid":
                int viewers = GetInt(ev, "viewers");
                SessionMetricDelta?.Invoke(0, 0, 0, 0, 1);
                LiveEventReceived?.Invoke(new TwitchEventItem("RAID", "#EC4899", GetStr(ev, "from_broadcaster_user_name"),
                    $"fez raid com {viewers} espectador(es)!", now));
                break;

            case "channel.channel_points_custom_reward_redemption.add":
                string rewardTitle = ev.TryGetProperty("reward", out var rw) ? GetStr(rw, "title") : "Recompensa";
                string input = GetStr(ev, "user_input");
                LiveEventReceived?.Invoke(new TwitchEventItem("PONTOS", "#14B8A6", GetStr(ev, "user_name"),
                    $"resgatou '{rewardTitle}'{(string.IsNullOrWhiteSpace(input) ? "" : $": {input}")}", now));
                break;
        }
    }

    private static string FormatTier(string tier) => tier switch
    {
        "2000" => "Tier 2",
        "3000" => "Tier 3",
        _ => "Tier 1"
    };

    private static string GetStr(JsonElement el, string prop)
        => el.TryGetProperty(prop, out var p) && p.ValueKind == JsonValueKind.String ? (p.GetString() ?? "") : "";

    private static int GetInt(JsonElement el, string prop)
        => el.TryGetProperty(prop, out var p) && p.TryGetInt32(out int v) ? v : 0;

    private static bool GetBool(JsonElement el, string prop)
        => el.TryGetProperty(prop, out var p) && p.ValueKind == JsonValueKind.True;

    public void Dispose() => StopEventSub();
}

