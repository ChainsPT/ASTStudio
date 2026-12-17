using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace ASTStudio.Models;

public class ChecklistItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Text { get; set; } = string.Empty;
    public bool IsDone { get; set; }
}

public class RunOfShowSegment
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = string.Empty;
    public int DurationMinutes { get; set; } = 15;
    public string LinkUrl { get; set; } = string.Empty;
    public bool IsCompleted { get; set; }
}

public class ContentIdea
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Text { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class StreamMarker
{
    public string OffsetText { get; set; } = "00:00:00";
    public string Note { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class DonationEntry
{
    public string Donor { get; set; } = "Anonimo";
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "EUR";
    public string Message { get; set; } = string.Empty;
    public string Source { get; set; } = "StreamElements";
    public DateTime Timestamp { get; set; } = DateTime.Now;
}

public class StreamClipEntry
{
    public string Title { get; set; } = "Clip da Live";
    public string EditUrl { get; set; } = string.Empty;
    public string OffsetText { get; set; } = "00:00:00";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class StreamSessionReport
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public DateTime StartedAt { get; set; } = DateTime.Now;
    public DateTime EndedAt { get; set; } = DateTime.Now;
    public string Title { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public int PeakViewers { get; set; }
    public int AverageViewers { get; set; }
    public int NewFollows { get; set; }
    public int NewSubs { get; set; }
    public int GiftSubs { get; set; }
    public int BitsTotal { get; set; }
    public int RaidsCount { get; set; }
    public decimal DonationsAmount { get; set; }
    public string Currency { get; set; } = "EUR";
    public List<int> ViewerSamples { get; set; } = new();
    public List<DonationEntry> Donations { get; set; } = new();
    public List<StreamMarker> Markers { get; set; } = new();
    public List<StreamClipEntry> Clips { get; set; } = new();

    public TimeSpan Duration => EndedAt > StartedAt ? EndedAt - StartedAt : TimeSpan.Zero;
}

public class StudioConfig
{
    public string TwitchChannel { get; set; } = string.Empty;
    public string CurrentTitle { get; set; } = "Live de hoje — Vem conversar!";
    public string CurrentCategory { get; set; } = "Just Chatting";
    public string CurrentTags { get; set; } = "Portugues, Portugal, Comunidade";
    public string GoingLiveTemplate { get; set; } = "ESTAMOS EM DIRETO! {titulo} | A jogar {jogo} -> {link}";
    public string DiscordWebhookUrl { get; set; } = string.Empty;

    // Twitch Live API + EventSub
    public string TwitchClientId { get; set; } = string.Empty;
    public string TwitchAccessToken { get; set; } = string.Empty;
    public string TwitchUserId { get; set; } = string.Empty;
    public string TwitchLogin { get; set; } = string.Empty;

    // OBS WebSocket v5
    public string ObsWebSocketUrl { get; set; } = "ws://127.0.0.1:4455";
    public string ObsPassword { get; set; } = string.Empty;
    public bool AutoConnectOnStartup { get; set; } = true;

    // StreamElements + Automacao Pos-Stream
    public string StreamElementsChannelId { get; set; } = string.Empty;
    public string StreamElementsJwtToken { get; set; } = string.Empty;
    public string DefaultCurrency { get; set; } = "EUR";
    public bool AutoExportReportHtml { get; set; } = true;
    public bool AutoSendReportToDiscord { get; set; }
    public bool MinimizeToTray { get; set; } = true;
    public bool CloseToTray { get; set; }

    public string QuickNotes { get; set; } = string.Empty;
    public List<ChecklistItem> PreLiveChecklist { get; set; } = new();
    public List<RunOfShowSegment> RunOfShow { get; set; } = new();
    public List<ContentIdea> Ideas { get; set; } = new();
    public List<StreamSessionReport> Reports { get; set; } = new();

    public bool IsTwitchAuthenticated =>
        !string.IsNullOrWhiteSpace(TwitchClientId) &&
        !string.IsNullOrWhiteSpace(TwitchAccessToken);

    public bool IsStreamElementsConfigured =>
        !string.IsNullOrWhiteSpace(StreamElementsJwtToken);
}

public static class StudioStore
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    public static string BaseFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ASTStudio");

    public static string WebViewFolder => Path.Combine(BaseFolder, "WebViewData");
    public static string ReportsFolder => Path.Combine(BaseFolder, "Reports");
    public static string ConfigPath => Path.Combine(BaseFolder, "studio_config.json");

    public static StudioConfig Load()
    {
        Directory.CreateDirectory(BaseFolder);
        Directory.CreateDirectory(ReportsFolder);

        StudioConfig cfg = new();
        if (File.Exists(ConfigPath))
        {
            try
            {
                var loaded = JsonSerializer.Deserialize<StudioConfig>(File.ReadAllText(ConfigPath));
                if (loaded != null) cfg = loaded;
            }
            catch
            {
                cfg = new StudioConfig();
            }
        }

        cfg.PreLiveChecklist ??= new();
        cfg.RunOfShow ??= new();
        cfg.Ideas ??= new();
        cfg.Reports ??= new();
        if (string.IsNullOrWhiteSpace(cfg.DefaultCurrency)) cfg.DefaultCurrency = "EUR";

        foreach (var r in cfg.Reports)
        {
            r.Donations ??= new();
            r.Markers ??= new();
            r.Clips ??= new();
            r.ViewerSamples ??= new();
        }

        if (cfg.PreLiveChecklist.Count == 0)
        {
            cfg.PreLiveChecklist.AddRange(new[]
            {
                new ChecklistItem { Text = "Confirmar microfone e niveis de audio no OBS" },
                new ChecklistItem { Text = "Atualizar titulo, categoria e tags da stream" },
                new ChecklistItem { Text = "Testar alertas da StreamElements e overlay" },
                new ChecklistItem { Text = "Publicar aviso Going Live no Discord e redes" },
                new ChecklistItem { Text = "Ter agua pronta e fechar apps desnecessarias" }
            });
        }

        if (cfg.RunOfShow.Count == 0)
        {
            cfg.RunOfShow.AddRange(new[]
            {
                new RunOfShowSegment { Title = "Just Chatting + Noticias / Conversa inicial", DurationMinutes = 20 },
                new RunOfShowSegment { Title = "Jogo principal / Conteudo da sessao", DurationMinutes = 120 },
                new RunOfShowSegment { Title = "Raid final + despedida da comunidade", DurationMinutes = 10 }
            });
        }

        Save(cfg);
        return cfg;
    }

    public static void Save(StudioConfig cfg)
    {
        try
        {
            Directory.CreateDirectory(BaseFolder);
            File.WriteAllText(ConfigPath, JsonSerializer.Serialize(cfg, JsonOpts));
        }
        catch { }
    }
}

