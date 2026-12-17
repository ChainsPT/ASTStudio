using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace ASTStudio.Models;

public class StreamPreset
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Tags { get; set; } = string.Empty;
    public string ObsScene { get; set; } = string.Empty;
}

public class StudioGoal
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = string.Empty;
    public string MetricType { get; set; } = "Subs"; // Subs, Follows, Donations
    public decimal CurrentValue { get; set; }
    public decimal TargetValue { get; set; } = 50;
}

public class SponsorBrief
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string BrandName { get; set; } = string.Empty;
    public string TalkingPoints { get; set; } = string.Empty;
    public string ChatCommandText { get; set; } = string.Empty;
    public int ReadSeconds { get; set; } = 60;
    public bool IsCompleted { get; set; }
}

public class WeeklyScheduleSlot
{
    public string DayName { get; set; } = string.Empty;
    public bool IsStreamDay { get; set; }
    public string TimeText { get; set; } = "21:00";
    public string GameOrTopic { get; set; } = "Just Chatting";
}

public class SoundboardPad
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public double Volume { get; set; } = 0.85;
    public string ColorHex { get; set; } = "#9146FF";
}

public class ChatTimerRule
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public int IntervalMinutes { get; set; } = 20;
    public string Color { get; set; } = "purple";
    public bool IsEnabled { get; set; } = true;
    public bool OnlyWhenLive { get; set; } = true;
}

public class StudioProConfig
{
    public string Language { get; set; } = "pt-PT";
    public bool HotkeysEnabled { get; set; } = true;
    public bool SoundAlertsEnabled { get; set; } = true;
    public bool ObsHealthAlertsEnabled { get; set; } = true;
    public double ObsCpuAlertThreshold { get; set; } = 85.0;
    public bool CompactModeEnabled { get; set; }
    public bool StartWithWindows { get; set; }
    public string GitHubRepoSlug { get; set; } = string.Empty;
    public bool RemoteEnabled { get; set; } = true;
    public int RemotePort { get; set; } = 8787;
    public string RemotePin { get; set; } = string.Empty;
    public string PanicSceneName { get; set; } = string.Empty;
    public string PanicMuteMicName { get; set; } = string.Empty;
    public bool PanicEnableEmoteOnly { get; set; } = true;
    public bool PanicSendChatAnnouncement { get; set; } = true;
    public string PanicChatMessage { get; set; } = "Pausa rapida! Voltamos ja dentro de momentos.";
    public bool WriteNowPlayingTxt { get; set; } = true;
    public string NowPlayingChatTemplate { get; set; } = "Agora a tocar: {titulo} — {artista}";
    public int SoundboardOutputDevice { get; set; } = -1;
    public double SoundboardMasterVolume { get; set; } = 0.85;
    public List<SoundboardPad> SoundboardPads { get; set; } = new();
    public bool ChatTimersEnabled { get; set; } = true;
    public List<ChatTimerRule> ChatTimers { get; set; } = new();

    public List<StreamPreset> Presets { get; set; } = new();
    public List<StudioGoal> Goals { get; set; } = new();
    public List<SponsorBrief> Sponsors { get; set; } = new();
    public List<WeeklyScheduleSlot> WeeklySchedule { get; set; } = new();
}

public static class StudioProStore
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };
    public static string ConfigPath => Path.Combine(StudioStore.BaseFolder, "studio_pro_config.json");

    public static StudioProConfig Load()
    {
        Directory.CreateDirectory(StudioStore.BaseFolder);
        StudioProConfig cfg = new();

        if (File.Exists(ConfigPath))
        {
            try
            {
                var loaded = JsonSerializer.Deserialize<StudioProConfig>(File.ReadAllText(ConfigPath));
                if (loaded != null) cfg = loaded;
            }
            catch { cfg = new StudioProConfig(); }
        }

        cfg.Presets ??= new();
        cfg.Goals ??= new();
        cfg.Sponsors ??= new();
        cfg.WeeklySchedule ??= new();
        cfg.SoundboardPads ??= new();
        cfg.ChatTimers ??= new();
        if (cfg.ChatTimers.Count == 0)
        {
            cfg.ChatTimers.AddRange(new[]
            {
                new ChatTimerRule
                {
                    Name = "Discord da Comunidade",
                    Message = "Junta-te ao nosso Discord para avisos de live, jogos e conversa com a comunidade!",
                    IntervalMinutes = 25,
                    Color = "purple",
                    IsEnabled = false,
                    OnlyWhenLive = true
                },
                new ChatTimerRule
                {
                    Name = "Redes Sociais",
                    Message = "Segue o canal nas redes sociais para clips, horarios semanais e novidades!",
                    IntervalMinutes = 35,
                    Color = "blue",
                    IsEnabled = false,
                    OnlyWhenLive = true
                }
            });
        }

        if (cfg.WeeklySchedule.Count == 0)
        {
            cfg.WeeklySchedule.AddRange(new[]
            {
                new WeeklyScheduleSlot { DayName = "Segunda", IsStreamDay = true, TimeText = "21:00", GameOrTopic = "Just Chatting + Jogo" },
                new WeeklyScheduleSlot { DayName = "Terca", IsStreamDay = false, TimeText = "Folga", GameOrTopic = "Descanso / Edicao" },
                new WeeklyScheduleSlot { DayName = "Quarta", IsStreamDay = true, TimeText = "21:00", GameOrTopic = "Sessao Principal" },
                new WeeklyScheduleSlot { DayName = "Quinta", IsStreamDay = false, TimeText = "Folga", GameOrTopic = "Descanso" },
                new WeeklyScheduleSlot { DayName = "Sexta", IsStreamDay = true, TimeText = "21:30", GameOrTopic = "Noite da Comunidade" },
                new WeeklyScheduleSlot { DayName = "Sabado", IsStreamDay = true, TimeText = "16:00", GameOrTopic = "Especial Fim de Semana" },
                new WeeklyScheduleSlot { DayName = "Domingo", IsStreamDay = false, TimeText = "Folga", GameOrTopic = "Planeamento" }
            });
        }

        if (cfg.Goals.Count == 0)
        {
            cfg.Goals.AddRange(new[]
            {
                new StudioGoal { Title = "Meta Mensal de Subs", MetricType = "Subs", CurrentValue = 0, TargetValue = 50 },
                new StudioGoal { Title = "Meta de Doacoes (Setup)", MetricType = "Donations", CurrentValue = 0, TargetValue = 100 }
            });
        }

        Save(cfg);
        return cfg;
    }

    public static void Save(StudioProConfig cfg)
    {
        try
        {
            Directory.CreateDirectory(StudioStore.BaseFolder);
            File.WriteAllText(ConfigPath, JsonSerializer.Serialize(cfg, JsonOpts));
        }
        catch { }
    }
}
