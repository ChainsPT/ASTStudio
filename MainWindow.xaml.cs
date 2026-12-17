using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using ASTStudio.Models;

namespace ASTStudio;

public partial class MainWindow : Window
{
    private sealed record SocialNetwork(string Key, string Label, string Url, string AccentHex);

    private static readonly List<SocialNetwork> SocialNetworks = new()
    {
        new("twitch", "Twitch Studio", "https://dashboard.twitch.tv/", "#9146FF"),
        new("x", "X / Twitter", "https://x.com/home", "#E2E8F0"),
        new("instagram", "Instagram", "https://www.instagram.com/", "#EC4899"),
        new("tiktok", "TikTok", "https://www.tiktok.com/", "#2DD4BF"),
        new("youtube", "YouTube Studio", "https://studio.youtube.com/", "#EF4444"),
        new("discord", "Discord", "https://discord.com/app", "#5865F2"),
        new("streamelements", "StreamElements", "https://streamelements.com/dashboard", "#3B82F6")
    };

    private StudioConfig _config = new();
    private CoreWebView2Environment? _webViewEnv;
    private readonly Dictionary<string, WebView2> _socialViews = new();
    private readonly Dictionary<string, Button> _socialTabButtons = new();
    private WebView2? _splitWebView;

    private string _activeNav = "Dashboard";
    private string _activeSocialKey = "twitch";
    private string _splitSocialKey = "discord";
    private bool _isSplitEnabled;
    private bool _loadingUi;

    private bool _isSessionRunning;
    private DateTime _sessionStartedAt;
    private readonly List<StreamMarker> _currentSessionMarkers = new();

    private readonly DispatcherTimer _sessionTimer = new();
    private readonly DispatcherTimer _ramTimer = new();

    public MainWindow()
    {
        InitializeComponent();

        _sessionTimer.Interval = TimeSpan.FromSeconds(1);
        _sessionTimer.Tick += (_, _) => UpdateSessionClock();

        _ramTimer.Interval = TimeSpan.FromSeconds(4);
        _ramTimer.Tick += RamTimer_Tick;

        SocialSplitToggleBtn.ContextMenu = BuildSplitPickerMenu();
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        _loadingUi = true;
        _config = StudioStore.Load();

        LoadConfigIntoUi();
        BuildSocialTabsUi();
        RenderChecklist();
        RenderSegments();
        RenderIdeas();
        RenderMarkers();
        RenderReports();
        SwitchView("Dashboard");

        _loadingUi = false;

        try
        {
            var opts = new CoreWebView2EnvironmentOptions
            {
                AdditionalBrowserArguments = "--disable-features=CalculateNativeWinOcclusion",
                ScrollBarStyle = CoreWebView2ScrollbarStyle.FluentOverlay
            };
            _webViewEnv = await CoreWebView2Environment.CreateAsync(null, StudioStore.WebViewFolder, opts);
        }
        catch (Exception ex)
        {
            SetStatus($"Aviso WebView2: {ex.Message}", isWarning: true);
        }

        _ramTimer.Start();
        RamTimer_Tick(null, EventArgs.Empty);

        await InitializeLiveEnginesAsync();
        await InitializeStreamElementsAsync();
        InitializeTray();
        InitializeProLive();
        InitializeGrowthHub();
        await InitializePolishAndSystemAsync();
        InitializeRemoteServer();
        InitializeOverlaysEngine();
        InitializeObsMixerAndPanic();
        InitializeAudioAndMedia();
        InitializeContentIntelligence();
        InitializeOrganizationAndLocalization();
    }

    private void LoadConfigIntoUi()
    {
        StreamTitleBox.Text = _config.CurrentTitle;
        StreamCategoryBox.Text = _config.CurrentCategory;
        StreamTagsBox.Text = _config.CurrentTags;
        QuickNotesBox.Text = _config.QuickNotes;

        CfgChannelBox.Text = _config.TwitchChannel;
        CfgGoingLiveTemplateBox.Text = _config.GoingLiveTemplate;
        CfgDiscordWebhookBox.Text = _config.DiscordWebhookUrl;
        CfgTwitchClientIdBox.Text = _config.TwitchClientId;
        CfgObsUrlBox.Text = _config.ObsWebSocketUrl;
        CfgObsPasswordBox.Password = _config.ObsPassword;
        CfgSeChannelIdBox.Text = _config.StreamElementsChannelId;
        CfgSeJwtBox.Password = _config.StreamElementsJwtToken;
        CfgAutoExportHtmlCheck.IsChecked = _config.AutoExportReportHtml;
        CfgAutoSendDiscordCheck.IsChecked = _config.AutoSendReportToDiscord;

        UpdateSidebarChannelLabel();
    }

    private void UpdateSidebarChannelLabel()
    {
        var ch = (_config.TwitchChannel ?? string.Empty).Trim().TrimStart('@');
        SidebarChannelText.Text = string.IsNullOrEmpty(ch) ? "@configurar_canal" : $"@{ch}";
    }

    private void NavBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string target)
            SwitchView(target);
    }

    private async void SwitchView(string viewName)
    {
        _activeNav = viewName;

        ViewDashboard.Visibility = viewName == "Dashboard" ? Visibility.Visible : Visibility.Collapsed;
        ViewPlanner.Visibility = viewName == "Planner" ? Visibility.Visible : Visibility.Collapsed;
        ViewSocial.Visibility = viewName == "Social" ? Visibility.Visible : Visibility.Collapsed;
        ViewGrowth.Visibility = viewName == "Growth" ? Visibility.Visible : Visibility.Collapsed;
        ViewAudio.Visibility = viewName == "Audio" ? Visibility.Visible : Visibility.Collapsed;
        ViewReports.Visibility = viewName == "Reports" ? Visibility.Visible : Visibility.Collapsed;
        ViewSettings.Visibility = viewName == "Settings" ? Visibility.Visible : Visibility.Collapsed;

        HighlightNavButton(NavDashboardBtn, viewName == "Dashboard");
        HighlightNavButton(NavPlannerBtn, viewName == "Planner");
        HighlightNavButton(NavSocialBtn, viewName == "Social");
        HighlightNavButton(NavGrowthBtn, viewName == "Growth");
        HighlightNavButton(NavAudioBtn, viewName == "Audio");
        HighlightNavButton(NavReportsBtn, viewName == "Reports");
        HighlightNavButton(NavSettingsBtn, viewName == "Settings");

        if (viewName == "Social")
            await ActivateSocialTabAsync(_activeSocialKey);
    }

    private void HighlightNavButton(Button btn, bool active)
    {
        btn.Background = active ? BrushFromHex("#1A1F2E") : Brushes.Transparent;
        btn.BorderBrush = active ? BrushFromHex("#9146FF") : Brushes.Transparent;
        btn.Foreground = active ? BrushFromHex("#FFFFFF") : BrushFromHex("#94A3B8");
    }

    private void ToggleSessionBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!_isSessionRunning)
        {
            StartLiveSession(DateTime.Now);
            SetStatus("Sessao iniciada. Marcadores e relatorio automatico ativos.");
        }
        else
        {
            EndLiveSession(autoTriggered: false);
        }
    }

    private void StartLiveSession(DateTime startedAt)
    {
        _isSessionRunning = true;
        _sessionStartedAt = startedAt;
        _currentSessionMarkers.Clear();
        ResetSessionMetrics();
        ResetDonationMetrics();
        ResetSessionClips();
        RenderMarkers();
        _sessionTimer.Start();

        LiveStatusDot.Fill = BrushFromHex("#EF4444");
        LiveStatusText.Text = "EM DIRETO";
        LiveStatusText.Foreground = BrushFromHex("#FCA5A5");
        LiveStatusPill.Background = BrushFromHex("#3B1219");
        LiveStatusPill.BorderBrush = BrushFromHex("#EF4444");
        ToggleSessionBtn.Content = "TERMINAR SESSAO";
        UpdateSessionClock();
    }

    private void EndLiveSession(bool autoTriggered)
    {
        _isSessionRunning = false;
        _sessionTimer.Stop();

        SaveStreamFields();
        int avg = _sessionViewerSamples.Count > 0 ? (int)Math.Round(_sessionViewerSamples.Average()) : 0;

        var report = new StreamSessionReport
        {
            StartedAt = _sessionStartedAt,
            EndedAt = DateTime.Now,
            Title = _config.CurrentTitle,
            Category = _config.CurrentCategory,
            PeakViewers = _peakViewers,
            AverageViewers = avg,
            NewFollows = _sessionNewFollows,
            NewSubs = _sessionNewSubs,
            GiftSubs = _sessionGiftSubs,
            BitsTotal = _sessionBits,
            RaidsCount = _sessionRaids,
            DonationsAmount = _sessionDonationsTotal,
            Currency = _config.DefaultCurrency,
            Donations = new List<DonationEntry>(_sessionDonations),
            ViewerSamples = new List<int>(_sessionViewerSamples),
            Markers = new List<StreamMarker>(_currentSessionMarkers),
            Clips = new List<StreamClipEntry>(_currentSessionClips)
        };

        _config.Reports.Insert(0, report);
        StudioStore.Save(_config);
        RenderReports();

        LiveStatusDot.Fill = BrushFromHex("#64748B");
        LiveStatusText.Text = "OFFLINE";
        LiveStatusText.Foreground = BrushFromHex("#94A3B8");
        LiveStatusPill.Background = BrushFromHex("#1A2132");
        LiveStatusPill.BorderBrush = BrushFromHex("#2C364E");
        UptimeText.Text = "  00:00:00";
        ToggleSessionBtn.Content = "INICIAR SESSAO";

        SetStatus(autoTriggered
            ? $"Stream terminada na Twitch — relatorio gerado automaticamente (Pico: {report.PeakViewers}, Subs: {report.NewSubs + report.GiftSubs})."
            : $"Sessao terminada e guardada nos Relatorios (Pico: {report.PeakViewers}, Marcadores: {report.Markers.Count}).");

        if (_config.AutoExportReportHtml)
        {
            StudioServices.ExportReportHtml(report, _config.TwitchChannel);
        }
        if (_config.AutoSendReportToDiscord && !string.IsNullOrWhiteSpace(_config.DiscordWebhookUrl))
        {
            _ = AutoSendReportDiscordAsync(report);
        }

        SwitchView("Reports");
    }

    private void UpdateSessionClock()
    {
        var span = DateTime.Now - _sessionStartedAt;
        if (span < TimeSpan.Zero) span = TimeSpan.Zero;
        UptimeText.Text = $"  {(int)span.TotalHours:D2}:{span.Minutes:D2}:{span.Seconds:D2}";
    }

    private void SaveStreamFields()
    {
        _config.CurrentTitle = StreamTitleBox.Text.Trim();
        _config.CurrentCategory = StreamCategoryBox.Text.Trim();
        _config.CurrentTags = StreamTagsBox.Text.Trim();
        StudioStore.Save(_config);
    }

    private void SaveStreamInfoBtn_Click(object sender, RoutedEventArgs e)
    {
        SaveStreamFields();
        SetStatus("Informacao da transmissao guardada localmente.");
    }

    private void CopyGoingLiveBtn_Click(object sender, RoutedEventArgs e)
    {
        SaveStreamFields();
        Clipboard.SetText(StudioServices.BuildGoingLiveMessage(_config));
        SetStatus("Mensagem Going Live copiada para a area de transferencia.");
    }

    private async void SendDiscordLiveBtn_Click(object sender, RoutedEventArgs e)
    {
        SaveStreamFields();
        SetStatus("A enviar anuncio Going Live para o Discord...");
        var (ok, msg) = await StudioServices.SendGoingLiveDiscordAsync(_config);
        SetStatus(msg, isWarning: !ok);
    }

    private void AddMarkerBtn_Click(object sender, RoutedEventArgs e) => AddMarker();

    private void MarkerNoteBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) AddMarker();
    }

    private void AddMarker()
    {
        var note = MarkerNoteBox.Text.Trim();
        if (string.IsNullOrEmpty(note)) note = "Momento destacado";

        string offset = _isSessionRunning
            ? $"{(int)(DateTime.Now - _sessionStartedAt).TotalHours:D2}:{(DateTime.Now - _sessionStartedAt).Minutes:D2}:{(DateTime.Now - _sessionStartedAt).Seconds:D2}"
            : DateTime.Now.ToString("HH:mm:ss");

        _currentSessionMarkers.Insert(0, new StreamMarker { OffsetText = offset, Note = note, CreatedAt = DateTime.Now });
        MarkerNoteBox.Clear();
        RenderMarkers();
        SetStatus($"Marcador registado em {offset}.");
        _ = SyncMarkerToTwitchIfLiveAsync(note);
    }

    private void RenderMarkers()
    {
        MarkersListPanel.Children.Clear();
        if (_currentSessionMarkers.Count == 0)
        {
            MarkersListPanel.Children.Add(new TextBlock
            {
                Text = "Nenhum marcador ainda. Escreve uma nota e clica em + Marcar durante a stream.",
                Foreground = BrushFromHex("#64748B"),
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 6, 0, 0)
            });
            return;
        }

        foreach (var m in _currentSessionMarkers)
        {
            var card = new Border
            {
                Background = BrushFromHex("#0F121A"),
                BorderBrush = BrushFromHex("#232B3E"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(0, 0, 0, 6)
            };

            var row = new DockPanel();
            var del = MakeMiniDeleteButton(() => { _currentSessionMarkers.Remove(m); RenderMarkers(); });
            DockPanel.SetDock(del, Dock.Right);
            row.Children.Add(del);

            var badge = new Border
            {
                Background = BrushFromHex("#24193E"),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 2, 6, 2),
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = m.OffsetText, FontFamily = new FontFamily("Consolas"), FontSize = 11, Foreground = BrushFromHex("#C4B5FD") }
            };
            DockPanel.SetDock(badge, Dock.Left);
            row.Children.Add(badge);

            row.Children.Add(new TextBlock
            {
                Text = m.Note,
                Foreground = BrushFromHex("#E2E8F0"),
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center
            });

            card.Child = row;
            MarkersListPanel.Children.Add(card);
        }
    }

    private void GoToPlannerBtn_Click(object sender, RoutedEventArgs e) => SwitchView("Planner");

    private void AddCheckItemBtn_Click(object sender, RoutedEventArgs e) => AddCheckItem();

    private void NewCheckItemBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) AddCheckItem();
    }

    private void AddCheckItem()
    {
        var txt = NewCheckItemBox.Text.Trim();
        if (string.IsNullOrEmpty(txt)) return;
        _config.PreLiveChecklist.Add(new ChecklistItem { Text = txt });
        NewCheckItemBox.Clear();
        StudioStore.Save(_config);
        RenderChecklist();
    }

    private void ResetChecklistBtn_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in _config.PreLiveChecklist) item.IsDone = false;
        StudioStore.Save(_config);
        RenderChecklist();
        SetStatus("Checklist Pre-Live resetada.");
    }

    private void RenderChecklist()
    {
        ChecklistItemsPanel.Children.Clear();
        int total = _config.PreLiveChecklist.Count;
        int done = _config.PreLiveChecklist.Count(x => x.IsDone);
        double pct = total == 0 ? 0 : (done * 100.0 / total);

        DashChecklistProgressText.Text = $"{done} de {total} tarefas concluidas";
        DashChecklistBar.Value = pct;
        PlannerChecklistProgressText.Text = $"{done}/{total} concluidas ({pct:0}%)";

        foreach (var item in _config.PreLiveChecklist)
        {
            var border = new Border
            {
                Background = BrushFromHex("#0F121A"),
                BorderBrush = BrushFromHex(item.IsDone ? "#10B981" : "#232B3E"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 0, 6)
            };

            var row = new DockPanel();
            var del = MakeMiniDeleteButton(() => { _config.PreLiveChecklist.Remove(item); StudioStore.Save(_config); RenderChecklist(); });
            DockPanel.SetDock(del, Dock.Right);
            row.Children.Add(del);

            var cb = new CheckBox
            {
                IsChecked = item.IsDone,
                Content = new TextBlock
                {
                    Text = item.Text,
                    Foreground = BrushFromHex(item.IsDone ? "#64748B" : "#F1F5F9"),
                    TextDecorations = item.IsDone ? TextDecorations.Strikethrough : null,
                    TextWrapping = TextWrapping.Wrap,
                    FontSize = 12
                },
                VerticalContentAlignment = VerticalAlignment.Center
            };
            cb.Click += (_, _) => { item.IsDone = cb.IsChecked == true; StudioStore.Save(_config); RenderChecklist(); };

            row.Children.Add(cb);
            border.Child = row;
            ChecklistItemsPanel.Children.Add(border);
        }
    }

    private void AddSegmentBtn_Click(object sender, RoutedEventArgs e)
    {
        var title = NewSegmentTitleBox.Text.Trim();
        if (string.IsNullOrEmpty(title)) return;
        int.TryParse(NewSegmentMinsBox.Text.Trim(), out int mins);
        if (mins <= 0) mins = 15;

        _config.RunOfShow.Add(new RunOfShowSegment { Title = title, DurationMinutes = mins, LinkUrl = NewSegmentLinkBox.Text.Trim() });
        NewSegmentTitleBox.Clear();
        NewSegmentLinkBox.Clear();
        StudioStore.Save(_config);
        RenderSegments();
    }

    private void RenderSegments()
    {
        SegmentsListPanel.Children.Clear();
        foreach (var seg in _config.RunOfShow)
        {
            var border = new Border
            {
                Background = BrushFromHex("#0F121A"),
                BorderBrush = BrushFromHex(seg.IsCompleted ? "#10B981" : "#232B3E"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 0, 8)
            };

            var row = new DockPanel();
            var rightStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(rightStack, Dock.Right);

            rightStack.Children.Add(new Border
            {
                Background = BrushFromHex("#1A2132"),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 2, 6, 2),
                Margin = new Thickness(0, 0, 6, 0),
                Child = new TextBlock { Text = $"{seg.DurationMinutes}m", FontFamily = new FontFamily("Consolas"), FontSize = 11, Foreground = BrushFromHex("#A970FF") }
            });

            if (!string.IsNullOrWhiteSpace(seg.LinkUrl))
            {
                var openLinkBtn = new Button
                {
                    Content = "Link",
                    Style = (Style)FindResource("StudioSecondaryButtonStyle"),
                    Padding = new Thickness(7, 2, 7, 2),
                    FontSize = 10.5,
                    Margin = new Thickness(0, 0, 4, 0)
                };
                openLinkBtn.Click += (_, _) => OpenExternalUrl(seg.LinkUrl);
                rightStack.Children.Add(openLinkBtn);
            }

            rightStack.Children.Add(MakeMiniDeleteButton(() => { _config.RunOfShow.Remove(seg); StudioStore.Save(_config); RenderSegments(); }));
            row.Children.Add(rightStack);

            var cb = new CheckBox
            {
                IsChecked = seg.IsCompleted,
                Content = new TextBlock
                {
                    Text = seg.Title,
                    Foreground = BrushFromHex(seg.IsCompleted ? "#64748B" : "#F1F5F9"),
                    TextDecorations = seg.IsCompleted ? TextDecorations.Strikethrough : null,
                    TextWrapping = TextWrapping.Wrap,
                    FontSize = 12
                }
            };
            cb.Click += (_, _) => { seg.IsCompleted = cb.IsChecked == true; StudioStore.Save(_config); RenderSegments(); };

            row.Children.Add(cb);
            border.Child = row;
            SegmentsListPanel.Children.Add(border);
        }
    }

    private void QuickNotesBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_loadingUi) return;
        _config.QuickNotes = QuickNotesBox.Text;
        StudioStore.Save(_config);
    }

    private void AddIdeaBtn_Click(object sender, RoutedEventArgs e) => AddIdea();

    private void NewIdeaBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) AddIdea();
    }

    private void AddIdea()
    {
        var txt = NewIdeaBox.Text.Trim();
        if (string.IsNullOrEmpty(txt)) return;
        _config.Ideas.Insert(0, new ContentIdea { Text = txt, CreatedAt = DateTime.Now });
        NewIdeaBox.Clear();
        StudioStore.Save(_config);
        RenderIdeas();
    }

    private void RenderIdeas()
    {
        IdeasListPanel.Children.Clear();
        foreach (var idea in _config.Ideas)
        {
            var border = new Border
            {
                Background = BrushFromHex("#0F121A"),
                BorderBrush = BrushFromHex("#232B3E"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(9, 6, 9, 6),
                Margin = new Thickness(0, 0, 0, 6)
            };
            var row = new DockPanel();
            var del = MakeMiniDeleteButton(() => { _config.Ideas.Remove(idea); StudioStore.Save(_config); RenderIdeas(); });
            DockPanel.SetDock(del, Dock.Right);
            row.Children.Add(del);
            row.Children.Add(new TextBlock { Text = idea.Text, Foreground = BrushFromHex("#E2E8F0"), FontSize = 12, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
            border.Child = row;
            IdeasListPanel.Children.Add(border);
        }
    }

    private void BuildSocialTabsUi()
    {
        SocialTabsPanel.Children.Clear();
        _socialTabButtons.Clear();

        foreach (var net in SocialNetworks)
        {
            var panel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            panel.Children.Add(new System.Windows.Shapes.Ellipse { Width = 7, Height = 7, Fill = BrushFromHex(net.AccentHex), Margin = new Thickness(0, 0, 6, 0) });
            panel.Children.Add(new TextBlock { Text = net.Label, FontSize = 12 });

            var btn = new Button
            {
                Content = panel,
                Style = (Style)FindResource("StudioSecondaryButtonStyle"),
                Padding = new Thickness(10, 5, 10, 5),
                Margin = new Thickness(0, 0, 6, 0)
            };

            string key = net.Key;
            btn.Click += async (_, _) => await ActivateSocialTabAsync(key);
            _socialTabButtons[key] = btn;
            SocialTabsPanel.Children.Add(btn);
        }
    }

    private async Task ActivateSocialTabAsync(string key)
    {
        _activeSocialKey = key;

        foreach (var kv in _socialTabButtons)
        {
            bool active = kv.Key == key;
            kv.Value.Background = BrushFromHex(active ? "#251B42" : "#141925");
            kv.Value.BorderBrush = BrushFromHex(active ? "#9146FF" : "#232B3E");
        }

        foreach (var kv in _socialViews)
            kv.Value.Visibility = kv.Key == key ? Visibility.Visible : Visibility.Collapsed;

        if (!_socialViews.TryGetValue(key, out var view))
        {
            var net = SocialNetworks.First(n => n.Key == key);
            view = new WebView2();
            _socialViews[key] = view;
            PrimarySocialContainer.Children.Add(view);

            if (_webViewEnv != null)
            {
                SetStatus($"A iniciar {net.Label}...");
                await InitializeWebViewAsync(view, net.Url);
                SetStatus($"{net.Label} pronto (sessao persistente ativa).");
            }
        }
        else if (view.CoreWebView2 != null)
        {
            try { view.CoreWebView2.Resume(); } catch { }
        }
    }

    private async Task InitializeWebViewAsync(WebView2 view, string initialUrl)
    {
        if (_webViewEnv == null) return;
        var ctrlOpts = _webViewEnv.CreateCoreWebView2ControllerOptions();
        ctrlOpts.DefaultBackgroundColor = System.Drawing.Color.FromArgb(255, 11, 13, 18);

        await view.EnsureCoreWebView2Async(_webViewEnv, ctrlOpts);
        if (view.CoreWebView2 == null) return;

        view.CoreWebView2.Profile.PreferredColorScheme = CoreWebView2PreferredColorScheme.Dark;
        view.CoreWebView2.Settings.IsStatusBarEnabled = false;
        view.CoreWebView2.Navigate(initialUrl);
    }

    private ContextMenu BuildSplitPickerMenu()
    {
        var menu = new ContextMenu();
        foreach (var net in SocialNetworks)
        {
            var item = new MenuItem { Header = $"Painel direito: {net.Label}" };
            string key = net.Key;
            item.Click += async (_, _) => { _splitSocialKey = key; _isSplitEnabled = true; await UpdateSplitViewAsync(); };
            menu.Items.Add(item);
        }
        return menu;
    }

    private async void SocialSplitToggleBtn_Click(object sender, RoutedEventArgs e)
    {
        _isSplitEnabled = !_isSplitEnabled;
        await UpdateSplitViewAsync();
    }

    private void PickSplitNetworkBtn_Click(object sender, RoutedEventArgs e)
    {
        if (SocialSplitToggleBtn.ContextMenu != null)
        {
            SocialSplitToggleBtn.ContextMenu.PlacementTarget = sender as UIElement;
            SocialSplitToggleBtn.ContextMenu.IsOpen = true;
        }
    }

    private async Task UpdateSplitViewAsync()
    {
        var net = SocialNetworks.First(n => n.Key == _splitSocialKey);
        SplitHeaderText.Text = $"PAINEL SECUNDARIO: {net.Label}";
        SocialSplitToggleBtn.Content = _isSplitEnabled ? "SPLIT: ON" : "SPLIT: OFF";
        SocialSplitToggleBtn.BorderBrush = BrushFromHex(_isSplitEnabled ? "#9146FF" : "#2C364E");

        if (_isSplitEnabled)
        {
            SplitterSocialCol.Width = new GridLength(4);
            SecondarySocialCol.Width = new GridLength(1, GridUnitType.Star);

            if (_splitWebView == null)
            {
                _splitWebView = new WebView2();
                SecondaryBrowserHost.Children.Add(_splitWebView);
                await InitializeWebViewAsync(_splitWebView, net.Url);
            }
            else if (_splitWebView.CoreWebView2 != null)
            {
                try { _splitWebView.CoreWebView2.Resume(); } catch { }
                _splitWebView.CoreWebView2.Navigate(net.Url);
            }
        }
        else
        {
            SplitterSocialCol.Width = new GridLength(0);
            SecondarySocialCol.Width = new GridLength(0);
            if (_splitWebView?.CoreWebView2 != null)
            {
                try { await _splitWebView.CoreWebView2.TrySuspendAsync(); } catch { }
            }
        }
    }

    private async void SocialHibernateBtn_Click(object sender, RoutedEventArgs e)
    {
        int count = 0;
        foreach (var kv in _socialViews)
        {
            if (kv.Key == _activeSocialKey) continue;
            if (kv.Value.CoreWebView2 != null && kv.Value.Visibility != Visibility.Visible)
            {
                try { if (await kv.Value.CoreWebView2.TrySuspendAsync()) count++; } catch { }
            }
        }
        SetStatus(count > 0 ? $"{count} rede(s) hibernada(s)." : "Nenhuma rede inativa para hibernar.");
    }

    private void SocialBackBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_socialViews.TryGetValue(_activeSocialKey, out var v) && v.CoreWebView2?.CanGoBack == true)
            v.CoreWebView2.GoBack();
    }

    private void SocialForwardBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_socialViews.TryGetValue(_activeSocialKey, out var v) && v.CoreWebView2?.CanGoForward == true)
            v.CoreWebView2.GoForward();
    }

    private void SocialReloadBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_socialViews.TryGetValue(_activeSocialKey, out var v))
            v.CoreWebView2?.Reload();
    }

    private void SocialExternalBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_socialViews.TryGetValue(_activeSocialKey, out var v) && v.CoreWebView2?.Source is { Length: > 0 } url)
            OpenExternalUrl(url);
    }

    private void RenderReports()
    {
        ReportsListPanel.Children.Clear();
        ReportsCountText.Text = _config.Reports.Count.ToString();
        ReportsTotalHoursText.Text = $"{_config.Reports.Sum(r => r.Duration.TotalHours):0.0} h";
        ReportsTotalSubsText.Text = _config.Reports.Sum(r => r.NewSubs + r.GiftSubs).ToString();
        ReportsTotalDonationsText.Text = $"{_config.Reports.Sum(r => r.DonationsAmount):0.00} {_config.DefaultCurrency}";
        RenderReportsTrendChart();
        RenderCategoryAnalytics();

        if (_config.Reports.Count == 0)
        {
            ReportsListPanel.Children.Add(new TextBlock
            {
                Text = "Ainda nao existem relatorios guardados.",
                Foreground = BrushFromHex("#64748B"),
                FontSize = 12.5
            });
            return;
        }

        foreach (var r in _config.Reports)
        {
            var card = new Border
            {
                Background = BrushFromHex("#0F121A"),
                BorderBrush = BrushFromHex("#232B3E"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14, 12, 14, 12),
                Margin = new Thickness(0, 0, 0, 10)
            };

            var row = new DockPanel();
            var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(actions, Dock.Right);

            var exportBtn = new Button
            {
                Content = "Exportar HTML",
                Style = (Style)FindResource("StudioPrimaryButtonStyle"),
                Padding = new Thickness(10, 5, 10, 5),
                Margin = new Thickness(0, 0, 6, 0)
            };
            exportBtn.Click += (_, _) => { var file = StudioServices.ExportReportHtml(r, _config.TwitchChannel); OpenExternalUrl(file); };

            var discordBtn = new Button
            {
                Content = "Discord",
                Style = (Style)FindResource("StudioSecondaryButtonStyle"),
                Padding = new Thickness(10, 5, 10, 5),
                Margin = new Thickness(0, 0, 6, 0)
            };
            discordBtn.Click += async (_, _) => { var (ok, msg) = await StudioServices.SendReportDiscordAsync(_config, r); SetStatus(msg, isWarning: !ok); };

            AddIntelligenceReportButtons(actions, r);
            actions.Children.Add(exportBtn);
            actions.Children.Add(discordBtn);
            actions.Children.Add(MakeMiniDeleteButton(() => { _config.Reports.Remove(r); StudioStore.Save(_config); RenderReports(); }));
            row.Children.Add(actions);

            var info = new StackPanel();
            info.Children.Add(new TextBlock { Text = string.IsNullOrWhiteSpace(r.Title) ? "Sessao sem titulo" : r.Title, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = BrushFromHex("#F1F5F9") });
            info.Children.Add(new TextBlock
            {
                Text = $"{r.StartedAt:dd/MM/yyyy HH:mm}  •  {(int)r.Duration.TotalHours}h {r.Duration.Minutes:D2}m  •  Pico: {r.PeakViewers}  •  Follows: +{r.NewFollows}  •  Subs: {r.NewSubs + r.GiftSubs}  •  Bits: {r.BitsTotal}  •  Doacoes: {r.DonationsAmount:0.00} {r.Currency}",
                FontSize = 11.5,
                Foreground = BrushFromHex("#94A3B8"),
                Margin = new Thickness(0, 3, 0, 0)
            });

            row.Children.Add(info);
            card.Child = row;
            ReportsListPanel.Children.Add(card);
        }
    }

    private void SaveSettingsBtn_Click(object sender, RoutedEventArgs e)
    {
        _config.TwitchChannel = CfgChannelBox.Text.Trim();
        _config.GoingLiveTemplate = CfgGoingLiveTemplateBox.Text.Trim();
        _config.DiscordWebhookUrl = CfgDiscordWebhookBox.Text.Trim();
        _config.TwitchClientId = CfgTwitchClientIdBox.Text.Trim();
        _config.ObsWebSocketUrl = CfgObsUrlBox.Text.Trim();
        _config.ObsPassword = CfgObsPasswordBox.Password;
        _config.StreamElementsChannelId = CfgSeChannelIdBox.Text.Trim();
        _config.StreamElementsJwtToken = CfgSeJwtBox.Password.Trim();
        _config.AutoExportReportHtml = CfgAutoExportHtmlCheck.IsChecked == true;
        _config.AutoSendReportToDiscord = CfgAutoSendDiscordCheck.IsChecked == true;

        StudioStore.Save(_config);
        SavePolishSettings();
        UpdateSidebarChannelLabel();
        SetStatus("Definicoes guardadas com sucesso.");
    }

    private async void TestWebhookBtn_Click(object sender, RoutedEventArgs e)
    {
        _config.DiscordWebhookUrl = CfgDiscordWebhookBox.Text.Trim();
        _config.TwitchChannel = CfgChannelBox.Text.Trim();
        StudioStore.Save(_config);
        var (ok, msg) = await StudioServices.SendGoingLiveDiscordAsync(_config);
        SetStatus(msg, isWarning: !ok);
    }

    private void OpenDataFolderBtn_Click(object sender, RoutedEventArgs e)
        => OpenExternalUrl(StudioStore.BaseFolder);

    private async void RamTimer_Tick(object? sender, EventArgs e)
    {
        int[] wvPids = Array.Empty<int>();
        try { if (_webViewEnv != null) wvPids = _webViewEnv.GetProcessInfos().Select(p => p.ProcessId).Distinct().ToArray(); } catch { }

        long mb = await Task.Run(() =>
        {
            long bytes = 0;
            try { using var me = Process.GetCurrentProcess(); bytes += me.WorkingSet64; } catch { }
            foreach (var pid in wvPids) { try { using var p = Process.GetProcessById(pid); bytes += p.WorkingSet64; } catch { } }
            return bytes / (1024L * 1024L);
        });
        FooterRamText.Text = $"RAM: {mb:N0} MB";
    }

    private void SetStatus(string msg, bool isWarning = false)
    {
        FooterStatusText.Text = msg;
        FooterStatusDot.Fill = BrushFromHex(isWarning ? "#F59E0B" : "#10B981");
    }

    private Button MakeMiniDeleteButton(Action onDelete)
    {
        var btn = new Button
        {
            Content = "×", Width = 24, Height = 24, Padding = new Thickness(0), FontSize = 14,
            Style = (Style)FindResource("StudioSecondaryButtonStyle"),
            Foreground = BrushFromHex("#F87171"), ToolTip = "Remover"
        };
        btn.Click += (_, _) => onDelete();
        return btn;
    }

    private static void OpenExternalUrl(string target)
    {
        try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); } catch { }
    }

    private static SolidColorBrush BrushFromHex(string hex)
    {
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        brush.Freeze();
        return brush;
    }

    private void MinimizeBtn_Click(object sender, RoutedEventArgs e) { if (_config.MinimizeToTray) HideToTray(); else WindowState = WindowState.Minimized; }

    private void MaximizeBtn_Click(object sender, RoutedEventArgs e)
        => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void CloseBtn_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_StateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized) { if (_config.MinimizeToTray) HideToTray(); return; }
        _lastVisibleState = WindowState;
        bool max = WindowState == WindowState.Maximized;
        RootFrame.Margin = max ? new Thickness(7) : new Thickness(0);
        MaximizePath.Data = Geometry.Parse(max ? "M2,4 H8 V10 H2 Z M4,4 V2 H10 V8 H8" : "M1,1 H9 V9 H1 Z");
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (!_isExplicitExit && _config.CloseToTray)
        {
            e.Cancel = true;
            HideToTray();
            return;
        }
        _sessionTimer.Stop();
        _ramTimer.Stop();
        SaveStreamFields();
        DisposeLiveEngines();
        DisposeStreamElements();
        DisposeProLive();
        DisposeGrowthHub();
        DisposeRemoteServer();
        DisposeAudioAndMedia();
        DisposeContentIntelligence();

        foreach (var v in _socialViews.Values) v.Dispose();
        _splitWebView?.Dispose();
        TrayIcon?.Dispose();
    }
}




