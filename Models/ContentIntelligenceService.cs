using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ASTStudio.Models;

public sealed record CategoryPerformanceStat(
    string Category,
    int SessionsCount,
    double TotalHours,
    double AverageViewers,
    int PeakViewers,
    double FollowsPerHour,
    int TotalSubsAndGifts,
    decimal TotalDonations,
    string Currency);

public static class ContentIntelligenceService
{
    public static List<CategoryPerformanceStat> ComputeCategoryAnalytics(
        IEnumerable<StreamSessionReport> reports,
        string defaultCurrency = "EUR")
    {
        return reports
            .GroupBy(r => string.IsNullOrWhiteSpace(r.Category) ? "Sem Categoria" : r.Category.Trim(),
                     StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var list = g.ToList();
                double totalHours = list.Sum(x => Math.Max(0.0, x.Duration.TotalHours));
                double avgViewers = list.Average(x => x.AverageViewers > 0 ? x.AverageViewers : x.PeakViewers);
                int peak = list.Max(x => x.PeakViewers);
                int follows = list.Sum(x => x.NewFollows);
                double followsPerHour = totalHours >= 0.08 ? follows / totalHours : follows;
                int subs = list.Sum(x => x.NewSubs + x.GiftSubs);
                decimal donations = list.Sum(x => x.DonationsAmount);
                string curr = list.Select(x => x.Currency).FirstOrDefault(c => !string.IsNullOrWhiteSpace(c)) ?? defaultCurrency;

                return new CategoryPerformanceStat(
                    Category: list[0].Category is { Length: > 0 } cName ? cName.Trim() : "Sem Categoria",
                    SessionsCount: list.Count,
                    TotalHours: totalHours,
                    AverageViewers: avgViewers,
                    PeakViewers: peak,
                    FollowsPerHour: followsPerHour,
                    TotalSubsAndGifts: subs,
                    TotalDonations: donations,
                    Currency: curr);
            })
            .OrderByDescending(s => s.AverageViewers)
            .ThenByDescending(s => s.PeakViewers)
            .ThenByDescending(s => s.SessionsCount)
            .ToList();
    }

    public static string BuildYouTubeChapters(StreamSessionReport report)
    {
        var markers = report.Markers ?? new();
        bool useHours = report.Duration.TotalHours >= 1.0;

        var parsed = markers
            .Select(m => (Offset: ParseOffset(m.OffsetText), Note: CleanChapterLabel(m.Note)))
            .OrderBy(x => x.Offset)
            .ToList();

        if (parsed.Any(x => x.Offset.TotalHours >= 1.0))
            useHours = true;

        var lines = new List<string>();
        bool hasZero = parsed.Count > 0 && parsed[0].Offset.TotalSeconds < 10;
        if (!hasZero)
        {
            string introTitle = string.IsNullOrWhiteSpace(report.Category)
                ? "Inicio da Live"
                : $"Inicio da Live ({report.Category.Trim()})";
            lines.Add($"{FormatChapterTime(TimeSpan.Zero, useHours)} {introTitle}");
        }

        TimeSpan lastTs = TimeSpan.FromSeconds(-1);
        foreach (var item in parsed)
        {
            var ts = item.Offset;
            if (ts <= lastTs) ts = lastTs.Add(TimeSpan.FromSeconds(1));
            lastTs = ts;
            lines.Add($"{FormatChapterTime(ts, useHours)} {item.Note}");
        }

        return string.Join(Environment.NewLine, lines);
    }

    public static string BuildYouTubeDescription(StreamSessionReport report, string twitchChannel)
    {
        string link = StudioServices.BuildTwitchLink(twitchChannel);
        string title = string.IsNullOrWhiteSpace(report.Title) ? "VOD da Stream" : report.Title.Trim();
        string cat = string.IsNullOrWhiteSpace(report.Category) ? "Geral" : report.Category.Trim();

        var sb = new StringBuilder();
        sb.AppendLine(title);
        sb.AppendLine($"Categoria: {cat} | Gravado em direto em {report.StartedAt:dd/MM/yyyy}");
        sb.AppendLine($"Acompanha as lives na Twitch: {link}");
        sb.AppendLine();
        sb.AppendLine("CAPITULOS:");
        sb.AppendLine(BuildYouTubeChapters(report));

        var clips = report.Clips ?? new();
        if (clips.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("CLIPS EM DESTAQUE:");
            foreach (var c in clips)
                sb.AppendLine($"- [{c.OffsetText}] {c.Title}: {c.EditUrl}");
        }

        return sb.ToString().TrimEnd();
    }

    private static TimeSpan ParseOffset(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return TimeSpan.Zero;
        if (TimeSpan.TryParseExact(raw.Trim(), new[] { @"hh\:mm\:ss", @"h\:mm\:ss", @"mm\:ss", @"m\:ss" }, CultureInfo.InvariantCulture, out var ts))
            return ts < TimeSpan.Zero ? TimeSpan.Zero : ts;
        if (TimeSpan.TryParse(raw.Trim(), CultureInfo.InvariantCulture, out var gen))
            return gen < TimeSpan.Zero ? TimeSpan.Zero : gen;
        return TimeSpan.Zero;
    }

    private static string FormatChapterTime(TimeSpan ts, bool includeHours)
        => includeHours
            ? $"{(int)ts.TotalHours}:{ts.Minutes:D2}:{ts.Seconds:D2}"
            : $"{(int)ts.TotalMinutes:D2}:{ts.Seconds:D2}";

    private static string CleanChapterLabel(string? note)
    {
        string s = (note ?? string.Empty).Replace("\r", " ").Replace("\n", " ").Trim();
        return string.IsNullOrWhiteSpace(s) ? "Momento destacado" : s;
    }
}
