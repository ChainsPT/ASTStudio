using System;
using System.IO;
using System.Threading.Tasks;
using Windows.Media.Control;

namespace ASTStudio.Models;

public sealed record NowPlayingSnapshot(
    bool HasSession,
    bool IsPlaying,
    string Title,
    string Artist,
    string Album,
    string SourceApp);

public sealed class WindowsMediaService
{
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private string _lastTxtWritten = string.Empty;

    public static string NowPlayingTxtPath => Path.Combine(StudioStore.BaseFolder, "NowPlaying.txt");

    public async Task<NowPlayingSnapshot> GetCurrentAsync()
    {
        try
        {
            _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var session = _manager?.GetCurrentSession();
            if (session == null)
                return new NowPlayingSnapshot(false, false, "", "", "", "");

            var playback = session.GetPlaybackInfo();
            bool isPlaying = playback?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

            var props = await session.TryGetMediaPropertiesAsync();
            string title = props?.Title?.Trim() ?? string.Empty;
            string artist = props?.Artist?.Trim() ?? string.Empty;
            string album = props?.AlbumTitle?.Trim() ?? string.Empty;
            string app = FormatAppName(session.SourceAppUserModelId);

            return new NowPlayingSnapshot(
                HasSession: !string.IsNullOrWhiteSpace(title),
                IsPlaying: isPlaying && !string.IsNullOrWhiteSpace(title),
                Title: title,
                Artist: artist,
                Album: album,
                SourceApp: app);
        }
        catch
        {
            return new NowPlayingSnapshot(false, false, "", "", "", "");
        }
    }

    public void SyncNowPlayingTxt(NowPlayingSnapshot snap, bool enabled)
    {
        if (!enabled) return;

        string line = snap.IsPlaying
            ? (string.IsNullOrWhiteSpace(snap.Artist) ? snap.Title : $"{snap.Title} — {snap.Artist}")
            : string.Empty;

        if (string.Equals(line, _lastTxtWritten, StringComparison.Ordinal))
            return;

        _lastTxtWritten = line;
        try
        {
            Directory.CreateDirectory(StudioStore.BaseFolder);
            File.WriteAllText(NowPlayingTxtPath, line);
        }
        catch { }
    }

    public async Task<bool> TogglePlayPauseAsync()
    {
        try
        {
            _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var s = _manager?.GetCurrentSession();
            return s != null && await s.TryTogglePlayPauseAsync();
        }
        catch { return false; }
    }

    public async Task<bool> NextTrackAsync()
    {
        try
        {
            _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var s = _manager?.GetCurrentSession();
            return s != null && await s.TrySkipNextAsync();
        }
        catch { return false; }
    }

    public async Task<bool> PreviousTrackAsync()
    {
        try
        {
            _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var s = _manager?.GetCurrentSession();
            return s != null && await s.TrySkipPreviousAsync();
        }
        catch { return false; }
    }

    private static string FormatAppName(string? appId)
    {
        if (string.IsNullOrWhiteSpace(appId)) return "Windows Media";
        string low = appId.ToLowerInvariant();
        if (low.Contains("spotify")) return "Spotify";
        if (low.Contains("applemusic") || low.Contains("itunes")) return "Apple Music";
        if (low.Contains("tidal")) return "TIDAL";
        if (low.Contains("foobar")) return "foobar2000";
        if (low.Contains("vlc")) return "VLC";
        if (low.Contains("msedge") || low.Contains("chrome") || low.Contains("firefox") || low.Contains("brave") || low.Contains("opera"))
            return "Navegador (YouTube / Web)";
        return appId.Split('!')[0].Replace(".exe", "", StringComparison.OrdinalIgnoreCase);
    }
}
