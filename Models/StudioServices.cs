using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Threading.Tasks;

namespace ASTStudio.Models;

public static class StudioServices
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(12) };

    public static string BuildTwitchLink(string channel)
    {
        var clean = (channel ?? string.Empty).Trim().TrimStart('@')
            .Replace("https://www.twitch.tv/", "", StringComparison.OrdinalIgnoreCase).Trim('/');
        return string.IsNullOrEmpty(clean) ? "https://www.twitch.tv" : $"https://www.twitch.tv/{clean}";
    }

    public static string BuildGoingLiveMessage(StudioConfig cfg)
    {
        var template = string.IsNullOrWhiteSpace(cfg.GoingLiveTemplate)
            ? "ESTAMOS EM DIRETO! {titulo} | {jogo} -> {link}"
            : cfg.GoingLiveTemplate;

        return template
            .Replace("{titulo}", cfg.CurrentTitle ?? string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("{jogo}", cfg.CurrentCategory ?? string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("{link}", BuildTwitchLink(cfg.TwitchChannel), StringComparison.OrdinalIgnoreCase);
    }

    public static async Task<(bool Ok, string Message)> SendGoingLiveDiscordAsync(StudioConfig cfg)
    {
        if (string.IsNullOrWhiteSpace(cfg.DiscordWebhookUrl))
            return (false, "Configura primeiro o URL do Webhook do Discord em Definicoes.");

        try
        {
            var link = BuildTwitchLink(cfg.TwitchChannel);
            var payload = new
            {
                username = "AST Studio",
                content = BuildGoingLiveMessage(cfg),
                embeds = new[]
                {
                    new
                    {
                        title = string.IsNullOrWhiteSpace(cfg.CurrentTitle) ? "Stream em Direto!" : cfg.CurrentTitle,
                        url = link,
                        color = 9520895,
                        fields = new[]
                        {
                            new { name = "Categoria / Jogo", value = string.IsNullOrWhiteSpace(cfg.CurrentCategory) ? "Geral" : cfg.CurrentCategory, inline = true },
                            new { name = "Canal", value = link, inline = true }
                        },
                        footer = new { text = "AST Studio • Going Live" },
                        timestamp = DateTime.UtcNow.ToString("O")
                    }
                }
            };

            using var resp = await Http.PostAsJsonAsync(cfg.DiscordWebhookUrl.Trim(), payload);
            return resp.IsSuccessStatusCode
                ? (true, "Anuncio Going Live enviado para o Discord!")
                : (false, $"Discord devolveu HTTP {(int)resp.StatusCode}. Verifica o Webhook.");
        }
        catch (Exception ex)
        {
            return (false, $"Erro ao enviar para o Discord: {ex.Message}");
        }
    }

    public static async Task<(bool Ok, string Message)> SendReportDiscordAsync(StudioConfig cfg, StreamSessionReport r)
    {
        if (string.IsNullOrWhiteSpace(cfg.DiscordWebhookUrl))
            return (false, "Configura primeiro o URL do Webhook do Discord em Definicoes.");

        try
        {
            var payload = new
            {
                username = "AST Studio • Relatorio",
                embeds = new[]
                {
                    new
                    {
                        title = $"Relatorio Pos-Stream: {(string.IsNullOrWhiteSpace(r.Title) ? "Sessao" : r.Title)}",
                        description = $"**Categoria:** {r.Category}\n**Duracao:** {(int)r.Duration.TotalHours}h {r.Duration.Minutes:D2}m",
                        color = 1096065,
                        fields = new[]
                        {
                            new { name = "Viewers (Pico / Media)", value = $"{r.PeakViewers:N0} / {r.AverageViewers:N0}", inline = true },
                            new { name = "Novos Follows", value = $"+{r.NewFollows:N0}", inline = true },
                            new { name = "Subs / Gift Subs", value = $"{r.NewSubs:N0} / {r.GiftSubs:N0}", inline = true },
                            new { name = "Bits / Raids", value = $"{r.BitsTotal:N0} Bits • {r.RaidsCount} Raid(s)", inline = true },
                            new { name = "Doacoes (SE/Manual)", value = $"{r.DonationsAmount:0.00} {r.Currency} ({r.Donations.Count})", inline = true },
                            new { name = "Marcadores", value = $"{r.Markers.Count}", inline = true }
                        },
                        footer = new { text = $"AST Studio v1.0 • {r.EndedAt:dd/MM/yyyy HH:mm}" }
                    }
                }
            };

            using var resp = await Http.PostAsJsonAsync(cfg.DiscordWebhookUrl.Trim(), payload);
            return resp.IsSuccessStatusCode
                ? (true, "Relatorio enviado para o Discord!")
                : (false, $"Discord devolveu HTTP {(int)resp.StatusCode}.");
        }
        catch (Exception ex)
        {
            return (false, $"Erro ao enviar relatorio: {ex.Message}");
        }
    }

    public static string ExportReportHtml(StreamSessionReport r, string channelName)
    {
        Directory.CreateDirectory(StudioStore.ReportsFolder);
        var fileName = $"Relatorio_{r.StartedAt:yyyyMMdd_HHmm}.html";
        var fullPath = Path.Combine(StudioStore.ReportsFolder, fileName);

        string chartSvg = BuildViewerCurveSvg(r);
        var donations = r.Donations ?? new();
        var markers = r.Markers ?? new();
        var samples = r.ViewerSamples ?? new();
        var clips = r.Clips ?? new();

        var donationsHtml = new StringBuilder();
        if (donations.Count == 0)
        {
            donationsHtml.Append("<p class='empty'>Sem doacoes registadas nesta sessao.</p>");
        }
        else
        {
            donationsHtml.Append("<table><thead><tr><th>Hora</th><th>Doador</th><th>Valor</th><th>Origem</th><th>Mensagem</th></tr></thead><tbody>");
            foreach (var d in donations)
            {
                donationsHtml.Append(
                    $"<tr><td>{d.Timestamp:HH:mm}</td><td><strong>{WebUtility.HtmlEncode(d.Donor)}</strong></td>" +
                    $"<td class='amber'>{d.Amount:0.00} {WebUtility.HtmlEncode(d.Currency)}</td>" +
                    $"<td>{WebUtility.HtmlEncode(d.Source)}</td>" +
                    $"<td>{WebUtility.HtmlEncode(d.Message)}</td></tr>");
            }
            donationsHtml.Append("</tbody></table>");
        }

        var clipsHtml = new StringBuilder();
        if (clips.Count == 0)
        {
            clipsHtml.Append("<p class='empty'>Sem clips guardados nesta sessao.</p>");
        }
        else
        {
            clipsHtml.Append("<ul class='markers'>");
            foreach (var c in clips)
            {
                string safeUrl = WebUtility.HtmlEncode(c.EditUrl);
                clipsHtml.Append($"<li><span class='ts'>{WebUtility.HtmlEncode(c.OffsetText)}</span> <strong>{WebUtility.HtmlEncode(c.Title)}</strong> — <a href='{safeUrl}' target='_blank' style='color:#A970FF'>{safeUrl}</a></li>");
            }
            clipsHtml.Append("</ul>");
        }

        var markersHtml = new StringBuilder();
        if (markers.Count == 0)
        {
            markersHtml.Append("<p class='empty'>Sem marcadores de edicao registados.</p>");
        }
        else
        {
            markersHtml.Append("<ul class='markers'>");
            foreach (var m in markers)
            {
                markersHtml.Append($"<li><span class='ts'>{WebUtility.HtmlEncode(m.OffsetText)}</span> {WebUtility.HtmlEncode(m.Note)}</li>");
            }
            markersHtml.Append("</ul>");
        }

        string html = $$"""
            <!DOCTYPE html>
            <html lang="pt-PT">
            <head>
              <meta charset="utf-8" />
              <title>AST Studio — Relatorio Pos-Stream</title>
              <style>
                * { box-sizing: border-box; }
                body { background:#0B0D12; color:#F1F5F9; font-family:'Segoe UI',system-ui,sans-serif; margin:0; padding:28px; }
                .wrap { max-width:920px; margin:0 auto; background:#141925; border:1px solid #232B3E; border-radius:14px; padding:30px; }
                .top { display:flex; justify-content:space-between; align-items:flex-start; gap:16px; }
                .badge { display:inline-block; background:#9146FF; color:#fff; font-size:11px; font-weight:700; letter-spacing:.06em; padding:4px 11px; border-radius:999px; }
                .print-btn { background:#1A2132; color:#F1F5F9; border:1px solid #9146FF; padding:8px 14px; border-radius:8px; cursor:pointer; font-weight:600; font-size:12px; }
                .print-btn:hover { background:#9146FF; }
                h1 { margin:12px 0 6px; font-size:25px; }
                .meta { color:#94A3B8; font-size:13.5px; margin-bottom:24px; }
                .grid { display:grid; grid-template-columns:repeat(3,1fr); gap:14px; margin-bottom:24px; }
                .card { background:#0F121A; border:1px solid #232B3E; border-radius:10px; padding:16px; }
                .label { color:#94A3B8; font-size:11px; text-transform:uppercase; letter-spacing:.06em; }
                .val { font-size:26px; font-weight:700; margin-top:6px; color:#F1F5F9; }
                .val.purple { color:#A970FF; } .val.green { color:#10B981; } .val.amber { color:#F59E0B; } .val.blue { color:#38BDF8; }
                .sub { color:#64748B; font-size:12px; margin-top:4px; }
                h3 { margin:24px 0 10px; font-size:15px; color:#E2E8F0; border-bottom:1px solid #232B3E; padding-bottom:6px; }
                .chart-box { background:#0B0D12; border:1px solid #232B3E; border-radius:10px; padding:12px; }
                table { width:100%; border-collapse:collapse; font-size:13px; background:#0F121A; border-radius:8px; overflow:hidden; }
                th, td { text-align:left; padding:10px 12px; border-bottom:1px solid #1E2638; }
                th { color:#94A3B8; font-size:11px; text-transform:uppercase; background:#0B0D12; }
                .amber { color:#F59E0B; font-weight:700; }
                .markers { list-style:none; padding:0; margin:0; }
                .markers li { background:#0F121A; border:1px solid #232B3E; border-radius:8px; padding:9px 12px; margin-bottom:6px; font-size:13px; }
                .ts { display:inline-block; background:#24193E; color:#C4B5FD; font-family:Consolas,monospace; padding:2px 7px; border-radius:4px; margin-right:8px; font-size:12px; }
                .empty { color:#64748B; font-size:13px; }
                .foot { margin-top:26px; padding-top:14px; border-top:1px solid #232B3E; color:#64748B; font-size:12px; display:flex; justify-content:space-between; }
                @media print {
                  body { background:#fff; color:#111; padding:0; }
                  .wrap { border:none; background:#fff; color:#111; }
                  .card, .chart-box, table, .markers li { background:#f8fafc; border-color:#cbd5e1; color:#0f172a; }
                  .print-btn { display:none; }
                }
              </style>
            </head>
            <body>
              <div class="wrap">
                <div class="top">
                  <div>
                    <span class="badge">AST STUDIO • RELATORIO POS-STREAM</span>
                    <h1>{{WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(r.Title) ? "Sessao de Stream" : r.Title)}}</h1>
                  </div>
                  <button class="print-btn" onclick="window.print()">Imprimir / Guardar PDF</button>
                </div>
                <div class="meta">
                  Canal: <strong>{{WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(channelName) ? "Streamer" : channelName)}}</strong> •
                  Categoria: <strong>{{WebUtility.HtmlEncode(r.Category)}}</strong> •
                  Data: {{r.StartedAt:dd/MM/yyyy HH:mm}} — {{r.EndedAt:HH:mm}} ({{(int)r.Duration.TotalHours}}h {{r.Duration.Minutes:D2}}m)
                </div>
                <div class="grid">
                  <div class="card"><div class="label">Pico / Media Viewers</div><div class="val purple">{{r.PeakViewers}} / {{r.AverageViewers}}</div><div class="sub">{{samples.Count}} amostras</div></div>
                  <div class="card"><div class="label">Novos Seguidores</div><div class="val blue">+{{r.NewFollows}}</div><div class="sub">Durante a transmissao</div></div>
                  <div class="card"><div class="label">Subs + Gift Subs</div><div class="val green">{{r.NewSubs + r.GiftSubs}}</div><div class="sub">{{r.NewSubs}} diretas • {{r.GiftSubs}} oferta</div></div>
                  <div class="card"><div class="label">Bits Recebidos</div><div class="val">{{r.BitsTotal}}</div><div class="sub">Cheers da comunidade</div></div>
                  <div class="card"><div class="label">Doacoes (StreamElements)</div><div class="val amber">{{r.DonationsAmount:0.00}} {{WebUtility.HtmlEncode(r.Currency)}}</div><div class="sub">{{donations.Count}} doacao(oes)</div></div>
                  <div class="card"><div class="label">Raids &amp; Marcadores</div><div class="val">{{r.RaidsCount}} / {{markers.Count}}</div><div class="sub">Raids recebidas • Timestamps</div></div>
                </div>
                <h3>Curva de Audiencia da Sessao</h3>
                <div class="chart-box">{{chartSvg}}</div>
                <h3>Doacoes Recebidas ({{donations.Count}})</h3>
                {{donationsHtml}}
                <h3>Clips Criados ({{clips.Count}})</h3>
                {{clipsHtml}}
                <h3>Marcadores de Edicao ({{markers.Count}})</h3>
                {{markersHtml}}
                <div class="foot">
                  <span>Gerado automaticamente pelo AST Studio v1.0</span>
                  <span>{{DateTime.Now:dd/MM/yyyy HH:mm}}</span>
                </div>
              </div>
            </body>
            </html>
            """;

        File.WriteAllText(fullPath, html, Encoding.UTF8);
        return fullPath;
    }

    private static string BuildViewerCurveSvg(StreamSessionReport r)
    {
        if (r.ViewerSamples == null || r.ViewerSamples.Count < 2)
            return "<p class='empty' style='margin:6px'>Sem amostras suficientes para desenhar a curva de audiencia.</p>";

        int w = 820, h = 150, padY = 14;
        int maxVal = Math.Max(5, r.ViewerSamples.Max());
        double stepX = w / (double)(r.ViewerSamples.Count - 1);

        var linePts = new StringBuilder();
        var areaPts = new StringBuilder($"0,{h} ");

        for (int i = 0; i < r.ViewerSamples.Count; i++)
        {
            double x = i * stepX;
            double y = padY + (h - padY * 2) * (1.0 - (r.ViewerSamples[i] / (double)maxVal));
            string pt = $"{x.ToString("0.0", CultureInfo.InvariantCulture)},{y.ToString("0.0", CultureInfo.InvariantCulture)} ";
            linePts.Append(pt);
            areaPts.Append(pt);
        }
        areaPts.Append($"{w},{h}");

        return $"""
            <svg viewBox="0 0 {w} {h}" width="100%" height="150" xmlns="http://www.w3.org/2000/svg">
              <defs>
                <linearGradient id="g" x1="0" y1="0" x2="0" y2="1">
                  <stop offset="0%" stop-color="#9146FF" stop-opacity="0.45"/>
                  <stop offset="100%" stop-color="#9146FF" stop-opacity="0.02"/>
                </linearGradient>
              </defs>
              <line x1="0" y1="40" x2="{w}" y2="40" stroke="#1E2638" stroke-width="1"/>
              <line x1="0" y1="90" x2="{w}" y2="90" stroke="#1E2638" stroke-width="1"/>
              <polygon points="{areaPts}" fill="url(#g)"/>
              <polyline points="{linePts}" fill="none" stroke="#A970FF" stroke-width="2.5" stroke-linejoin="round"/>
            </svg>
            """;
    }
}
