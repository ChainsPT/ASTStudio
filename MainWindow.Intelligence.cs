using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using ASTStudio.Models;

namespace ASTStudio;

public partial class MainWindow
{
    private readonly List<StreamClipEntry> _currentSessionClips = new();
    private readonly DispatcherTimer _chatTimersScheduler = new();
    private readonly Dictionary<string, DateTime> _chatTimerLastSentUtc = new();
    private string _selectedChatTimerColor = "purple";

    private void InitializeContentIntelligence()
    {
        UpdateSessionClipsButtonUi();
        UpdateChatTimerColorPillsUi();
        UpdateChatTimersMasterBtnUi();
        RenderCategoryAnalytics();
        RenderChatTimers();

        _chatTimersScheduler.Interval = TimeSpan.FromSeconds(30);
        _chatTimersScheduler.Tick += async (_, _) => await ProcessDueChatTimersAsync();
        _chatTimersScheduler.Start();
    }

    private void DisposeContentIntelligence()
    {
        _chatTimersScheduler.Stop();
    }

    // ==================== 1. GALERIA DE CLIPS ====================

    private void ResetSessionClips()
    {
        _currentSessionClips.Clear();
        UpdateSessionClipsButtonUi();
    }

    private void RegisterSessionClip(string editUrl, string title)
    {
        if (string.IsNullOrWhiteSpace(editUrl)) return;

        string offset = _isSessionRunning
            ? $"{(int)(DateTime.Now - _sessionStartedAt).TotalHours:D2}:{(DateTime.Now - _sessionStartedAt).Minutes:D2}:{(DateTime.Now - _sessionStartedAt).Seconds:D2}"
            : DateTime.Now.ToString("HH:mm:ss");

        _currentSessionClips.Insert(0, new StreamClipEntry
        {
            Title = string.IsNullOrWhiteSpace(title) ? "Clip da Live" : title.Trim(),
            EditUrl = editUrl.Trim(),
            OffsetText = offset,
            CreatedAt = DateTime.Now
        });

        UpdateSessionClipsButtonUi();
    }

    private void UpdateSessionClipsButtonUi()
    {
        if (DashSessionClipsBtn == null) return;
        DashSessionClipsBtn.Content = $"Clips ({_currentSessionClips.Count})";
        DashSessionClipsBtn.BorderBrush = BrushFromHex(_currentSessionClips.Count > 0 ? "#10B981" : "#2C364E");
    }

    private void OpenCurrentSessionClipsBtn_Click(object sender, RoutedEventArgs e)
    {
        ShowSessionClipsDialog("Clips da Sessao Atual", _currentSessionClips, persistConfig: false);
        UpdateSessionClipsButtonUi();
    }

    private void AddIntelligenceReportButtons(StackPanel actions, StreamSessionReport report)
    {
        var r = report;
        var ytBtn = new Button
        {
            Content = "Capitulos YT",
            Style = (Style)FindResource("StudioSecondaryButtonStyle"),
            BorderBrush = BrushFromHex("#EF4444"),
            Padding = new Thickness(9, 5, 9, 5),
            Margin = new Thickness(0, 0, 6, 0),
            ToolTip = "Gerar timestamps e descricao pronta para colar no YouTube"
        };
        ytBtn.Click += (_, _) => ShowYouTubeChaptersDialog(r);

        int clipCount = r.Clips?.Count ?? 0;
        var clipsBtn = new Button
        {
            Content = $"Clips ({clipCount})",
            Style = (Style)FindResource("StudioSecondaryButtonStyle"),
            BorderBrush = BrushFromHex(clipCount > 0 ? "#10B981" : "#2C364E"),
            Padding = new Thickness(9, 5, 9, 5),
            Margin = new Thickness(0, 0, 6, 0),
            ToolTip = "Abrir galeria de clips guardados nesta sessao"
        };
        clipsBtn.Click += (_, _) =>
        {
            r.Clips ??= new();
            ShowSessionClipsDialog($"Clips — {r.Title}", r.Clips, persistConfig: true);
            RenderReports();
        };

        actions.Children.Add(ytBtn);
        actions.Children.Add(clipsBtn);
    }

    // ==================== 2. GERADOR DE CAPITULOS YOUTUBE ====================

    private void ShowYouTubeChaptersDialog(StreamSessionReport report)
    {
        string chapters = ContentIntelligenceService.BuildYouTubeChapters(report);
        string fullDesc = ContentIntelligenceService.BuildYouTubeDescription(report, _config.TwitchChannel);

        var dlg = new Window
        {
            Title = "Capitulos para YouTube",
            Width = 600,
            Height = 520,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            Background = BrushFromHex("#0B0D12"),
            Owner = this
        };

        var chaptersBox = new TextBox
        {
            Style = (Style)FindResource("StudioTextBoxStyle"),
            Text = chapters,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalContentAlignment = VerticalAlignment.Top,
            FontFamily = new FontFamily("Consolas"),
            Height = 155,
            Margin = new Thickness(0, 0, 0, 12)
        };

        var descBox = new TextBox
        {
            Style = (Style)FindResource("StudioTextBoxStyle"),
            Text = fullDesc,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalContentAlignment = VerticalAlignment.Top,
            FontFamily = new FontFamily("Consolas"),
            Height = 175,
            Margin = new Thickness(0, 0, 0, 12)
        };

        var copyChaptersBtn = new Button { Content = "Copiar So Capitulos", Style = (Style)FindResource("StudioPrimaryButtonStyle"), Margin = new Thickness(0, 0, 8, 0) };
        copyChaptersBtn.Click += (_, _) => { Clipboard.SetText(chaptersBox.Text); SetStatus("Capitulos YouTube copiados!"); };

        var copyFullBtn = new Button { Content = "Copiar Descricao Completa", Style = (Style)FindResource("StudioSecondaryButtonStyle"), BorderBrush = BrushFromHex("#10B981"), Margin = new Thickness(0, 0, 8, 0) };
        copyFullBtn.Click += (_, _) => { Clipboard.SetText(descBox.Text); SetStatus("Descricao completa para YouTube copiada!"); };

        var saveTxtBtn = new Button { Content = "Guardar .txt", Style = (Style)FindResource("StudioSecondaryButtonStyle") };
        saveTxtBtn.Click += (_, _) =>
        {
            var sfd = new SaveFileDialog { Filter = "Ficheiro de Texto (*.txt)|*.txt", FileName = $"YouTube_Capitulos_{report.StartedAt:yyyyMMdd}.txt" };
            if (sfd.ShowDialog(dlg) == true)
            {
                System.IO.File.WriteAllText(sfd.FileName, descBox.Text);
                SetStatus($"Capitulos exportados para {sfd.FileName}");
            }
        };

        var closeBtn = new Button { Content = "Fechar", Style = (Style)FindResource("StudioSecondaryButtonStyle") };
        closeBtn.Click += (_, _) => dlg.Close();

        var footer = new DockPanel();
        DockPanel.SetDock(closeBtn, Dock.Right);
        footer.Children.Add(closeBtn);
        var leftBtns = new StackPanel { Orientation = Orientation.Horizontal };
        leftBtns.Children.Add(copyChaptersBtn);
        leftBtns.Children.Add(copyFullBtn);
        leftBtns.Children.Add(saveTxtBtn);
        footer.Children.Add(leftBtns);

        var sp = new StackPanel();
        sp.Children.Add(new TextBlock { Text = "GERADOR DE CAPITULOS YOUTUBE", FontFamily = new FontFamily("Consolas"), FontSize = 13, FontWeight = FontWeights.Bold, Foreground = BrushFromHex("#EF4444"), Margin = new Thickness(0, 0, 0, 3) });
        sp.Children.Add(new TextBlock { Text = $"{report.Title}  •  {report.Markers.Count} marcador(es)", FontSize = 11.5, Foreground = BrushFromHex("#94A3B8"), Margin = new Thickness(0, 0, 0, 12) });
        sp.Children.Add(new TextBlock { Text = "TIMESTAMPS PRONTOS PARA O YOUTUBE (COLAR NA DESCRICAO)", FontFamily = new FontFamily("Consolas"), FontSize = 10, Foreground = BrushFromHex("#A970FF"), Margin = new Thickness(0, 0, 0, 4) });
        sp.Children.Add(chaptersBox);
        sp.Children.Add(new TextBlock { Text = "DESCRICAO COMPLETA DO VOD (COM LINK TWITCH E CLIPS)", FontFamily = new FontFamily("Consolas"), FontSize = 10, Foreground = BrushFromHex("#10B981"), Margin = new Thickness(0, 0, 0, 4) });
        sp.Children.Add(descBox);
        sp.Children.Add(footer);

        dlg.Content = new Border
        {
            Background = BrushFromHex("#0F121A"),
            BorderBrush = BrushFromHex("#EF4444"),
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(18),
            Child = sp
        };

        dlg.ShowDialog();
    }

    private void ShowSessionClipsDialog(string headerTitle, List<StreamClipEntry> clips, bool persistConfig)
    {
        var dlg = new Window
        {
            Title = headerTitle,
            Width = 600,
            Height = 470,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            Background = BrushFromHex("#0B0D12"),
            Owner = this
        };

        var listPanel = new StackPanel();
        var titleBox = new TextBox { Style = (Style)FindResource("StudioTextBoxStyle"), ToolTip = "Descricao do clip (ex: Clutch 1v4)" };
        var urlBox = new TextBox { Style = (Style)FindResource("StudioTextBoxStyle"), ToolTip = "URL do clip Twitch (https://clips.twitch.tv/...)" };

        void Rebuild()
        {
            listPanel.Children.Clear();
            if (clips.Count == 0)
            {
                listPanel.Children.Add(new TextBlock
                {
                    Text = "Ainda nao existem clips nesta lista. Os clips criados pelo botao 'Criar Clip', Ctrl+Shift+C ou AST Remote aparecem aqui automaticamente.",
                    Foreground = BrushFromHex("#64748B"),
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 8, 0, 0)
                });
                return;
            }

            foreach (var cItem in clips.ToList())
            {
                var c = cItem;
                var card = new Border
                {
                    Background = BrushFromHex("#141925"),
                    BorderBrush = BrushFromHex("#232B3E"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(10, 8, 10, 8),
                    Margin = new Thickness(0, 0, 0, 7)
                };

                var row = new DockPanel();
                var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(btns, Dock.Right);

                var copyB = new Button { Content = "Copiar", Style = (Style)FindResource("StudioSecondaryButtonStyle"), Padding = new Thickness(8, 3, 8, 3), FontSize = 10.5, Margin = new Thickness(0, 0, 5, 0) };
                copyB.Click += (_, _) => { Clipboard.SetText(c.EditUrl); SetStatus("Link do clip copiado!"); };

                var openB = new Button { Content = "Abrir", Style = (Style)FindResource("StudioPrimaryButtonStyle"), Padding = new Thickness(8, 3, 8, 3), FontSize = 10.5, Margin = new Thickness(0, 0, 5, 0) };
                openB.Click += (_, _) => OpenExternalUrl(c.EditUrl);

                btns.Children.Add(copyB);
                btns.Children.Add(openB);
                btns.Children.Add(MakeMiniDeleteButton(() =>
                {
                    clips.Remove(c);
                    if (persistConfig) StudioStore.Save(_config);
                    Rebuild();
                }));
                row.Children.Add(btns);

                var info = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };
                info.Children.Add(new TextBlock { Text = $"[{c.OffsetText}]  {c.Title}", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = BrushFromHex("#F1F5F9") });
                info.Children.Add(new TextBlock { Text = c.EditUrl, FontFamily = new FontFamily("Consolas"), FontSize = 10.5, Foreground = BrushFromHex("#A970FF"), TextTrimming = TextTrimming.CharacterEllipsis });
                row.Children.Add(info);

                card.Child = row;
                listPanel.Children.Add(card);
            }
        }

        var addBtn = new Button { Content = "+ Guardar Clip", Style = (Style)FindResource("StudioPrimaryButtonStyle"), Margin = new Thickness(6, 0, 0, 0) };
        addBtn.Click += (_, _) =>
        {
            string url = urlBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(url)) return;
            clips.Insert(0, new StreamClipEntry
            {
                Title = string.IsNullOrWhiteSpace(titleBox.Text) ? "Clip Manual" : titleBox.Text.Trim(),
                EditUrl = url,
                OffsetText = DateTime.Now.ToString("HH:mm:ss"),
                CreatedAt = DateTime.Now
            });
            titleBox.Clear();
            urlBox.Clear();
            if (persistConfig) StudioStore.Save(_config);
            Rebuild();
        };

        var addGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        addGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        addGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
        addGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
        addGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(titleBox, 0);
        Grid.SetColumn(urlBox, 2);
        Grid.SetColumn(addBtn, 3);
        addGrid.Children.Add(titleBox);
        addGrid.Children.Add(urlBox);
        addGrid.Children.Add(addBtn);

        var closeBtn = new Button { Content = "Fechar", Style = (Style)FindResource("StudioSecondaryButtonStyle"), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        closeBtn.Click += (_, _) => dlg.Close();

        var root = new DockPanel();
        var top = new StackPanel();
        top.Children.Add(new TextBlock { Text = headerTitle.ToUpperInvariant(), FontFamily = new FontFamily("Consolas"), FontSize = 13, FontWeight = FontWeights.Bold, Foreground = BrushFromHex("#10B981"), Margin = new Thickness(0, 0, 0, 10) });
        top.Children.Add(addGrid);
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(closeBtn, Dock.Bottom);
        root.Children.Add(top);
        root.Children.Add(closeBtn);
        root.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = listPanel });

        Rebuild();

        dlg.Content = new Border
        {
            Background = BrushFromHex("#0F121A"),
            BorderBrush = BrushFromHex("#10B981"),
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(18),
            Child = root
        };

        dlg.ShowDialog();
    }

    // ==================== 3. ANALISE POR JOGO / CATEGORIA ====================

    private void RenderCategoryAnalytics()
    {
        if (CategoryAnalyticsPanel == null) return;
        CategoryAnalyticsPanel.Children.Clear();

        var stats = ContentIntelligenceService.ComputeCategoryAnalytics(_config.Reports, _config.DefaultCurrency);
        if (stats.Count == 0)
        {
            CategoryBestBadgeText.Text = "Sem dados ainda";
            CategoryAnalyticsPanel.Children.Add(new TextBlock
            {
                Text = "Assim que gravares sessoes, o AST Studio compara automaticamente o desempenho de cada jogo ou categoria (media de viewers, follows/hora, subs e doacoes).",
                Foreground = BrushFromHex("#64748B"),
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap
            });
            return;
        }

        var top = stats[0];
        CategoryBestBadgeText.Text = $"Melhor categoria: {top.Category} ({top.AverageViewers:0.0} viewers med.)";

        double maxAvg = Math.Max(1.0, stats.Max(s => s.AverageViewers));

        foreach (var st in stats.Take(8))
        {
            bool isBest = ReferenceEquals(st, top);
            double barPct = Math.Min(100.0, (st.AverageViewers / maxAvg) * 100.0);

            var card = new Border
            {
                Background = BrushFromHex("#0F121A"),
                BorderBrush = BrushFromHex(isBest ? "#9146FF" : "#232B3E"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(12, 9, 12, 9),
                Margin = new Thickness(0, 0, 0, 8)
            };

            var stack = new StackPanel();
            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 5) };

            header.Children.Add(new TextBlock
            {
                Text = $"Media: {st.AverageViewers:0.0}  •  Pico: {st.PeakViewers}  •  Follows/h: {st.FollowsPerHour:0.0}  •  Subs: {st.TotalSubsAndGifts}  •  Doacoes: {st.TotalDonations:0.00} {st.Currency}",
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11,
                Foreground = BrushFromHex("#CBD5E1"),
                VerticalAlignment = VerticalAlignment.Center
            });
            DockPanel.SetDock(header.Children[0], Dock.Right);

            var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (isBest)
            {
                left.Children.Add(new Border
                {
                    Background = BrushFromHex("#9146FF"),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(6, 1, 6, 1),
                    Margin = new Thickness(0, 0, 8, 0),
                    Child = new TextBlock { Text = "TOP", FontFamily = new FontFamily("Consolas"), FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White }
                });
            }
            left.Children.Add(new TextBlock { Text = st.Category, FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = BrushFromHex("#F1F5F9") });
            left.Children.Add(new TextBlock { Text = $"  ({st.SessionsCount} live(s) • {st.TotalHours:0.1}h)", FontSize = 11.5, Foreground = BrushFromHex("#94A3B8"), VerticalAlignment = VerticalAlignment.Center });
            header.Children.Add(left);

            stack.Children.Add(header);
            stack.Children.Add(new ProgressBar
            {
                Minimum = 0,
                Maximum = 100,
                Value = barPct,
                Height = 6,
                Background = BrushFromHex("#1A2132"),
                Foreground = BrushFromHex(isBest ? "#A970FF" : "#10B981"),
                BorderThickness = new Thickness(0)
            });

            card.Child = stack;
            CategoryAnalyticsPanel.Children.Add(card);
        }
    }

    // ==================== 4. TIMERS AUTOMATICOS NO CHAT DA TWITCH ====================

    private void TimerColorBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is string color)
        {
            _selectedChatTimerColor = color;
            UpdateChatTimerColorPillsUi();
        }
    }

    private void UpdateChatTimerColorPillsUi()
    {
        if (TimerColorPurpleBtn == null) return;
        TimerColorPurpleBtn.BorderBrush = BrushFromHex(_selectedChatTimerColor == "purple" ? "#9146FF" : "#2C364E");
        TimerColorBlueBtn.BorderBrush = BrushFromHex(_selectedChatTimerColor == "blue" ? "#38BDF8" : "#2C364E");
        TimerColorGreenBtn.BorderBrush = BrushFromHex(_selectedChatTimerColor == "green" ? "#10B981" : "#2C364E");
        TimerColorOrangeBtn.BorderBrush = BrushFromHex(_selectedChatTimerColor == "orange" ? "#F59E0B" : "#2C364E");
    }

    private void ToggleMasterChatTimersBtn_Click(object sender, RoutedEventArgs e)
    {
        _proConfig.ChatTimersEnabled = !_proConfig.ChatTimersEnabled;
        StudioProStore.Save(_proConfig);
        UpdateChatTimersMasterBtnUi();
        SetStatus(_proConfig.ChatTimersEnabled
            ? "Timers automaticos do chat ativados."
            : "Timers automaticos do chat pausados.");
    }

    private void UpdateChatTimersMasterBtnUi()
    {
        if (ToggleMasterChatTimersBtn == null) return;
        ToggleMasterChatTimersBtn.Content = _proConfig.ChatTimersEnabled ? "TIMERS: ON" : "TIMERS: OFF";
        ToggleMasterChatTimersBtn.BorderBrush = BrushFromHex(_proConfig.ChatTimersEnabled ? "#10B981" : "#2C364E");
    }

    private void AddChatTimerBtn_Click(object sender, RoutedEventArgs e)
    {
        string msg = NewChatTimerMsgBox.Text.Trim();
        if (string.IsNullOrEmpty(msg)) return;

        string name = string.IsNullOrWhiteSpace(NewChatTimerNameBox.Text) ? "Aviso Automatico" : NewChatTimerNameBox.Text.Trim();
        int.TryParse(NewChatTimerMinsBox.Text.Trim(), out int mins);
        if (mins < 5) mins = 20;

        _proConfig.ChatTimers.Add(new ChatTimerRule
        {
            Name = name,
            Message = msg,
            IntervalMinutes = mins,
            Color = _selectedChatTimerColor,
            IsEnabled = true,
            OnlyWhenLive = NewChatTimerOnlyLiveCheck.IsChecked == true
        });

        NewChatTimerNameBox.Clear();
        NewChatTimerMsgBox.Clear();
        StudioProStore.Save(_proConfig);
        RenderChatTimers();
        SetStatus($"Timer '{name}' criado (envio a cada {mins} min).");
    }

    private async Task ProcessDueChatTimersAsync()
    {
        if (!_proConfig.ChatTimersEnabled) return;
        if (!_config.IsTwitchAuthenticated || string.IsNullOrEmpty(_config.TwitchUserId)) return;

        bool isLive = _twitchStreamCurrentlyLive || _isSessionRunning;
        DateTime now = DateTime.UtcNow;

        foreach (var timer in _proConfig.ChatTimers.ToList())
        {
            if (!timer.IsEnabled || string.IsNullOrWhiteSpace(timer.Message)) continue;
            if (timer.OnlyWhenLive && !isLive) continue;

            int intervalMins = Math.Max(5, timer.IntervalMinutes);
            if (!_chatTimerLastSentUtc.TryGetValue(timer.Id, out var lastUtc))
            {
                // Marca inicio da contagem para nao disparar tudo ao mesmo segundo ao abrir a app
                _chatTimerLastSentUtc[timer.Id] = now;
                continue;
            }

            if ((now - lastUtc).TotalMinutes >= intervalMins)
            {
                _chatTimerLastSentUtc[timer.Id] = now;
                await SendChatTimerNowAsync(timer, manual: false);
                break; // Max 1 anuncio por ciclo de 30s para evitar spam no chat
            }
        }
    }

    private async Task SendChatTimerNowAsync(ChatTimerRule rule, bool manual)
    {
        if (!_config.IsTwitchAuthenticated || string.IsNullOrEmpty(_config.TwitchUserId))
        {
            if (manual) SetStatus("Liga primeiro a tua conta Twitch em Definicoes.", isWarning: true);
            return;
        }

        var (ok, resp) = await TwitchBroadcasterActions.SendAnnouncementAsync(
            _config.TwitchClientId, _config.TwitchAccessToken, _config.TwitchUserId,
            rule.Message, string.IsNullOrWhiteSpace(rule.Color) ? "purple" : rule.Color);

        if (ok) _chatTimerLastSentUtc[rule.Id] = DateTime.UtcNow;
        SetStatus(ok ? $"Timer '{rule.Name}' enviado no chat da Twitch!" : resp, isWarning: !ok);
    }

    private void RenderChatTimers()
    {
        if (ChatTimersListPanel == null) return;
        ChatTimersListPanel.Children.Clear();

        if (_proConfig.ChatTimers.Count == 0)
        {
            ChatTimersListPanel.Children.Add(new TextBlock
            {
                Text = "Sem timers configurados. Cria um timer acima (ex: Discord ou Redes Sociais a cada 25 minutos).",
                Foreground = BrushFromHex("#64748B"),
                FontSize = 12
            });
            return;
        }

        foreach (var tItem in _proConfig.ChatTimers)
        {
            var t = tItem;
            string hex = t.Color switch
            {
                "blue" => "#38BDF8",
                "green" => "#10B981",
                "orange" => "#F59E0B",
                _ => "#9146FF"
            };

            var card = new Border
            {
                Background = BrushFromHex("#0F121A"),
                BorderBrush = BrushFromHex(t.IsEnabled ? hex : "#232B3E"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(12, 9, 12, 9),
                Margin = new Thickness(0, 0, 0, 8)
            };

            var row = new DockPanel();
            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(right, Dock.Right);

            right.Children.Add(new Border
            {
                Background = BrushFromHex("#1A2132"),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(7, 2, 7, 2),
                Margin = new Thickness(0, 0, 6, 0),
                Child = new TextBlock { Text = $"{t.IntervalMinutes}m{(t.OnlyWhenLive ? " • LIVE" : "")}", FontFamily = new FontFamily("Consolas"), FontSize = 10.5, Foreground = BrushFromHex(hex) }
            });

            var sendBtn = new Button
            {
                Content = "Enviar Agora",
                Style = (Style)FindResource("StudioSecondaryButtonStyle"),
                Padding = new Thickness(8, 3, 8, 3),
                FontSize = 10.5,
                Margin = new Thickness(0, 0, 6, 0)
            };
            sendBtn.Click += async (_, _) => await SendChatTimerNowAsync(t, manual: true);
            right.Children.Add(sendBtn);

            right.Children.Add(MakeMiniDeleteButton(() =>
            {
                _proConfig.ChatTimers.Remove(t);
                StudioProStore.Save(_proConfig);
                RenderChatTimers();
            }));
            row.Children.Add(right);

            var left = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
            var cb = new CheckBox
            {
                IsChecked = t.IsEnabled,
                Content = new TextBlock { Text = t.Name, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = BrushFromHex(t.IsEnabled ? "#F1F5F9" : "#64748B") },
                VerticalContentAlignment = VerticalAlignment.Center
            };
            cb.Click += (_, _) =>
            {
                t.IsEnabled = cb.IsChecked == true;
                StudioProStore.Save(_proConfig);
                RenderChatTimers();
            };
            left.Children.Add(cb);
            left.Children.Add(new TextBlock { Text = t.Message, FontSize = 11.5, Foreground = BrushFromHex("#94A3B8"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(22, 3, 0, 0) });

            row.Children.Add(left);
            card.Child = row;
            ChatTimersListPanel.Children.Add(card);
        }
    }
}
