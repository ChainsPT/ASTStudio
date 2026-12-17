using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;

namespace ASTStudio.Models;

public sealed record PollChoiceInfo(string Id, string Title, int Votes);
public sealed record PollInfo(string Id, string Title, string Status, List<PollChoiceInfo> Choices);

public sealed record PredictionOutcomeInfo(string Id, string Title, int Users, long ChannelPoints, string Color);
public sealed record PredictionInfo(string Id, string Title, string Status, List<PredictionOutcomeInfo> Outcomes);

public static class TwitchBroadcasterActions
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(14) };

    private static HttpRequestMessage Req(HttpMethod method, string url, string clientId, string token)
    {
        var r = new HttpRequestMessage(method, url);
        r.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Trim());
        r.Headers.Add("Client-Id", clientId.Trim());
        return r;
    }

    private static string CleanLogin(string raw)
        => (raw ?? string.Empty).Trim().TrimStart('@')
            .Replace("https://www.twitch.tv/", "", StringComparison.OrdinalIgnoreCase)
            .Replace("https://twitch.tv/", "", StringComparison.OrdinalIgnoreCase)
            .Trim('/').ToLowerInvariant();

    public static async Task<(bool Ok, string UserId, string DisplayName)> ResolveUserAsync(
        string clientId, string token, string loginRaw)
    {
        string login = CleanLogin(loginRaw);
        if (string.IsNullOrWhiteSpace(login)) return (false, "", "");

        try
        {
            using var req = Req(HttpMethod.Get, $"https://api.twitch.tv/helix/users?login={Uri.EscapeDataString(login)}", clientId, token);
            using var resp = await Http.SendAsync(req);
            if (!resp.IsSuccessStatusCode) return (false, "", "");

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            var data = doc.RootElement.GetProperty("data");
            if (data.GetArrayLength() == 0) return (false, "", "");

            var u = data[0];
            return (true, GetStr(u, "id"), GetStr(u, "display_name"));
        }
        catch { return (false, "", ""); }
    }

    public static async Task<(bool Ok, string Message)> StartCommercialAsync(
        string clientId, string token, string broadcasterId, int lengthSeconds)
    {
        try
        {
            using var req = Req(HttpMethod.Post, "https://api.twitch.tv/helix/channels/commercial", clientId, token);
            req.Content = JsonContent.Create(new { broadcaster_id = broadcasterId, length = lengthSeconds });
            using var resp = await Http.SendAsync(req);
            return resp.IsSuccessStatusCode
                ? (true, $"Anuncio de {lengthSeconds}s iniciado na Twitch!")
                : (false, await FormatTwitchErrorAsync(resp, "Nao foi possivel iniciar anuncio (requer Affiliate/Partner em direto e reautenticacao)."));
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    public static async Task<(bool Ok, string Message)> UpdateChatSettingAsync(
        string clientId, string token, string broadcasterId, object body, string okMsg)
    {
        try
        {
            using var req = Req(HttpMethod.Patch,
                $"https://api.twitch.tv/helix/chat/settings?broadcaster_id={broadcasterId}&moderator_id={broadcasterId}",
                clientId, token);
            req.Content = JsonContent.Create(body);
            using var resp = await Http.SendAsync(req);
            return resp.IsSuccessStatusCode
                ? (true, okMsg)
                : (false, await FormatTwitchErrorAsync(resp, "Falha ao alterar modo de chat."));
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    public static async Task<(bool Ok, string Message)> SendAnnouncementAsync(
        string clientId, string token, string broadcasterId, string message, string color = "purple")
    {
        if (string.IsNullOrWhiteSpace(message))
            return (false, "Escreve primeiro o texto do anuncio.");

        try
        {
            using var req = Req(HttpMethod.Post,
                $"https://api.twitch.tv/helix/chat/announcements?broadcaster_id={broadcasterId}&moderator_id={broadcasterId}",
                clientId, token);
            req.Content = JsonContent.Create(new { message = message.Trim(), color });
            using var resp = await Http.SendAsync(req);
            return resp.IsSuccessStatusCode
                ? (true, "Anuncio destacado enviado no chat da Twitch!")
                : (false, await FormatTwitchErrorAsync(resp, "Falha ao enviar anuncio no chat."));
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    public static async Task<(bool Ok, string Message)> SendShoutoutAsync(
        string clientId, string token, string broadcasterId, string targetChannel)
    {
        var (found, targetId, targetName) = await ResolveUserAsync(clientId, token, targetChannel);
        if (!found) return (false, $"Canal '{targetChannel}' nao encontrado na Twitch.");

        try
        {
            using var req = Req(HttpMethod.Post,
                $"https://api.twitch.tv/helix/chat/shoutouts?from_broadcaster_id={broadcasterId}&to_broadcaster_id={targetId}&moderator_id={broadcasterId}",
                clientId, token);
            using var resp = await Http.SendAsync(req);
            return resp.IsSuccessStatusCode
                ? (true, $"Shoutout enviado para {targetName}!")
                : (false, await FormatTwitchErrorAsync(resp, "Shoutout requer stream em direto (limite: 1 a cada 2 min)."));
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    public static async Task<(bool Ok, string Message)> StartRaidAsync(
        string clientId, string token, string broadcasterId, string targetChannel)
    {
        var (found, targetId, targetName) = await ResolveUserAsync(clientId, token, targetChannel);
        if (!found) return (false, $"Canal '{targetChannel}' nao encontrado na Twitch.");

        try
        {
            using var req = Req(HttpMethod.Post,
                $"https://api.twitch.tv/helix/raids?from_broadcaster_id={broadcasterId}&to_broadcaster_id={targetId}",
                clientId, token);
            using var resp = await Http.SendAsync(req);
            return resp.IsSuccessStatusCode
                ? (true, $"Raid iniciada para {targetName}! (Contagem de 90s ativa)")
                : (false, await FormatTwitchErrorAsync(resp, "Nao foi possivel iniciar a Raid."));
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    public static async Task<(bool Ok, string Message)> CancelRaidAsync(
        string clientId, string token, string broadcasterId)
    {
        try
        {
            using var req = Req(HttpMethod.Delete,
                $"https://api.twitch.tv/helix/raids?broadcaster_id={broadcasterId}", clientId, token);
            using var resp = await Http.SendAsync(req);
            return resp.IsSuccessStatusCode
                ? (true, "Raid cancelada.")
                : (false, await FormatTwitchErrorAsync(resp, "Nenhuma raid ativa para cancelar."));
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    // ==================== POLLS (SONDAGENS) ====================

    public static async Task<(bool Ok, PollInfo? Poll, string Error)> GetLatestPollAsync(
        string clientId, string token, string broadcasterId)
    {
        try
        {
            using var req = Req(HttpMethod.Get, $"https://api.twitch.tv/helix/polls?broadcaster_id={broadcasterId}&first=1", clientId, token);
            using var resp = await Http.SendAsync(req);
            if (!resp.IsSuccessStatusCode)
                return (false, null, await FormatTwitchErrorAsync(resp, "Erro ao consultar sondagens."));

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            var data = doc.RootElement.GetProperty("data");
            if (data.GetArrayLength() == 0) return (true, null, "");

            var p = data[0];
            var choices = new List<PollChoiceInfo>();
            if (p.TryGetProperty("choices", out var chArr))
            {
                foreach (var c in chArr.EnumerateArray())
                    choices.Add(new PollChoiceInfo(GetStr(c, "id"), GetStr(c, "title"), GetInt(c, "votes")));
            }
            return (true, new PollInfo(GetStr(p, "id"), GetStr(p, "title"), GetStr(p, "status"), choices), "");
        }
        catch (Exception ex) { return (false, null, ex.Message); }
    }

    public static async Task<(bool Ok, string Message)> CreatePollAsync(
        string clientId, string token, string broadcasterId, string title, IEnumerable<string> choices, int durationSeconds)
    {
        var cleanChoices = choices.Select(c => c.Trim()).Where(c => c.Length > 0).Take(5).ToArray();
        if (string.IsNullOrWhiteSpace(title) || cleanChoices.Length < 2)
            return (false, "Indica um titulo e pelo menos 2 opcoes (max. 5).");

        try
        {
            using var req = Req(HttpMethod.Post, "https://api.twitch.tv/helix/polls", clientId, token);
            req.Content = JsonContent.Create(new
            {
                broadcaster_id = broadcasterId,
                title = title.Trim(),
                choices = cleanChoices.Select(c => new { title = c }).ToArray(),
                duration = Math.Clamp(durationSeconds, 15, 1800)
            });
            using var resp = await Http.SendAsync(req);
            return resp.IsSuccessStatusCode
                ? (true, "Sondagem criada e ativa no chat!")
                : (false, await FormatTwitchErrorAsync(resp, "Falha ao criar sondagem (requer Affiliate/Partner)."));
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    public static async Task<(bool Ok, string Message)> EndPollAsync(
        string clientId, string token, string broadcasterId, string pollId, bool archive = false)
    {
        try
        {
            using var req = Req(HttpMethod.Patch, "https://api.twitch.tv/helix/polls", clientId, token);
            req.Content = JsonContent.Create(new
            {
                broadcaster_id = broadcasterId,
                id = pollId,
                status = archive ? "ARCHIVED" : "TERMINATED"
            });
            using var resp = await Http.SendAsync(req);
            return resp.IsSuccessStatusCode
                ? (true, archive ? "Sondagem cancelada/arquivada." : "Sondagem encerrada com resultados visiveis!")
                : (false, await FormatTwitchErrorAsync(resp, "Nao foi possivel encerrar a sondagem."));
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    // ==================== PREDICTIONS (PREVISOES) ====================

    public static async Task<(bool Ok, PredictionInfo? Prediction, string Error)> GetLatestPredictionAsync(
        string clientId, string token, string broadcasterId)
    {
        try
        {
            using var req = Req(HttpMethod.Get, $"https://api.twitch.tv/helix/predictions?broadcaster_id={broadcasterId}&first=1", clientId, token);
            using var resp = await Http.SendAsync(req);
            if (!resp.IsSuccessStatusCode)
                return (false, null, await FormatTwitchErrorAsync(resp, "Erro ao consultar previsoes."));

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            var data = doc.RootElement.GetProperty("data");
            if (data.GetArrayLength() == 0) return (true, null, "");

            var pr = data[0];
            var outcomes = new List<PredictionOutcomeInfo>();
            if (pr.TryGetProperty("outcomes", out var outArr))
            {
                foreach (var o in outArr.EnumerateArray())
                    outcomes.Add(new PredictionOutcomeInfo(
                        GetStr(o, "id"), GetStr(o, "title"),
                        GetInt(o, "users"), GetLong(o, "channel_points"), GetStr(o, "color")));
            }
            return (true, new PredictionInfo(GetStr(pr, "id"), GetStr(pr, "title"), GetStr(pr, "status"), outcomes), "");
        }
        catch (Exception ex) { return (false, null, ex.Message); }
    }

    public static async Task<(bool Ok, string Message)> CreatePredictionAsync(
        string clientId, string token, string broadcasterId, string title, IEnumerable<string> outcomes, int windowSeconds)
    {
        var clean = outcomes.Select(o => o.Trim()).Where(o => o.Length > 0).Take(10).ToArray();
        if (string.IsNullOrWhiteSpace(title) || clean.Length < 2)
            return (false, "Indica uma pergunta e pelo menos 2 resultados possiveis.");

        try
        {
            using var req = Req(HttpMethod.Post, "https://api.twitch.tv/helix/predictions", clientId, token);
            req.Content = JsonContent.Create(new
            {
                broadcaster_id = broadcasterId,
                title = title.Trim(),
                outcomes = clean.Select(o => new { title = o }).ToArray(),
                prediction_window = Math.Clamp(windowSeconds, 30, 1800)
            });
            using var resp = await Http.SendAsync(req);
            return resp.IsSuccessStatusCode
                ? (true, "Previsao lancada no chat!")
                : (false, await FormatTwitchErrorAsync(resp, "Falha ao lancar previsao (requer Affiliate/Partner)."));
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    public static async Task<(bool Ok, string Message)> UpdatePredictionAsync(
        string clientId, string token, string broadcasterId, string predictionId, string status, string? winningOutcomeId = null)
    {
        try
        {
            var body = new Dictionary<string, object>
            {
                ["broadcaster_id"] = broadcasterId,
                ["id"] = predictionId,
                ["status"] = status
            };
            if (!string.IsNullOrEmpty(winningOutcomeId))
                body["winning_outcome_id"] = winningOutcomeId;

            using var req = Req(HttpMethod.Patch, "https://api.twitch.tv/helix/predictions", clientId, token);
            req.Content = JsonContent.Create(body);
            using var resp = await Http.SendAsync(req);
            return resp.IsSuccessStatusCode
                ? (true, $"Previsao atualizada ({status}).")
                : (false, await FormatTwitchErrorAsync(resp, "Nao foi possivel atualizar a previsao."));
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    private static async Task<string> FormatTwitchErrorAsync(HttpResponseMessage resp, string fallback)
    {
        try
        {
            var raw = await resp.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(raw);
            if (doc.RootElement.TryGetProperty("message", out var m) && !string.IsNullOrWhiteSpace(m.GetString()))
                return $"Twitch ({(int)resp.StatusCode}): {m.GetString()}";
        }
        catch { }
        return $"{fallback} (HTTP {(int)resp.StatusCode})";
    }

    private static string GetStr(JsonElement el, string prop)
        => el.TryGetProperty(prop, out var p) && p.ValueKind == JsonValueKind.String ? (p.GetString() ?? "") : "";

    private static int GetInt(JsonElement el, string prop)
        => el.TryGetProperty(prop, out var p) && p.TryGetInt32(out int v) ? v : 0;

    private static long GetLong(JsonElement el, string prop)
        => el.TryGetProperty(prop, out var p) && p.TryGetInt64(out long v) ? v : 0;
}
