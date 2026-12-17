using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using ASTStudio.Models;

namespace ASTStudio;

public partial class MainWindow
{
    private sealed record OverlayAlertPayload(int Seq, string Badge, string Color, string User, string Detail);

    private int _overlayAlertSeq;
    private OverlayAlertPayload? _lastOverlayAlert;

    // Preenchido automaticamente pelo Pack 5.4 ("Agora a Tocar")
    private bool _nowPlayingActive;
    private string _nowPlayingTitle = string.Empty;
    private string _nowPlayingArtist = string.Empty;

    private void InitializeOverlaysEngine()
    {
        _localServer.CustomRouteHandler = (path, query) =>
        {
            var handled = AstOverlayRenderer.TryHandleRoute(path, query, BuildOverlayDataSnapshot);
            return Task.FromResult(handled);
        };

        _twitchService.LiveEventReceived += ev =>
        {
            if (ev.Badge is "SUB" or "RESUB" or "GIFT" or "BITS" or "RAID" or "FOLLOW")
            {
                _overlayAlertSeq++;
                _lastOverlayAlert = new OverlayAlertPayload(_overlayAlertSeq, ev.Badge, ev.ColorHex, ev.User, ev.Detail);
            }
        };

        _seService.DonationReceived += d =>
        {
            _overlayAlertSeq++;
            string msg = string.IsNullOrWhiteSpace(d.Message) ? "" : $" — \"{d.Message}\"";
            _lastOverlayAlert = new OverlayAlertPayload(
                _overlayAlertSeq, "DOACAO", "#F59E0B", d.Donor,
                $"doou {d.Amount:0.00} {d.Currency}{msg}");
        };
    }

    private void TriggerOverlayTestAlert()
    {
        _overlayAlertSeq++;
        _lastOverlayAlert = new OverlayAlertPayload(
            _overlayAlertSeq,
            "TESTE AST",
            "#9146FF",
            string.IsNullOrWhiteSpace(_config.TwitchChannel) ? "AST Viewer" : _config.TwitchChannel,
            "subscreveu ao canal — Alerta sincronizado no OBS!");

        if (_proConfig.SoundAlertsEnabled)
            _alerts.Play(StudioSoundKind.SubOrRaid);
    }

    private object BuildOverlayDataSnapshot()
    {
        return Dispatcher.Invoke(() =>
        {
            var lastFollow = _eventFeed.FirstOrDefault(e => e.Badge == "FOLLOW");
            var lastSub = _eventFeed.FirstOrDefault(e => e.Badge is "SUB" or "RESUB" or "GIFT");
            var lastRaidOrBits = _eventFeed.FirstOrDefault(e => e.Badge is "RAID" or "BITS");
            var lastDon = _sessionDonations.FirstOrDefault();

            object? activeSponsor = null;
            if (!string.IsNullOrEmpty(_activeSponsorTimerId) && _sponsorTimer.IsEnabled)
            {
                var sp = _proConfig.Sponsors.FirstOrDefault(s => s.Id == _activeSponsorTimerId);
                if (sp != null)
                {
                    activeSponsor = new
                    {
                        brand = sp.BrandName,
                        text = !string.IsNullOrWhiteSpace(sp.ChatCommandText) ? sp.ChatCommandText : sp.TalkingPoints,
                        remaining = _sponsorSecondsRemaining,
                        total = Math.Max(1, sp.ReadSeconds)
                    };
                }
            }

            return new
            {
                currency = _config.DefaultCurrency,
                goals = _proConfig.Goals.Select(g => new
                {
                    title = g.Title,
                    metricType = g.MetricType,
                    currentValue = g.CurrentValue,
                    targetValue = g.TargetValue
                }).ToList(),
                latest = new
                {
                    follow = lastFollow?.User,
                    sub = lastSub == null ? null : $"{lastSub.User} ({lastSub.Badge})",
                    donation = lastDon == null ? null : $"{lastDon.Donor} ({lastDon.Amount:0.00} {lastDon.Currency})",
                    raidOrBits = lastRaidOrBits == null ? null : $"{lastRaidOrBits.User} ({lastRaidOrBits.Badge})"
                },
                activeSponsor,
                lastAlert = _lastOverlayAlert == null ? null : new
                {
                    seq = _lastOverlayAlert.Seq,
                    badge = _lastOverlayAlert.Badge,
                    color = _lastOverlayAlert.Color,
                    user = _lastOverlayAlert.User,
                    detail = _lastOverlayAlert.Detail
                },
                nowPlaying = new
                {
                    isPlaying = _nowPlayingActive,
                    title = _nowPlayingTitle,
                    artist = _nowPlayingArtist
                }
            };
        });
    }

    private void OpenOverlaysWindowBtn_Click(object sender, RoutedEventArgs e)
    {
        var win = new Controls.OverlaysWindow(
            _localServer,
            _proConfig,
            TriggerOverlayTestAlert,
            (msg, warn) => SetStatus(msg, warn))
        {
            Owner = this
        };
        win.ShowDialog();
        UpdateRemoteButtonVisual();
    }
}
