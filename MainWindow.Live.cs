using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using ASTStudio.Models;

namespace ASTStudio;

public partial class MainWindow
{
    private readonly TwitchLiveService _twitchService = new();
    private readonly ObsWebSocketService _obsService = new();
    private readonly DispatcherTimer _twitchPollTimer = new();
    private readonly DispatcherTimer _obsStatsTimer = new();

    private readonly List<int> _sessionViewerSamples = new();
    private readonly List<TwitchEventItem> _eventFeed = new();
    private int _currentViewers;
    private int _peakViewers;
    private int _totalFollowers;
    private int _sessionNewFollows;
    private int _sessionNewSubs;
    private int _sessionGiftSubs;
    private int _sessionBits;
    private int _sessionRaids;
    private bool _twitchStreamCurrentlyLive;

    private async Task InitializeLiveEnginesAsync()
    {
        _twitchService.ConnectionStateChanged += (msg, connected) => Dispatcher.Invoke(() =>
        {
            EventSubStatusText.Text = msg;
            SidebarTwitchDot.Fill = BrushFromHex(connected ? "#10B981" : "#F59E0B");
            SidebarTwitchStateText.Text = connected ? "Twitch: EventSub ON" : "Twitch: A religar...";
        });

        _twitchService.LiveEventReceived += ev => Dispatcher.Invoke(() =>
        {
            _eventFeed.Insert(0, ev);
            if (_eventFeed.Count > 60) _eventFeed.RemoveAt(_eventFeed.Count - 1);
            RenderEventFeed();
        });

        _twitchService.SessionMetricDelta += (follows, subs, gifts, bits, raids) => Dispatcher.Invoke(() =>
        {
            _sessionNewFollows += follows;
            _totalFollowers += follows;
            _sessionNewSubs += subs;
            _sessionGiftSubs += gifts;
            _sessionBits += bits;
            _sessionRaids += raids;
            UpdateLiveKpisUi();
        });

        _twitchService.StreamOnlineStateChanged += isLive => Dispatcher.Invoke(() =>
        {
            _twitchStreamCurrentlyLive = isLive;
            if (isLive && !_isSessionRunning)
            {
                StartLiveSession(DateTime.Now);
                SetStatus("Stream detetada em direto pela Twitch! Sessao e metricas iniciadas.");
            }
            else if (!isLive && _isSessionRunning)
            {
                EndLiveSession(autoTriggered: true);
            }
        });

        _obsService.StateUpdated += state => Dispatcher.Invoke(() => RenderObsState(state));
        _obsService.StatusChanged += (msg, ok) => Dispatcher.Invoke(() =>
        {
            CfgObsStatusText.Text = msg;
            CfgObsStatusText.Foreground = BrushFromHex(ok ? "#10B981" : "#F59E0B");
            SidebarObsDot.Fill = BrushFromHex(ok ? "#10B981" : "#64748B");
            SidebarObsStateText.Text = ok ? "OBS: Ligado" : "OBS: Desligado";
            DashObsConnectBtn.Content = ok ? "Desligar OBS" : "Ligar OBS";
            SetStatus(msg, isWarning: !ok);
        });

        _twitchPollTimer.Interval = TimeSpan.FromSeconds(15);
        _twitchPollTimer.Tick += async (_, _) => await PollTwitchLiveAsync();

        _obsStatsTimer.Interval = TimeSpan.FromSeconds(3);
        _obsStatsTimer.Tick += async (_, _) =>
        {
            if (_obsService.IsConnected)
                await _obsService.RefreshStatsAsync();
        };
        _obsStatsTimer.Start();

        RenderEventFeed();
        RenderViewerChart();
        UpdateLiveKpisUi();

        if (_config.IsTwitchAuthenticated && _config.AutoConnectOnStartup)
            await ConnectAuthenticatedTwitchAsync();
    }

    private async Task ConnectAuthenticatedTwitchAsync()
    {
        var (ok, uid, login, display, err) = await _twitchService.GetAuthenticatedUserAsync(
            _config.TwitchClientId, _config.TwitchAccessToken);

        if (!ok)
        {
            CfgTwitchAuthStatusText.Text = $"Sessao expirada: {err}";
            CfgTwitchAuthStatusText.Foreground = BrushFromHex("#F59E0B");
            SidebarTwitchDot.Fill = BrushFromHex("#F59E0B");
            SidebarTwitchStateText.Text = "Twitch: Reautenticar";
            return;
        }

        _config.TwitchUserId = uid;
        _config.TwitchLogin = login;
        if (string.IsNullOrWhiteSpace(_config.TwitchChannel))
            _config.TwitchChannel = login;
        StudioStore.Save(_config);

        CfgChannelBox.Text = _config.TwitchChannel;
        UpdateSidebarChannelLabel();

        CfgTwitchAuthStatusText.Text = $"Ligado como {display} (@{login})";
        CfgTwitchAuthStatusText.Foreground = BrushFromHex("#10B981");

        var (infoOk, title, game, tags) = await _twitchService.GetChannelInfoAsync(
            _config.TwitchClientId, _config.TwitchAccessToken, uid);
        if (infoOk)
        {
            _config.CurrentTitle = title;
            _config.CurrentCategory = game;
            _config.CurrentTags = tags;
            StreamTitleBox.Text = title;
            StreamCategoryBox.Text = game;
            StreamTagsBox.Text = tags;
            StudioStore.Save(_config);
        }

        _twitchService.StartEventSub(_config.TwitchClientId, _config.TwitchAccessToken, uid);
        _twitchPollTimer.Start();
        await PollTwitchLiveAsync();
    }

    private async Task PollTwitchLiveAsync()
    {
        if (!_config.IsTwitchAuthenticated || string.IsNullOrEmpty(_config.TwitchUserId))
            return;

        var snap = await _twitchService.GetStreamSnapshotAsync(
            _config.TwitchClientId, _config.TwitchAccessToken, _config.TwitchUserId);

        var followers = await _twitchService.GetTotalFollowersAsync(
            _config.TwitchClientId, _config.TwitchAccessToken, _config.TwitchUserId);
        if (followers.HasValue)
            _totalFollowers = followers.Value;

        if (snap.IsLive)
        {
            _twitchStreamCurrentlyLive = true;
            if (!_isSessionRunning)
            {
                var startLocal = snap.StartedAtUtc > DateTime.MinValue ? snap.StartedAtUtc.ToLocalTime() : DateTime.Now;
                StartLiveSession(startLocal);
            }

            _currentViewers = snap.ViewerCount;
            if (_currentViewers > _peakViewers) _peakViewers = _currentViewers;

            _sessionViewerSamples.Add(_currentViewers);
            if (_sessionViewerSamples.Count > 240) _sessionViewerSamples.RemoveAt(0);
        }
        else
        {
            if (_twitchStreamCurrentlyLive && _isSessionRunning)
            {
                _twitchStreamCurrentlyLive = false;
                EndLiveSession(autoTriggered: true);
            }
            _currentViewers = 0;
        }

        UpdateLiveKpisUi();
        RenderViewerChart();
    }

    private void ResetSessionMetrics()
    {
        _sessionViewerSamples.Clear();
        _currentViewers = 0;
        _peakViewers = 0;
        _sessionNewFollows = 0;
        _sessionNewSubs = 0;
        _sessionGiftSubs = 0;
        _sessionBits = 0;
        _sessionRaids = 0;
        UpdateLiveKpisUi();
        RenderViewerChart();
    }

    private void UpdateLiveKpisUi()
    {
        int avg = _sessionViewerSamples.Count > 0 ? (int)Math.Round(_sessionViewerSamples.Average()) : 0;
        KpiViewersText.Text = _currentViewers.ToString("N0");
        KpiViewersSubText.Text = $"Pico: {_peakViewers:N0}  •  Media: {avg:N0}";

        KpiFollowsText.Text = _totalFollowers > 0 ? _totalFollowers.ToString("N0") : _sessionNewFollows.ToString("N0");
        KpiFollowsSubText.Text = $"+{_sessionNewFollows} nesta sessao";

        KpiSubsText.Text = (_sessionNewSubs + _sessionGiftSubs).ToString("N0");
        KpiBitsSubText.Text = $"{_sessionBits:N0} Bits  •  {_sessionRaids} Raid(s)";
    }

    // ==================== GRAFICO CURVA DE AUDIENCIA ====================

    private void ViewerChartCanvas_SizeChanged(object sender, SizeChangedEventArgs e) => RenderViewerChart();

    private void RenderViewerChart()
    {
        ViewerChartCanvas.Children.Clear();
        double w = ViewerChartCanvas.ActualWidth;
        double h = ViewerChartCanvas.ActualHeight;
        if (w < 30 || h < 30) return;

        // Linhas guia subtis
        for (int i = 1; i <= 3; i++)
        {
            double gy = h * i / 4.0;
            ViewerChartCanvas.Children.Add(new Line
            {
                X1 = 0, Y1 = gy, X2 = w, Y2 = gy,
                Stroke = BrushFromHex("#1A2132"),
                StrokeThickness = 1
            });
        }

        if (_sessionViewerSamples.Count < 2)
        {
            ChartMetaText.Text = _twitchStreamCurrentlyLive ? "A recolher amostras..." : "Offline — sem curva ativa";
            var hint = new TextBlock
            {
                Text = "O grafico de espectadores aparece automaticamente quando a stream estiver em direto.",
                Foreground = BrushFromHex("#475569"),
                FontSize = 11.5
            };
            Canvas.SetLeft(hint, 10);
            Canvas.SetTop(hint, h / 2 - 10);
            ViewerChartCanvas.Children.Add(hint);
            return;
        }

        int maxVal = Math.Max(5, _sessionViewerSamples.Max());
        int avgVal = (int)Math.Round(_sessionViewerSamples.Average());
        ChartMetaText.Text = $"Atual: {_currentViewers}  •  Pico: {_peakViewers}  •  Media: {avgVal}";

        double padTop = 10;
        double padBottom = 8;
        double usableH = Math.Max(10, h - padTop - padBottom);
        double stepX = w / (_sessionViewerSamples.Count - 1);

        var linePoints = new PointCollection();
        var fillPoints = new PointCollection { new Point(0, h) };

        for (int i = 0; i < _sessionViewerSamples.Count; i++)
        {
            double x = i * stepX;
            double ratio = _sessionViewerSamples[i] / (double)maxVal;
            double y = padTop + usableH * (1.0 - ratio);
            var pt = new Point(x, y);
            linePoints.Add(pt);
            fillPoints.Add(pt);
        }
        fillPoints.Add(new Point(w, h));

        var fillGrad = new LinearGradientBrush(
            Color.FromArgb(95, 145, 70, 255),
            Color.FromArgb(5, 145, 70, 255),
            new Point(0, 0), new Point(0, 1));

        ViewerChartCanvas.Children.Add(new Polygon { Points = fillPoints, Fill = fillGrad });
        ViewerChartCanvas.Children.Add(new Polyline
        {
            Points = linePoints,
            Stroke = BrushFromHex("#A970FF"),
            StrokeThickness = 2.2,
            StrokeLineJoin = PenLineJoin.Round
        });

        var last = linePoints[^1];
        var dot = new Ellipse { Width = 8, Height = 8, Fill = BrushFromHex("#10B981"), Stroke = Brushes.White, StrokeThickness = 1.5 };
        Canvas.SetLeft(dot, last.X - 4);
        Canvas.SetTop(dot, last.Y - 4);
        ViewerChartCanvas.Children.Add(dot);
    }

    // ==================== FEED DE EVENTOS ====================

    private void ClearEventFeedBtn_Click(object sender, RoutedEventArgs e)
    {
        _eventFeed.Clear();
        RenderEventFeed();
    }

    private void RenderEventFeed()
    {
        EventFeedPanel.Children.Clear();
        if (_eventFeed.Count == 0)
        {
            EventFeedPanel.Children.Add(new TextBlock
            {
                Text = "Sem eventos ainda. Follows, Subs, Gift Subs, Bits, Raids e Pontos aparecem aqui em tempo real.",
                Foreground = BrushFromHex("#64748B"),
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 6, 0, 0)
            });
            return;
        }

        foreach (var ev in _eventFeed)
        {
            var card = new Border
            {
                Background = BrushFromHex("#0F121A"),
                BorderBrush = BrushFromHex("#232B3E"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(9, 6, 9, 6),
                Margin = new Thickness(0, 0, 0, 5)
            };

            var row = new DockPanel();
            var timeTxt = new TextBlock
            {
                Text = ev.Timestamp.ToString("HH:mm"),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 10,
                Foreground = BrushFromHex("#64748B"),
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(timeTxt, Dock.Right);
            row.Children.Add(timeTxt);

            var badge = new Border
            {
                Background = BrushFromHex(ev.ColorHex),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 1, 6, 1),
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = ev.Badge, FontFamily = new FontFamily("Consolas"), FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = BrushFromHex("#0B0D12") }
            };
            DockPanel.SetDock(badge, Dock.Left);
            row.Children.Add(badge);

            var txt = new TextBlock
            {
                Text = $"{ev.User} {ev.Detail}",
                Foreground = BrushFromHex("#E2E8F0"),
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            row.Children.Add(txt);

            card.Child = row;
            EventFeedPanel.Children.Add(card);
        }
    }

    // ==================== ACOES TWITCH HELIX & OAUTH ====================

    private async void TwitchLoginBtn_Click(object sender, RoutedEventArgs e)
    {
        _config.TwitchClientId = CfgTwitchClientIdBox.Text.Trim();
        StudioStore.Save(_config);

        TwitchLoginBtn.IsEnabled = false;
        CfgTwitchAuthStatusText.Text = "A aguardar autorizacao no browser...";
        CfgTwitchAuthStatusText.Foreground = BrushFromHex("#A970FF");

        var (ok, token, err) = await _twitchService.AuthenticateViaBrowserAsync(_config.TwitchClientId);

        TwitchLoginBtn.IsEnabled = true;

        if (!ok)
        {
            CfgTwitchAuthStatusText.Text = err;
            CfgTwitchAuthStatusText.Foreground = BrushFromHex("#F87171");
            SetStatus($"Twitch OAuth: {err}", isWarning: true);
            return;
        }

        _config.TwitchAccessToken = token;
        StudioStore.Save(_config);
        await ConnectAuthenticatedTwitchAsync();
        SetStatus("Conta Twitch ligada! Helix API e EventSub ativos.");
    }

    private void TwitchDisconnectBtn_Click(object sender, RoutedEventArgs e)
    {
        _twitchPollTimer.Stop();
        _twitchService.StopEventSub();
        _config.TwitchAccessToken = string.Empty;
        _config.TwitchUserId = string.Empty;
        StudioStore.Save(_config);

        CfgTwitchAuthStatusText.Text = "Desligado";
        CfgTwitchAuthStatusText.Foreground = BrushFromHex("#94A3B8");
        SidebarTwitchDot.Fill = BrushFromHex("#64748B");
        SidebarTwitchStateText.Text = "Twitch: Desligada";
        EventSubStatusText.Text = "Conta Twitch desligada.";
        SetStatus("Conta Twitch desligada.");
    }

    private void OpenTwitchDevConsoleBtn_Click(object sender, RoutedEventArgs e)
        => OpenExternalUrl("https://dev.twitch.tv/console/apps");

    private async void PushTwitchInfoBtn_Click(object sender, RoutedEventArgs e)
    {
        SaveStreamFields();
        if (!_config.IsTwitchAuthenticated || string.IsNullOrEmpty(_config.TwitchUserId))
        {
            SetStatus("Liga primeiro a tua conta Twitch em Definicoes.", isWarning: true);
            return;
        }

        PushTwitchBtn.IsEnabled = false;
        SetStatus("A atualizar titulo, categoria e tags na Twitch...");
        var (ok, msg) = await _twitchService.UpdateChannelInfoAsync(
            _config.TwitchClientId, _config.TwitchAccessToken, _config.TwitchUserId,
            _config.CurrentTitle, _config.CurrentCategory, _config.CurrentTags);
        PushTwitchBtn.IsEnabled = true;
        SetStatus(msg, isWarning: !ok);
    }

    private async void CreateClipBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!_config.IsTwitchAuthenticated || string.IsNullOrEmpty(_config.TwitchUserId))
        {
            SetStatus("Liga primeiro a tua conta Twitch em Definicoes para criar clips.", isWarning: true);
            return;
        }

        SetStatus("A criar clip na Twitch...");
        var (ok, editUrl, msg) = await _twitchService.CreateClipAsync(
            _config.TwitchClientId, _config.TwitchAccessToken, _config.TwitchUserId);

        if (ok && !string.IsNullOrEmpty(editUrl))
        {
            Clipboard.SetText(editUrl);
            RegisterSessionClip(editUrl, "Clip da Live");
        }

        SetStatus(msg, isWarning: !ok);
    }

    private async Task SyncMarkerToTwitchIfLiveAsync(string note)
    {
        if (_config.IsTwitchAuthenticated && !string.IsNullOrEmpty(_config.TwitchUserId) && _twitchStreamCurrentlyLive)
        {
            var (ok, msg) = await _twitchService.CreateStreamMarkerAsync(
                _config.TwitchClientId, _config.TwitchAccessToken, _config.TwitchUserId, note);
            SetStatus(msg, isWarning: !ok);
        }
    }

    // ==================== ACOES OBS STUDIO ====================

    private async void ObsConnectBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_obsService.IsConnected)
        {
            _obsService.Disconnect();
            SetStatus("OBS desconectado.");
            return;
        }
        await _obsService.ConnectAsync(_config.ObsWebSocketUrl, _config.ObsPassword);
    }

    private async void ObsConnectSettingsBtn_Click(object sender, RoutedEventArgs e)
    {
        _config.ObsWebSocketUrl = CfgObsUrlBox.Text.Trim();
        _config.ObsPassword = CfgObsPasswordBox.Password;
        StudioStore.Save(_config);
        await _obsService.ConnectAsync(_config.ObsWebSocketUrl, _config.ObsPassword);
    }

    private async void ObsToggleStreamBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!_obsService.IsConnected) { SetStatus("Liga primeiro ao OBS Studio.", isWarning: true); return; }
        await _obsService.ToggleStreamAsync();
    }

    private async void ObsToggleRecordBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!_obsService.IsConnected) { SetStatus("Liga primeiro ao OBS Studio.", isWarning: true); return; }
        await _obsService.ToggleRecordAsync();
    }

    private void RenderObsState(ObsStateSnapshot st)
    {
        if (!st.IsConnected)
        {
            ObsStatsText.Text = "FPS: --  •  CPU: --%  •  Drop: 0";
            ObsStreamBtn.Content = "STREAM: OFF";
            ObsStreamBtn.BorderBrush = BrushFromHex("#2C364E");
            ObsRecordBtn.Content = "REC: OFF";
            ObsRecordBtn.BorderBrush = BrushFromHex("#2C364E");
            return;
        }

        ObsStatsText.Text = $"FPS: {st.ActiveFps:0.0}  •  CPU: {st.CpuUsage:0.0}%  •  Drop: {st.SkippedFrames}";

        ObsStreamBtn.Content = st.IsStreaming ? "STREAM: ON" : "STREAM: OFF";
        ObsStreamBtn.BorderBrush = BrushFromHex(st.IsStreaming ? "#EF4444" : "#2C364E");

        ObsRecordBtn.Content = st.IsRecording ? "REC: ON" : "REC: OFF";
        ObsRecordBtn.BorderBrush = BrushFromHex(st.IsRecording ? "#10B981" : "#2C364E");

        ObsScenesPanel.Children.Clear();
        foreach (var scene in st.Scenes)
        {
            bool active = string.Equals(scene, st.CurrentScene, StringComparison.OrdinalIgnoreCase);
            var btn = new Button
            {
                Content = scene,
                Style = (Style)FindResource("StudioSecondaryButtonStyle"),
                Padding = new Thickness(10, 4, 10, 4),
                FontSize = 11,
                Margin = new Thickness(0, 0, 6, 0),
                Background = BrushFromHex(active ? "#9146FF" : "#1A2132"),
                BorderBrush = BrushFromHex(active ? "#A970FF" : "#2C364E")
            };
            string sceneName = scene;
            btn.Click += async (_, _) => await _obsService.SetSceneAsync(sceneName);
            ObsScenesPanel.Children.Add(btn);
        }
    }

    private void DisposeLiveEngines()
    {
        _twitchPollTimer.Stop();
        _obsStatsTimer.Stop();
        _twitchService.Dispose();
        _obsService.Dispose();
    }
}
