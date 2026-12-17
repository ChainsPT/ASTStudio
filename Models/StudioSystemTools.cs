using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace ASTStudio.Models;

public sealed record UpdateCheckResult(
    bool Ok,
    bool HasUpdate,
    string CurrentVersion,
    string LatestTag,
    string ReleaseUrl,
    string Message);

public static class StudioSystemTools
{
    private const string StartupRegKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupValueName = "ASTStudio";

    private static readonly HttpClient Http = CreateHttpClient();

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("ASTStudio-Updater/1.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    public static string GetCurrentAppVersion()
    {
        var v = Assembly.GetExecutingAssembly().GetName().Version;
        return v == null ? "1.0.0" : $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}";
    }

    // ==================== EXPORTACAO CSV ====================

    public static void ExportReportsCsv(IEnumerable<StreamSessionReport> reports, string outputPath)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Data Inicio;Data Fim;Duracao (min);Titulo;Categoria;Pico Viewers;Media Viewers;Novos Follows;Subs;Gift Subs;Bits;Raids;Doacoes;Moeda;Num Doacoes;Marcadores");

        foreach (var r in reports)
        {
            int mins = (int)Math.Round(r.Duration.TotalMinutes);
            int donCount = r.Donations?.Count ?? 0;
            int markCount = r.Markers?.Count ?? 0;

            string line = string.Join(";",
                CsvEsc(r.StartedAt.ToString("yyyy-MM-dd HH:mm")),
                CsvEsc(r.EndedAt.ToString("yyyy-MM-dd HH:mm")),
                mins.ToString(CultureInfo.InvariantCulture),
                CsvEsc(r.Title),
                CsvEsc(r.Category),
                r.PeakViewers.ToString(CultureInfo.InvariantCulture),
                r.AverageViewers.ToString(CultureInfo.InvariantCulture),
                r.NewFollows.ToString(CultureInfo.InvariantCulture),
                r.NewSubs.ToString(CultureInfo.InvariantCulture),
                r.GiftSubs.ToString(CultureInfo.InvariantCulture),
                r.BitsTotal.ToString(CultureInfo.InvariantCulture),
                r.RaidsCount.ToString(CultureInfo.InvariantCulture),
                r.DonationsAmount.ToString("0.00", CultureInfo.GetCultureInfo("pt-PT")),
                CsvEsc(r.Currency),
                donCount.ToString(CultureInfo.InvariantCulture),
                markCount.ToString(CultureInfo.InvariantCulture));

            sb.AppendLine(line);
        }

        File.WriteAllText(outputPath, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private static string CsvEsc(string? val)
    {
        string s = (val ?? string.Empty).Replace("\r", " ").Replace("\n", " ");
        return s.Contains(';') || s.Contains('"')
            ? $"\"{s.Replace("\"", "\"\"")}\""
            : s;
    }

    // ==================== BACKUP & RESTAURO (ZIP) ====================

    public static (bool Ok, string Message) CreateBackupZip(string destinationZipPath)
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"ASTStudio_Bkp_{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempDir);

            string[] jsonFiles = { "studio_config.json", "studio_pro_config.json", "blaster_config.json" };
            int copied = 0;

            foreach (var name in jsonFiles)
            {
                string src = Path.Combine(StudioStore.BaseFolder, name);
                if (File.Exists(src))
                {
                    File.Copy(src, Path.Combine(tempDir, name), overwrite: true);
                    copied++;
                }
            }

            if (Directory.Exists(StudioStore.ReportsFolder))
            {
                string dstReports = Path.Combine(tempDir, "Reports");
                Directory.CreateDirectory(dstReports);
                foreach (var htmlFile in Directory.GetFiles(StudioStore.ReportsFolder, "*.html"))
                {
                    File.Copy(htmlFile, Path.Combine(dstReports, Path.GetFileName(htmlFile)), overwrite: true);
                    copied++;
                }
            }

            if (File.Exists(destinationZipPath))
                File.Delete(destinationZipPath);

            ZipFile.CreateFromDirectory(tempDir, destinationZipPath, CompressionLevel.Optimal, includeBaseDirectory: false);
            return (true, $"Backup criado ({copied} ficheiro(s), sem cache WebView2).");
        }
        catch (Exception ex)
        {
            return (false, $"Erro ao criar backup: {ex.Message}");
        }
        finally
        {
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    public static (bool Ok, string Message) RestoreBackupZip(string sourceZipPath)
    {
        try
        {
            using var archive = ZipFile.OpenRead(sourceZipPath);
            bool hasMainConfig = archive.Entries.Any(e =>
                string.Equals(e.FullName, "studio_config.json", StringComparison.OrdinalIgnoreCase));

            if (!hasMainConfig)
                return (false, "Ficheiro invalido: este .zip nao contem studio_config.json do AST Studio.");

            string baseFull = Path.GetFullPath(StudioStore.BaseFolder);
            Directory.CreateDirectory(baseFull);
            Directory.CreateDirectory(StudioStore.ReportsFolder);

            int restored = 0;
            foreach (var entry in archive.Entries)
            {
                if (string.IsNullOrEmpty(entry.Name)) continue;

                string targetPath = Path.GetFullPath(Path.Combine(baseFull, entry.FullName));
                if (!targetPath.StartsWith(baseFull, StringComparison.OrdinalIgnoreCase))
                    continue;

                bool allowed =
                    entry.FullName.Equals("studio_config.json", StringComparison.OrdinalIgnoreCase) ||
                    entry.FullName.Equals("studio_pro_config.json", StringComparison.OrdinalIgnoreCase) ||
                    entry.FullName.Equals("blaster_config.json", StringComparison.OrdinalIgnoreCase) ||
                    (entry.FullName.StartsWith("Reports/", StringComparison.OrdinalIgnoreCase) ||
                     entry.FullName.StartsWith("Reports\\", StringComparison.OrdinalIgnoreCase));

                if (!allowed) continue;

                string? dir = Path.GetDirectoryName(targetPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                entry.ExtractToFile(targetPath, overwrite: true);
                restored++;
            }

            return (true, $"Backup restaurado com sucesso ({restored} ficheiro(s))!");
        }
        catch (Exception ex)
        {
            return (false, $"Erro ao restaurar backup: {ex.Message}");
        }
    }

    // ==================== ARRANQUE COM O WINDOWS ====================

    public static bool IsStartWithWindowsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(StartupRegKey, writable: false);
            return key?.GetValue(StartupValueName) is string s && !string.IsNullOrWhiteSpace(s);
        }
        catch { return false; }
    }

    public static (bool Ok, string Message) SetStartWithWindows(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(StartupRegKey, writable: true);
            if (key == null)
                return (false, "Nao foi possivel aceder ao Registo do Windows.");

            if (!enabled)
            {
                key.DeleteValue(StartupValueName, throwOnMissingValue: false);
                return (true, "Arranque automatico com o Windows desativado.");
            }

            string appHost = Path.Combine(AppContext.BaseDirectory, "ASTStudio.exe");
            string exePath = File.Exists(appHost) ? appHost : (Environment.ProcessPath ?? string.Empty);

            if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
                return (false, "Executavel ASTStudio.exe nao encontrado.");

            key.SetValue(StartupValueName, $"\"{exePath}\" --minimized");
            return (true, "Arranque automatico ativado (abre minimizado na bandeja).");
        }
        catch (Exception ex)
        {
            return (false, $"Erro ao configurar arranque: {ex.Message}");
        }
    }

    // ==================== VERIFICADOR DE ATUALIZACOES GITHUB ====================

    public static async Task<UpdateCheckResult> CheckGitHubUpdateAsync(string repoSlug)
    {
        string current = GetCurrentAppVersion();
        string slug = (repoSlug ?? string.Empty).Trim().Trim('/');
        if (string.IsNullOrWhiteSpace(slug) || !slug.Contains('/'))
            return new UpdateCheckResult(false, false, current, "", "", "Indica o repositorio no formato Utilizador/Repositorio.");

        try
        {
            using var resp = await Http.GetAsync($"https://api.github.com/repos/{slug}/releases/latest");
            if ((int)resp.StatusCode == 404)
                return new UpdateCheckResult(true, false, current, "", $"https://github.com/{slug}/releases",
                    $"Sem releases publicadas ainda em {slug} (versao local: v{current}).");

            if (!resp.IsSuccessStatusCode)
                return new UpdateCheckResult(false, false, current, "", "", $"GitHub devolveu HTTP {(int)resp.StatusCode}.");

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            var root = doc.RootElement;
            string tag = root.TryGetProperty("tag_name", out var t) ? (t.GetString() ?? "") : "";
            string url = root.TryGetProperty("html_url", out var u) ? (u.GetString() ?? $"https://github.com/{slug}/releases") : $"https://github.com/{slug}/releases";

            string cleanLatest = tag.TrimStart('v', 'V').Split('-')[0];
            bool hasUpdate = Version.TryParse(cleanLatest, out var latestVer) &&
                             Version.TryParse(current, out var curVer) &&
                             latestVer > curVer;

            string msg = hasUpdate
                ? $"Nova versao disponivel: {tag} (tens v{current})!"
                : $"AST Studio atualizado (v{current} — ultima release: {tag}).";

            return new UpdateCheckResult(true, hasUpdate, current, tag, url, msg);
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult(false, false, current, "", "", $"Erro ao verificar atualizacoes: {ex.Message}");
        }
    }
}
