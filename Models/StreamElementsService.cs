using System;
using System.Globalization;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace ASTStudio.Models;

public sealed class StreamElementsService : IDisposable
{
    private const string RealtimeUri = "wss://realtime.streamelements.com/socket.io/?EIO=3&transport=websocket";
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(12) };

    private ClientWebSocket? _ws;
    private CancellationTokenSource? _cts;
    private readonly SemaphoreSlim _sendLock = new(1, 1);

    public bool IsConnected { get; private set; }

    public event Action<string, bool>? ConnectionStateChanged;
    public event Action<DonationEntry>? DonationReceived;

    public async Task<(bool Ok, string ChannelId, string DisplayName, string Error)> ValidateJwtAsync(string jwtToken)
    {
        if (string.IsNullOrWhiteSpace(jwtToken))
            return (false, "", "", "Cola o teu JWT Token da StreamElements.");

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, "https://api.streamelements.com/kappa/v2/channels/me");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwtToken.Trim());

            using var resp = await Http.SendAsync(req);
            if (!resp.IsSuccessStatusCode)
                return (false, "", "", $"StreamElements recusou o JWT Token (HTTP {(int)resp.StatusCode}).");

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            var root = doc.RootElement;
            string channelId = GetStr(root, "_id");
            string display = GetStr(root, "displayName");
            if (string.IsNullOrWhiteSpace(display)) display = GetStr(root, "username");

            return (true, channelId, display, string.Empty);
        }
        catch (Exception ex)
        {
            return (false, "", "", $"Erro de ligacao: {ex.Message}");
        }
    }

    public void StartRealtime(string jwtToken)
    {
        StopRealtime();
        if (string.IsNullOrWhiteSpace(jwtToken)) return;

        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        _ = Task.Run(() => RunSocketLoopAsync(jwtToken.Trim(), ct), ct);
    }

    public void StopRealtime()
    {
        IsConnected = false;
        try { _cts?.Cancel(); } catch { }
        try { _ws?.Dispose(); } catch { }
        _ws = null;
        _cts?.Dispose();
        _cts = null;
    }

    private async Task RunSocketLoopAsync(string jwtToken, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            CancellationTokenSource? pingCts = null;
            try
            {
                _ws?.Dispose();
                _ws = new ClientWebSocket();
                await _ws.ConnectAsync(new Uri(RealtimeUri), ct);

                var buffer = new byte[16384];
                var sb = new StringBuilder();
                pingCts = CancellationTokenSource.CreateLinkedTokenSource(ct);

                while (_ws.State == WebSocketState.Open && !ct.IsCancellationRequested)
                {
                    sb.Clear();
                    WebSocketReceiveResult res;
                    do
                    {
                        res = await _ws.ReceiveAsync(buffer, ct);
                        if (res.MessageType == WebSocketMessageType.Close)
                        {
                            IsConnected = false;
                            ConnectionStateChanged?.Invoke("StreamElements desconectada — a religar...", false);
                            break;
                        }
                        sb.Append(Encoding.UTF8.GetString(buffer, 0, res.Count));
                    } while (!res.EndOfMessage);

                    if (res.MessageType == WebSocketMessageType.Close) break;

                    string packet = sb.ToString();
                    if (string.IsNullOrEmpty(packet)) continue;

                    if (packet.StartsWith("0", StringComparison.Ordinal))
                    {
                        int pingIntervalMs = ParsePingInterval(packet[1..]);
                        _ = RunPingLoopAsync(pingIntervalMs, pingCts.Token);
                    }
                    else if (packet == "40")
                    {
                        string authPayload = "42" + JsonSerializer.Serialize(new object[]
                        {
                            "authenticate",
                            new { method = "jwt", token = jwtToken }
                        });
                        await SendTextAsync(authPayload, ct);
                    }
                    else if (packet.StartsWith("42", StringComparison.Ordinal))
                    {
                        HandleSocketIoEvent(packet[2..]);
                    }
                }
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                IsConnected = false;
                ConnectionStateChanged?.Invoke($"StreamElements erro: {ex.Message}", false);
            }
            finally
            {
                try { pingCts?.Cancel(); } catch { }
                pingCts?.Dispose();
            }

            if (!ct.IsCancellationRequested)
            {
                try { await Task.Delay(6000, ct); } catch { break; }
            }
        }
    }

    private async Task RunPingLoopAsync(int intervalMs, CancellationToken ct)
    {
        int delay = Math.Clamp(intervalMs, 10000, 45000);
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(delay, ct);
                await SendTextAsync("2", ct);
            }
            catch { break; }
        }
    }

    private void HandleSocketIoEvent(string jsonArray)
    {
        try
        {
            using var doc = JsonDocument.Parse(jsonArray);
            var arr = doc.RootElement;
            if (arr.ValueKind != JsonValueKind.Array || arr.GetArrayLength() < 1) return;

            string eventName = arr[0].GetString() ?? "";

            if (eventName == "authenticated")
            {
                IsConnected = true;
                ConnectionStateChanged?.Invoke("StreamElements ligada em tempo real!", true);
                return;
            }

            if (eventName == "unauthorized")
            {
                IsConnected = false;
                ConnectionStateChanged?.Invoke("StreamElements: JWT Token invalido ou expirado.", false);
                return;
            }

            if (arr.GetArrayLength() < 2) return;
            var body = arr[1];

            if (eventName == "event")
            {
                string type = GetStr(body, "type");
                if (string.Equals(type, "tip", StringComparison.OrdinalIgnoreCase) &&
                    body.TryGetProperty("data", out var data))
                {
                    EmitTipFromJson(data, isTest: false);
                }
            }
            else if (eventName == "event:test")
            {
                string listener = GetStr(body, "listener");
                if (listener.StartsWith("tip", StringComparison.OrdinalIgnoreCase) &&
                    body.TryGetProperty("event", out var ev))
                {
                    EmitTipFromJson(ev, isTest: true);
                }
            }
        }
        catch { }
    }

    private void EmitTipFromJson(JsonElement el, bool isTest)
    {
        decimal amount = GetDecimal(el, "amount");
        if (amount <= 0) return;

        string donor = GetStr(el, "displayName");
        if (string.IsNullOrWhiteSpace(donor)) donor = GetStr(el, "username");
        if (string.IsNullOrWhiteSpace(donor)) donor = GetStr(el, "name");
        if (string.IsNullOrWhiteSpace(donor)) donor = "Anonimo";

        string currency = GetStr(el, "currency");
        if (string.IsNullOrWhiteSpace(currency)) currency = "EUR";

        string message = GetStr(el, "message");
        string source = isTest ? "StreamElements (Teste)" : "StreamElements";

        DonationReceived?.Invoke(new DonationEntry
        {
            Donor = donor,
            Amount = amount,
            Currency = currency.ToUpperInvariant(),
            Message = message,
            Source = source,
            Timestamp = DateTime.Now
        });
    }

    private async Task SendTextAsync(string text, CancellationToken ct)
    {
        if (_ws == null || _ws.State != WebSocketState.Open) return;
        var bytes = Encoding.UTF8.GetBytes(text);
        await _sendLock.WaitAsync(ct);
        try
        {
            if (_ws != null && _ws.State == WebSocketState.Open)
                await _ws.SendAsync(bytes, WebSocketMessageType.Text, true, ct);
        }
        catch { }
        finally { _sendLock.Release(); }
    }

    private static int ParsePingInterval(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("pingInterval", out var p) && p.TryGetInt32(out int ms))
                return ms;
        }
        catch { }
        return 25000;
    }

    private static string GetStr(JsonElement el, string prop)
        => el.TryGetProperty(prop, out var p) && p.ValueKind == JsonValueKind.String ? (p.GetString() ?? "") : "";

    private static decimal GetDecimal(JsonElement el, string prop)
    {
        if (!el.TryGetProperty(prop, out var p)) return 0m;
        if (p.ValueKind == JsonValueKind.Number && p.TryGetDecimal(out var dec)) return dec;
        if (p.ValueKind == JsonValueKind.String &&
            decimal.TryParse(p.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed))
            return parsed;
        return 0m;
    }

    public void Dispose()
    {
        StopRealtime();
        _sendLock.Dispose();
    }
}
