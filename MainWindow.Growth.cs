using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ASTStudio.Models;

namespace ASTStudio;

public partial class MainWindow
{
    private string _currentObsScene = string.Empty;
    private string _selectedGoalMetricType = "Subs";

    private readonly DispatcherTimer _sponsorTimer = new();
    private string? _activeSponsorTimerId;
    private int _sponsorSecondsRemaining;

    private void InitializeGrowthHub()
    {
        _obsService.StateUpdated += st => _currentObsScene = st.CurrentScene;

        _twitchService.SessionMetricDelta += (follows, subs, gifts, _, _) => Dispatcher.Invoke(() =>
            ApplyLiveGoalDelta(follows, subs + gifts, 0m));

        _seService.DonationReceived += entry => Dispatcher.Invoke(() =>
            ApplyLiveGoalDelta(0, 0, entry.Amount));

        _sponsorTimer.Interval = TimeSpan.FromSeconds(1);
        _sponsorTimer.Tick += SponsorTimer_Tick;

        UpdateGoalMetricPillsUi();
        RenderPresets();
        RenderGoals();
        RenderSponsors();
        RenderScheduleEditor();
    }

    private void DisposeGrowthHub()
    {
        _sponsorTimer.Stop();
    }

    // ==================== 1. PRESETS DE STREAM ====================

    private void SavePresetBtn_Click(object sender, RoutedEventArgs e)
    {
        SaveStreamFields();
        var (ok, name, obsScene) = PromptNewPresetDialog(
            string.IsNullOrWhiteSpace(_config.CurrentCategory) ? "Novo Preset" : _config.CurrentCategory,
            _currentObsScene);

        if (!ok || string.IsNullOrWhiteSpace(name)) return;

        var existing = _proConfig.Presets.FirstOrDefault(p =>
            string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

        if (existing != null)
        {
            existing.Title = _config.CurrentTitle;
            existing.Category = _config.CurrentCategory;
            existing.Tags = _config.CurrentTags;
            existing.ObsScene = obsScene;
        }
        else
        {
            _proConfig.Presets.Add(new StreamPreset
            {
                Name = name,
                Title = _config.CurrentTitle,
                Category = _config.CurrentCategory,
                Tags = _config.CurrentTags,
                ObsScene = obsScene
            });
        }

        StudioProStore.Save(_proConfig);
        RenderPresets();
        SetStatus($"Preset '{name}' guardado! Clica nele para mudar Titulo, Categoria, Tags e Cena OBS num clique.");
    }

    private async Task ApplyStreamPresetAsync(StreamPreset preset)
    {
        StreamTitleBox.Text = preset.Title;
        StreamCategoryBox.Text = preset.Category;
        StreamTagsBox.Text = preset.Tags;
        SaveStreamFields();

        var applied = new List<string> { "Local" };

        if (_config.IsTwitchAuthenticated && !string.IsNullOrEmpty(_config.TwitchUserId))
        {
            var (ok, _) = await _twitchService.UpdateChannelInfoAsync(
                _config.TwitchClientId, _config.TwitchAccessToken, _config.TwitchUserId,
                preset.Title, preset.Category, preset.Tags);
            if (ok) applied.Add("Twitch");
        }

        if (_obsService.IsConnected && !string.IsNullOrWhiteSpace(preset.ObsScene))
        {
            await _obsService.SetSceneAsync(preset.ObsScene);
            applied.Add($"OBS ({preset.ObsScene})");
        }

        if (_proConfig.SoundAlertsEnabled)
            _alerts.Play(StudioSoundKind.Confirm);

        SetStatus($"Preset '{preset.Name}' aplicado em: {string.Join(" + ", applied)}.");
    }

    private void RenderPresets()
    {
        StreamPresetsPanel.Children.Clear();
        if (_proConfig.Presets.Count == 0)
        {
            StreamPresetsPanel.Children.Add(new TextBlock
            {
                Text = "Sem presets guardados. Preenche Titulo/Categoria abaixo e clica em '+ Guardar Preset'.",
                FontSize = 11.5,
                Foreground = BrushFromHex("#64748B"),
                VerticalAlignment = VerticalAlignment.Center
            });
            return;
        }

        foreach (var preset in _proConfig.Presets)
        {
            var pill = new Border
            {
                Background = BrushFromHex("#1A2132"),
                BorderBrush = BrushFromHex("#2C364E"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Margin = new Thickness(0, 0, 6, 4),
                Padding = new Thickness(4, 2, 4, 2)
            };

            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            string tip = $"Titulo: {preset.Title}\nCategoria: {preset.Category}\nTags: {preset.Tags}" +
                         (string.IsNullOrWhiteSpace(preset.ObsScene) ? "" : $"\nCena OBS: {preset.ObsScene}");

            var applyBtn = new Button
            {
                Content = string.IsNullOrWhiteSpace(preset.ObsScene) ? preset.Name : $"{preset.Name} • {preset.ObsScene}",
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = BrushFromHex("#F1F5F9"),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(6, 2, 6, 2),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = tip
            };
            var p = preset;
            applyBtn.Click += async (_, _) => await ApplyStreamPresetAsync(p);

            var delBtn = new Button
            {
                Content = "×",
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = BrushFromHex("#94A3B8"),
                FontSize = 13,
                Padding = new Thickness(4, 0, 4, 0),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = "Remover preset"
            };
            delBtn.Click += (_, _) =>
            {
                _proConfig.Presets.Remove(p);
                StudioProStore.Save(_proConfig);
                RenderPresets();
            };

            row.Children.Add(applyBtn);
            row.Children.Add(delBtn);
            pill.Child = row;
            StreamPresetsPanel.Children.Add(pill);
        }
    }

    private (bool Ok, string Name, string ObsScene) PromptNewPresetDialog(string defaultName, string defaultObsScene)
    {
        bool confirmed = false;
        string name = string.Empty;
        string scene = string.Empty;

        var dlg = new Window
        {
            Title = "Guardar Preset de Stream",
            Width = 410,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            Background = BrushFromHex("#0B0D12"),
            Owner = this
        };

        var nameBox = new TextBox { Style = (Style)FindResource("StudioTextBoxStyle"), Text = defaultName, Margin = new Thickness(0, 0, 0, 10) };
        var sceneBox = new TextBox { Style = (Style)FindResource("StudioTextBoxStyle"), Text = defaultObsScene, Margin = new Thickness(0, 0, 0, 14) };
        var saveBtn = new Button { Content = "Guardar Preset", Style = (Style)FindResource("StudioPrimaryButtonStyle") };
        var cancelBtn = new Button { Content = "Cancelar", Style = (Style)FindResource("StudioSecondaryButtonStyle"), Margin = new Thickness(0, 0, 8, 0) };

        saveBtn.Click += (_, _) => { confirmed = true; name = nameBox.Text.Trim(); scene = sceneBox.Text.Trim(); dlg.Close(); };
        cancelBtn.Click += (_, _) => dlg.Close();

        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        btns.Children.Add(cancelBtn);
        btns.Children.Add(saveBtn);

        var sp = new StackPanel();
        sp.Children.Add(new TextBlock { Text = "GUARDAR PRESET DE STREAM", FontFamily = new FontFamily("Consolas"), FontSize = 12, FontWeight = FontWeights.Bold, Foreground = BrushFromHex("#A970FF"), Margin = new Thickness(0, 0, 0, 10) });
        sp.Children.Add(new TextBlock { Text = "NOME DO PRESET (EX: JUST CHATTING, CS2, GTA)", FontFamily = new FontFamily("Consolas"), FontSize = 10, Foreground = BrushFromHex("#94A3B8"), Margin = new Thickness(0, 0, 0, 4) });
        sp.Children.Add(nameBox);
        sp.Children.Add(new TextBlock { Text = "CENA INICIAL DO OBS (OPCIONAL — EXATA)", FontFamily = new FontFamily("Consolas"), FontSize = 10, Foreground = BrushFromHex("#94A3B8"), Margin = new Thickness(0, 0, 0, 4) });
        sp.Children.Add(sceneBox);
        sp.Children.Add(btns);

        dlg.Content = new Border
        {
            Background = BrushFromHex("#141925"),
            BorderBrush = BrushFromHex("#9146FF"),
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(18),
            Child = sp
        };

        dlg.Loaded += (_, _) => { nameBox.Focus(); nameBox.SelectAll(); };
        dlg.ShowDialog();
        return (confirmed, name, scene);
    }

    // ==================== 2. METAS DO CANAL (GOALS) ====================

    private void GoalTypeBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is string mType)
        {
            _selectedGoalMetricType = mType;
            UpdateGoalMetricPillsUi();
        }
    }

    private void UpdateGoalMetricPillsUi()
    {
        if (GoalTypeSubsBtn == null) return;
        GoalTypeSubsBtn.BorderBrush = BrushFromHex(_selectedGoalMetricType == "Subs" ? "#10B981" : "#2C364E");
        GoalTypeFollowsBtn.BorderBrush = BrushFromHex(_selectedGoalMetricType == "Follows" ? "#38BDF8" : "#2C364E");
        GoalTypeDonationsBtn.BorderBrush = BrushFromHex(_selectedGoalMetricType == "Donations" ? "#F59E0B" : "#2C364E");
    }

    private void AddGoalBtn_Click(object sender, RoutedEventArgs e)
    {
        string title = NewGoalTitleBox.Text.Trim();
        if (string.IsNullOrEmpty(title)) return;

        var raw = NewGoalTargetBox.Text.Trim().Replace(',', '.');
        if (!decimal.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal target) || target <= 0)
            target = 50;

        _proConfig.Goals.Add(new StudioGoal
        {
            Title = title,
            MetricType = _selectedGoalMetricType,
            CurrentValue = 0,
            TargetValue = target
        });

        NewGoalTitleBox.Clear();
        StudioProStore.Save(_proConfig);
        RenderGoals();
        SetStatus($"Meta '{title}' criada (sincronizacao automatica ativa).");
    }

    private void ApplyLiveGoalDelta(int follows, int subs, decimal donations)
    {
        bool changed = false;
        foreach (var g in _proConfig.Goals)
        {
            if (g.MetricType == "Follows" && follows > 0) { g.CurrentValue += follows; changed = true; }
            else if (g.MetricType == "Subs" && subs > 0) { g.CurrentValue += subs; changed = true; }
            else if (g.MetricType == "Donations" && donations > 0) { g.CurrentValue += donations; changed = true; }
        }

        if (changed)
        {
            StudioProStore.Save(_proConfig);
            RenderGoals();
        }
    }

    private void RenderGoals()
    {
        if (GoalsListPanel == null) return;
        GoalsListPanel.Children.Clear();

        if (_proConfig.Goals.Count == 0)
        {
            GoalsListPanel.Children.Add(new TextBlock
            {
                Text = "Sem metas definidas. Cria uma meta de Subs, Follows ou Doacoes acima.",
                Foreground = BrushFromHex("#64748B"),
                FontSize = 12
            });
            return;
        }

        foreach (var g in _proConfig.Goals)
        {
            double pct = g.TargetValue <= 0 ? 0 : Math.Min(100.0, (double)(g.CurrentValue / g.TargetValue) * 100.0);
            string colorHex = g.MetricType switch
            {
                "Follows" => "#38BDF8",
                "Donations" => "#F59E0B",
                _ => "#10B981"
            };
            string valText = g.MetricType == "Donations"
                ? $"{g.CurrentValue:0.00} / {g.TargetValue:0.00} {_config.DefaultCurrency} ({pct:0}%)"
                : $"{g.CurrentValue:0} / {g.TargetValue:0} ({pct:0}%)";

            var card = new Border
            {
                Background = BrushFromHex("#0F121A"),
                BorderBrush = BrushFromHex(pct >= 100 ? "#10B981" : "#232B3E"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 0, 0, 8)
            };

            var stack = new StackPanel();
            var top = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };

            var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(actions, Dock.Right);

            var goal = g;
            decimal step = g.MetricType == "Donations" ? 5m : 1m;

            var minusBtn = new Button { Content = "-", Width = 24, Height = 22, Padding = new Thickness(0), Style = (Style)FindResource("StudioSecondaryButtonStyle"), Margin = new Thickness(0, 0, 4, 0) };
            minusBtn.Click += (_, _) => { goal.CurrentValue = Math.Max(0, goal.CurrentValue - step); StudioProStore.Save(_proConfig); RenderGoals(); };

            var plusBtn = new Button { Content = "+", Width = 24, Height = 22, Padding = new Thickness(0), Style = (Style)FindResource("StudioSecondaryButtonStyle"), Margin = new Thickness(0, 0, 4, 0) };
            plusBtn.Click += (_, _) => { goal.CurrentValue += step; StudioProStore.Save(_proConfig); RenderGoals(); };

            var resetBtn = new Button { Content = "0", Width = 24, Height = 22, Padding = new Thickness(0), FontSize = 10.5, ToolTip = "Zerar progresso", Style = (Style)FindResource("StudioSecondaryButtonStyle"), Margin = new Thickness(0, 0, 4, 0) };
            resetBtn.Click += (_, _) => { goal.CurrentValue = 0; StudioProStore.Save(_proConfig); RenderGoals(); };

            actions.Children.Add(minusBtn);
            actions.Children.Add(plusBtn);
            actions.Children.Add(resetBtn);
            actions.Children.Add(MakeMiniDeleteButton(() => { _proConfig.Goals.Remove(goal); StudioProStore.Save(_proConfig); RenderGoals(); }));
            top.Children.Add(actions);

            var titleStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            titleStack.Children.Add(new Border
            {
                Background = BrushFromHex(colorHex),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 1, 6, 1),
                Margin = new Thickness(0, 0, 8, 0),
                Child = new TextBlock { Text = g.MetricType.ToUpperInvariant(), FontFamily = new FontFamily("Consolas"), FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = BrushFromHex("#0B0D12") }
            });
            titleStack.Children.Add(new TextBlock { Text = g.Title, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = BrushFromHex("#F1F5F9"), VerticalAlignment = VerticalAlignment.Center });
            top.Children.Add(titleStack);

            stack.Children.Add(top);
            stack.Children.Add(new TextBlock { Text = valText, FontFamily = new FontFamily("Consolas"), FontSize = 11.5, Foreground = BrushFromHex(colorHex), Margin = new Thickness(0, 0, 0, 5) });
            stack.Children.Add(new ProgressBar { Minimum = 0, Maximum = 100, Value = pct, Height = 7, Background = BrushFromHex("#1A2132"), Foreground = BrushFromHex(colorHex), BorderThickness = new Thickness(0) });

            card.Child = stack;
            GoalsListPanel.Children.Add(card);
        }
    }

    // ==================== 3. PATROCINADORES & BRIEFINGS ====================

    private void AddSponsorBtn_Click(object sender, RoutedEventArgs e)
    {
        string brand = NewSponsorBrandBox.Text.Trim();
        if (string.IsNullOrEmpty(brand)) return;

        int.TryParse(NewSponsorSecondsBox.Text.Trim(), out int secs);
        if (secs < 10) secs = 60;

        _proConfig.Sponsors.Insert(0, new SponsorBrief
        {
            BrandName = brand,
            ReadSeconds = secs,
            TalkingPoints = NewSponsorPointsBox.Text.Trim(),
            ChatCommandText = NewSponsorChatBox.Text.Trim()
        });

        NewSponsorBrandBox.Clear();
        NewSponsorPointsBox.Clear();
        NewSponsorChatBox.Clear();
        StudioProStore.Save(_proConfig);
        RenderSponsors();
        SetStatus($"Briefing do patrocinador '{brand}' adicionado.");
    }

    private void SponsorTimer_Tick(object? sender, EventArgs e)
    {
        if (_sponsorSecondsRemaining > 0)
        {
            _sponsorSecondsRemaining--;
            RenderSponsors();
        }

        if (_sponsorSecondsRemaining <= 0)
        {
            _sponsorTimer.Stop();
            var finished = _proConfig.Sponsors.FirstOrDefault(s => s.Id == _activeSponsorTimerId);
            _activeSponsorTimerId = null;

            if (_proConfig.SoundAlertsEnabled)
                _alerts.Play(StudioSoundKind.Confirm);

            SetStatus(finished != null
                ? $"Tempo de leitura do patrocinador '{finished.BrandName}' concluido!"
                : "Cronometro de patrocinador concluido!");
            RenderSponsors();
        }
    }

    private void RenderSponsors()
    {
        if (SponsorsListPanel == null) return;
        SponsorsListPanel.Children.Clear();

        if (_proConfig.Sponsors.Count == 0)
        {
            SponsorsListPanel.Children.Add(new TextBlock
            {
                Text = "Sem patrocinios ativos. Adiciona marca, pontos-chave, link para o chat e tempo de leitura acima.",
                Foreground = BrushFromHex("#64748B"),
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap
            });
            return;
        }

        foreach (var spItem in _proConfig.Sponsors)
        {
            var s = spItem;
            bool isRunning = _activeSponsorTimerId == s.Id && _sponsorTimer.IsEnabled;
            int displaySecs = isRunning ? _sponsorSecondsRemaining : s.ReadSeconds;
            string timerText = $"{displaySecs / 60:D2}:{displaySecs % 60:D2}";

            var card = new Border
            {
                Background = BrushFromHex("#0F121A"),
                BorderBrush = BrushFromHex(isRunning ? "#F59E0B" : (s.IsCompleted ? "#10B981" : "#232B3E")),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 0, 0, 8)
            };

            var stack = new StackPanel();
            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };

            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(right, Dock.Right);

            right.Children.Add(new Border
            {
                Background = BrushFromHex(isRunning ? "#3F2A0B" : "#1A2132"),
                BorderBrush = BrushFromHex(isRunning ? "#F59E0B" : "#2C364E"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(7, 2, 7, 2),
                Margin = new Thickness(0, 0, 6, 0),
                Child = new TextBlock { Text = timerText, FontFamily = new FontFamily("Consolas"), FontSize = 11.5, FontWeight = FontWeights.Bold, Foreground = BrushFromHex(isRunning ? "#FBBF24" : "#E2E8F0") }
            });

            var timerBtn = new Button
            {
                Content = isRunning ? "Parar" : "Iniciar",
                Style = (Style)FindResource("StudioSecondaryButtonStyle"),
                Padding = new Thickness(8, 2, 8, 2),
                FontSize = 11,
                Margin = new Thickness(0, 0, 5, 0)
            };
            timerBtn.Click += (_, _) =>
            {
                if (isRunning)
                {
                    _sponsorTimer.Stop();
                    _activeSponsorTimerId = null;
                }
                else
                {
                    _activeSponsorTimerId = s.Id;
                    _sponsorSecondsRemaining = Math.Max(5, s.ReadSeconds);
                    _sponsorTimer.Start();
                }
                RenderSponsors();
            };
            right.Children.Add(timerBtn);
            right.Children.Add(MakeMiniDeleteButton(() =>
            {
                if (_activeSponsorTimerId == s.Id) { _sponsorTimer.Stop(); _activeSponsorTimerId = null; }
                _proConfig.Sponsors.Remove(s);
                StudioProStore.Save(_proConfig);
                RenderSponsors();
            }));

            header.Children.Add(right);

            var cb = new CheckBox
            {
                IsChecked = s.IsCompleted,
                Content = new TextBlock
                {
                    Text = s.BrandName,
                    FontSize = 13.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = BrushFromHex(s.IsCompleted ? "#64748B" : "#F1F5F9"),
                    TextDecorations = s.IsCompleted ? TextDecorations.Strikethrough : null
                },
                VerticalContentAlignment = VerticalAlignment.Center
            };
            cb.Click += (_, _) => { s.IsCompleted = cb.IsChecked == true; StudioProStore.Save(_proConfig); RenderSponsors(); };
            header.Children.Add(cb);
            stack.Children.Add(header);

            if (!string.IsNullOrWhiteSpace(s.TalkingPoints))
            {
                stack.Children.Add(new TextBlock
                {
                    Text = s.TalkingPoints,
                    FontSize = 11.5,
                    Foreground = BrushFromHex("#CBD5E1"),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 8)
                });
            }

            if (!string.IsNullOrWhiteSpace(s.ChatCommandText))
            {
                var chatBar = new StackPanel { Orientation = Orientation.Horizontal };
                var copyBtn = new Button { Content = "Copiar Texto Chat", Style = (Style)FindResource("StudioSecondaryButtonStyle"), Padding = new Thickness(8, 3, 8, 3), FontSize = 10.5, Margin = new Thickness(0, 0, 6, 0) };
                copyBtn.Click += (_, _) => { Clipboard.SetText(s.ChatCommandText); SetStatus($"Texto do patrocinador '{s.BrandName}' copiado!"); };

                var sendBtn = new Button { Content = "Anunciar no Chat Twitch", Style = (Style)FindResource("StudioSecondaryButtonStyle"), BorderBrush = BrushFromHex("#9146FF"), Padding = new Thickness(8, 3, 8, 3), FontSize = 10.5 };
                sendBtn.Click += async (_, _) =>
                {
                    if (!CheckTwitchReadyForAction()) return;
                    var (ok, msg) = await TwitchBroadcasterActions.SendAnnouncementAsync(
                        _config.TwitchClientId, _config.TwitchAccessToken, _config.TwitchUserId, s.ChatCommandText, "purple");
                    SetStatus(msg, !ok);
                };

                chatBar.Children.Add(copyBtn);
                chatBar.Children.Add(sendBtn);
                stack.Children.Add(chatBar);
            }

            card.Child = stack;
            SponsorsListPanel.Children.Add(card);
        }
    }

    // ==================== 4. HORARIO SEMANAL & PNG ====================

    private void RenderScheduleEditor()
    {
        if (ScheduleRowsPanel == null) return;
        ScheduleRowsPanel.Children.Clear();

        foreach (var slotItem in _proConfig.WeeklySchedule)
        {
            var slot = slotItem;
            var grid = new Grid { Margin = new Thickness(0, 0, 0, 7) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(88) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var cb = new CheckBox
            {
                IsChecked = slot.IsStreamDay,
                Content = slot.DayName,
                Foreground = BrushFromHex(slot.IsStreamDay ? "#F1F5F9" : "#64748B"),
                FontWeight = slot.IsStreamDay ? FontWeights.SemiBold : FontWeights.Normal,
                VerticalAlignment = VerticalAlignment.Center
            };

            var timeBox = new TextBox { Style = (Style)FindResource("StudioTextBoxStyle"), Text = slot.TimeText, IsEnabled = slot.IsStreamDay };
            var topicBox = new TextBox { Style = (Style)FindResource("StudioTextBoxStyle"), Text = slot.GameOrTopic };

            cb.Click += (_, _) =>
            {
                slot.IsStreamDay = cb.IsChecked == true;
                timeBox.IsEnabled = slot.IsStreamDay;
                cb.Foreground = BrushFromHex(slot.IsStreamDay ? "#F1F5F9" : "#64748B");
                if (slot.IsStreamDay && string.Equals(timeBox.Text.Trim(), "Folga", StringComparison.OrdinalIgnoreCase))
                {
                    timeBox.Text = "21:00";
                    slot.TimeText = "21:00";
                }
                StudioProStore.Save(_proConfig);
            };
            timeBox.TextChanged += (_, _) => slot.TimeText = timeBox.Text.Trim();
            topicBox.TextChanged += (_, _) => slot.GameOrTopic = topicBox.Text.Trim();

            Grid.SetColumn(cb, 0);
            Grid.SetColumn(timeBox, 2);
            Grid.SetColumn(topicBox, 4);

            grid.Children.Add(cb);
            grid.Children.Add(timeBox);
            grid.Children.Add(topicBox);
            ScheduleRowsPanel.Children.Add(grid);
        }
    }

    private void SaveScheduleBtn_Click(object sender, RoutedEventArgs e)
    {
        StudioProStore.Save(_proConfig);
        SetStatus("Horario semanal guardado!");
    }

    private void GenerateSchedulePngBtn_Click(object sender, RoutedEventArgs e)
    {
        StudioProStore.Save(_proConfig);
        string path = ScheduleBannerGenerator.GenerateSchedulePng(_config, _proConfig.WeeklySchedule, ScheduleWeekLabelBox.Text);
        OpenExternalUrl(path);
        SetStatus($"Cartao de Horario Semanal gerado: {path}");
    }

    private void CopySchedulePngBtn_Click(object sender, RoutedEventArgs e)
    {
        StudioProStore.Save(_proConfig);
        string path = ScheduleBannerGenerator.GenerateSchedulePng(_config, _proConfig.WeeklySchedule, ScheduleWeekLabelBox.Text);
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.UriSource = new Uri(path, UriKind.Absolute);
        bmp.EndInit();
        bmp.Freeze();
        Clipboard.SetImage(bmp);
        SetStatus("Imagem PNG do Horario Semanal copiada! Faz Ctrl+V no Discord, X ou Instagram.");
    }

    private async void SendScheduleDiscordBtn_Click(object sender, RoutedEventArgs e)
    {
        StudioProStore.Save(_proConfig);
        string path = ScheduleBannerGenerator.GenerateSchedulePng(_config, _proConfig.WeeklySchedule, ScheduleWeekLabelBox.Text);
        SetStatus("A enviar horario semanal para o Discord...");
        var (ok, msg) = await ScheduleBannerGenerator.SendScheduleDiscordAsync(_config, path);
        SetStatus(msg, !ok);
    }

    private void OpenScheduleFolderBtn_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(GoingLiveBlaster.BannersFolder);
        OpenExternalUrl(GoingLiveBlaster.BannersFolder);
    }
}
