using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ASTStudio.Models;

public class BlasterConfig
{
    public bool SendDiscord { get; set; } = true;
    public bool AttachBannerToDiscord { get; set; } = true;
    public string DiscordPing { get; set; } = "@everyone";
    public string ExtraDiscordWebhooks { get; set; } = string.Empty;

    public bool SendBluesky { get; set; }
    public string BlueskyHandle { get; set; } = string.Empty;
    public string BlueskyAppPassword { get; set; } = string.Empty;

    public bool SendTelegram { get; set; }
    public string TelegramBotToken { get; set; } = string.Empty;
    public string TelegramChatId { get; set; } = string.Empty;

    public bool OpenX { get; set; } = true;
    public bool OpenThreads { get; set; }
    public bool PrepInstagram { get; set; } = true;
    public bool PrepTikTok { get; set; }
    public bool PrepYouTube { get; set; }
}

public sealed record BlasterResult(string Platform, bool Success, string Detail);

public static class GoingLiveBlaster
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    public static string ConfigPath => Path.Combine(StudioStore.BaseFolder, "blaster_config.json");
    public static string BannersFolder => Path.Combine(StudioStore.BaseFolder, "Banners");

    public static BlasterConfig LoadConfig()
    {
        Directory.CreateDirectory(StudioStore.BaseFolder);
        Directory.CreateDirectory(BannersFolder);

        if (File.Exists(ConfigPath))
        {
            try
            {
                var loaded = JsonSerializer.Deserialize<BlasterConfig>(File.ReadAllText(ConfigPath));
                if (loaded != null) return loaded;
            }
            catch { }
        }
        return new BlasterConfig();
    }

    public static void SaveConfig(BlasterConfig cfg)
    {
        try
        {
            Directory.CreateDirectory(StudioStore.BaseFolder);
            File.WriteAllText(ConfigPath, JsonSerializer.Serialize(cfg, JsonOpts));
        }
        catch { }
    }

    public static (string PostBannerPath, string StoryBannerPath) GenerateLiveBanners(StudioConfig studio)
    {
        Directory.CreateDirectory(BannersFolder);
        string postPath = Path.Combine(BannersFolder, "GoingLive_Post_1280x720.png");
        string storyPath = Path.Combine(BannersFolder, "GoingLive_Story_1080x1920.png");

        string channel = string.IsNullOrWhiteSpace(studio.TwitchChannel)
            ? "AST STUDIO"
            : studio.TwitchChannel.Trim().TrimStart('@').ToUpperInvariant();
        string title = string.IsNullOrWhiteSpace(studio.CurrentTitle) ? "LIVE A COMECAR AGORA!" : studio.CurrentTitle.Trim();
        string game = string.IsNullOrWhiteSpace(studio.CurrentCategory) ? "Just Chatting" : studio.CurrentCategory.Trim();
        string link = StudioServices.BuildTwitchLink(studio.TwitchChannel);

        RenderBannerPng(1280, 720, channel, title, game, link, isStory: false, postPath);
        RenderBannerPng(1080, 1920, channel, title, game, link, isStory: true, storyPath);

        return (postPath, storyPath);
    }

    private static void RenderBannerPng(int w, int h, string channel, string title, string game, string link, bool isStory, string outputPath)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            var bgGrad = new LinearGradientBrush(
                Color.FromRgb(11, 13, 18),
                Color.FromRgb(26, 17, 46),
                new Point(0, 0), new Point(1, 1));
            dc.DrawRectangle(bgGrad, null, new Rect(0, 0, w, h));

            // Barra lateral/superior Twitch Violet
            var violetBrush = new SolidColorBrush(Color.FromRgb(145, 70, 255));
            dc.DrawRectangle(violetBrush, null, isStory ? new Rect(0, 0, w, 18) : new Rect(0, 0, 18, h));

            // Moldura interior
            double pad = isStory ? 72 : 68;
            var cardBrush = new SolidColorBrush(Color.FromArgb(215, 20, 25, 37));
            var borderPen = new Pen(new SolidColorBrush(Color.FromRgb(64, 48, 108)), 2.5);
            dc.DrawRoundedRectangle(cardBrush, borderPen, new Rect(pad, pad, w - pad * 2, h - pad * 2), 24, 24);

            double x = pad + (isStory ? 54 : 60);
            double maxW = w - (x * 2);
            double y = pad + (isStory ? 110 : 62);

            // Badge LIVE
            var liveBrush = new SolidColorBrush(Color.FromRgb(239, 68, 68));
            dc.DrawRoundedRectangle(liveBrush, null, new Rect(x, y, isStory ? 260 : 210, isStory ? 58 : 46), 12, 12);
            DrawText(dc, "●  EM DIRETO", x + 22, y + (isStory ? 11 : 8), isStory ? 28 : 22, FontWeights.Bold, Brushes.White, 240, 50);

            y += isStory ? 130 : 88;
            DrawText(dc, channel, x, y, isStory ? 44 : 30, FontWeights.Bold, new SolidColorBrush(Color.FromRgb(169, 112, 255)), maxW, 80);

            y += isStory ? 95 : 58;
            DrawText(dc, title, x, y, isStory ? 66 : 52, FontWeights.Bold, new SolidColorBrush(Color.FromRgb(241, 245, 249)), maxW, isStory ? 440 : 210);

            double gameY = isStory ? (h - pad - 420) : (h - pad - 180);
            DrawText(dc, $"CATEGORIA / JOGO:  {game.ToUpperInvariant()}", x, gameY, isStory ? 30 : 22, FontWeights.SemiBold, new SolidColorBrush(Color.FromRgb(16, 185, 129)), maxW, 60);

            double linkY = isStory ? (h - pad - 240) : (h - pad - 110);
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(145, 70, 255)), null, new Rect(x, linkY, maxW, isStory ? 92 : 64), 14, 14);
            DrawText(dc, link.Replace("https://", ""), x + 28, linkY + (isStory ? 22 : 16), isStory ? 34 : 25, FontWeights.Bold, Brushes.White, maxW - 56, 60);
        }

        var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(visual);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(rtb));
        using var fs = File.Create(outputPath);
        encoder.Save(fs);
    }

    private static void DrawText(DrawingContext dc, string text, double x, double y, double size, FontWeight weight, Brush brush, double maxW, double maxH)
    {
        var ft = new FormattedText(
            text,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, weight, FontStretches.Normal),
            size,
            brush,
            1.0)
        {
            MaxTextWidth = maxW,
            MaxTextHeight = maxH,
            Trimming = TextTrimming.CharacterEllipsis
        };
        dc.DrawText(ft, new Point(x, y));
    }

    public static async Task<BlasterResult> SendDiscordAsync(StudioConfig studio, BlasterConfig blaster, string message, string? bannerPath)
    {
        var urls = new List<string>();
        if (!string.IsNullOrWhiteSpace(studio.DiscordWebhookUrl))
            urls.Add(studio.DiscordWebhookUrl.Trim());

        if (!string.IsNullOrWhiteSpace(blaster.ExtraDiscordWebhooks))
        {
            urls.AddRange(blaster.ExtraDiscordWebhooks
                .Split(new[] { '\r', '\n', ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(u => u.Trim())
                .Where(u => u.StartsWith("http", StringComparison.OrdinalIgnoreCase)));
        }

        urls = urls.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (urls.Count == 0)
            return new BlasterResult("Discord", false, "Sem Webhook configurado em Definicoes.");

        string contentText = string.IsNullOrWhiteSpace(blaster.DiscordPing)
            ? message
            : $"{blaster.DiscordPing.Trim()} {message}";

        string link = StudioServices.BuildTwitchLink(studio.TwitchChannel);
        bool attachImg = blaster.AttachBannerToDiscord && !string.IsNullOrEmpty(bannerPath) && File.Exists(bannerPath);
        byte[]? pngBytes = attachImg ? await File.ReadAllBytesAsync(bannerPath!) : null;

        var embed = new Dictionary<string, object>
        {
            ["title"] = string.IsNullOrWhiteSpace(studio.CurrentTitle) ? "Estamos em Direto!" : studio.CurrentTitle,
            ["url"] = link,
            ["color"] = 9520895,
            ["fields"] = new[]
            {
                new { name = "Categoria / Jogo", value = string.IsNullOrWhiteSpace(studio.CurrentCategory) ? "Geral" : studio.CurrentCategory, inline = true },
                new { name = "Assistir agora", value = link, inline = true }
            },
            ["footer"] = new { text = "AST Studio • Going Live Blaster" },
            ["timestamp"] = DateTime.UtcNow.ToString("O")
        };

        if (pngBytes != null)
            embed["image"] = new { url = "attachment://live_banner.png" };

        var payload = new { username = "AST Studio", content = contentText, embeds = new[] { embed } };
        string json = JsonSerializer.Serialize(payload);

        int sent = 0;
        string? lastErr = null;
        foreach (var url in urls)
        {
            try
            {
                HttpResponseMessage resp;
                if (pngBytes != null)
                {
                    using var form = new MultipartFormDataContent();
                    form.Add(new StringContent(json, Encoding.UTF8, "application/json"), "payload_json");
                    var imgPart = new ByteArrayContent(pngBytes);
                    imgPart.Headers.ContentType = new MediaTypeHeaderValue("image/png");
                    form.Add(imgPart, "files[0]", "live_banner.png");
                    resp = await Http.PostAsync(url, form);
                }
                else
                {
                    using var content = new StringContent(json, Encoding.UTF8, "application/json");
                    resp = await Http.PostAsync(url, content);
                }

                using (resp)
                {
                    if (resp.IsSuccessStatusCode) sent++;
                    else lastErr = $"HTTP {(int)resp.StatusCode}";
                }
            }
            catch (Exception ex) { lastErr = ex.Message; }
        }

        return sent == urls.Count
            ? new BlasterResult("Discord", true, $"Enviado para {sent} canal(is) Discord{(pngBytes != null ? " com banner" : "")}.")
            : new BlasterResult("Discord", false, $"Enviado para {sent}/{urls.Count} ({lastErr}).");
    }

    private sealed class BskySession
    {
        [JsonPropertyName("accessJwt")] public string AccessJwt { get; set; } = string.Empty;
        [JsonPropertyName("did")] public string Did { get; set; } = string.Empty;
    }

    public static async Task<BlasterResult> SendBlueskyAsync(BlasterConfig blaster, string message, string link)
    {
        if (string.IsNullOrWhiteSpace(blaster.BlueskyHandle) || string.IsNullOrWhiteSpace(blaster.BlueskyAppPassword))
            return new BlasterResult("Bluesky", false, "Preenche o Handle e a App Password do Bluesky.");

        try
        {
            using var loginResp = await Http.PostAsJsonAsync("https://bsky.social/xrpc/com.atproto.server.createSession", new
            {
                identifier = blaster.BlueskyHandle.Trim().TrimStart('@'),
                password = blaster.BlueskyAppPassword.Trim()
            });

            if (!loginResp.IsSuccessStatusCode)
                return new BlasterResult("Bluesky", false, $"Login recusado (HTTP {(int)loginResp.StatusCode}).");

            var session = await loginResp.Content.ReadFromJsonAsync<BskySession>();
            if (session == null || string.IsNullOrEmpty(session.AccessJwt))
                return new BlasterResult("Bluesky", false, "Sessao Bluesky invalida.");

            var record = new Dictionary<string, object>
            {
                ["$type"] = "app.bsky.feed.post",
                ["text"] = message,
                ["createdAt"] = DateTime.UtcNow.ToString("O")
            };

            int idx = message.IndexOf(link, StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                int start = Encoding.UTF8.GetByteCount(message.Substring(0, idx));
                int end = start + Encoding.UTF8.GetByteCount(link);
                record["facets"] = new[]
                {
                    new
                    {
                        index = new { byteStart = start, byteEnd = end },
                        features = new[] { new Dictionary<string, object> { ["$type"] = "app.bsky.richtext.facet#link", ["uri"] = link } }
                    }
                };
            }

            using var req = new HttpRequestMessage(HttpMethod.Post, "https://bsky.social/xrpc/com.atproto.repo.createRecord");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessJwt);
            req.Content = JsonContent.Create(new { repo = session.Did, collection = "app.bsky.feed.post", record });

            using var postResp = await Http.SendAsync(req);
            return postResp.IsSuccessStatusCode
                ? new BlasterResult("Bluesky", true, "Publicacao enviada no Bluesky!")
                : new BlasterResult("Bluesky", false, $"Erro ao publicar (HTTP {(int)postResp.StatusCode}).");
        }
        catch (Exception ex)
        {
            return new BlasterResult("Bluesky", false, ex.Message);
        }
    }

    public static async Task<BlasterResult> SendTelegramAsync(BlasterConfig blaster, string message)
    {
        if (string.IsNullOrWhiteSpace(blaster.TelegramBotToken) || string.IsNullOrWhiteSpace(blaster.TelegramChatId))
            return new BlasterResult("Telegram", false, "Preenche o Bot Token e o Chat ID do Telegram.");

        try
        {
            var url = $"https://api.telegram.org/bot{blaster.TelegramBotToken.Trim()}/sendMessage";
            using var resp = await Http.PostAsJsonAsync(url, new
            {
                chat_id = blaster.TelegramChatId.Trim(),
                text = message,
                disable_web_page_preview = false
            });

            return resp.IsSuccessStatusCode
                ? new BlasterResult("Telegram", true, "Notificacao enviada no Telegram!")
                : new BlasterResult("Telegram", false, $"Telegram devolveu HTTP {(int)resp.StatusCode}.");
        }
        catch (Exception ex)
        {
            return new BlasterResult("Telegram", false, ex.Message);
        }
    }
}
