using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using ASTStudio.Models;

namespace ASTStudio;

public partial class MainWindow
{
    private readonly StreamElementsService _seService = new();
    private readonly List<DonationEntry> _sessionDonations = new();
    private decimal _sessionDonationsTotal;

    private async Task InitializeStreamElementsAsync()
    {
        _seService.ConnectionStateChanged += (msg, connected) => Dispatcher.Invoke(() =>
        {
            CfgSeStatusText.Text = msg;
            CfgSeStatusText.Foreground = BrushFromHex(connected ? "#10B981" : "#F59E0B");
            SidebarSeDot.Fill = BrushFromHex(connected ? "#10B981" : "#64748B");
            SidebarSeStateText.Text = connected ? "SE: Tempo Real ON" : "SE: Desligada";
            SetStatus(msg, isWarning: !connected);
        });

        _seService.DonationReceived += entry => Dispatcher.Invoke(() => RegisterDonation(entry));

        UpdateDonationKpisUi();

        if (_config.IsStreamElementsConfigured && _config.AutoConnectOnStartup)
            await ConnectStreamElementsAsync(showStatus: false);
    }

    private async Task ConnectStreamElementsAsync(bool showStatus)
    {
        if (string.IsNullOrWhiteSpace(_config.StreamElementsJwtToken))
        {
            if (showStatus) SetStatus("Cola primeiro o JWT Token da StreamElements em Definicoes.", isWarning: true);
            return;
        }

        CfgSeStatusText.Text = "A validar JWT Token da StreamElements...";
        CfgSeStatusText.Foreground = BrushFromHex("#A970FF");

        var (ok, channelId, displayName, error) = await _seService.ValidateJwtAsync(_config.StreamElementsJwtToken);
        if (!ok)
        {
            CfgSeStatusText.Text = error;
            CfgSeStatusText.Foreground = BrushFromHex("#F87171");
            SidebarSeDot.Fill = BrushFromHex("#F59E0B");
            SidebarSeStateText.Text = "SE: Erro JWT";
            if (showStatus) SetStatus(error, isWarning: true);
            return;
        }

        if (!string.IsNullOrWhiteSpace(channelId))
        {
            _config.StreamElementsChannelId = channelId;
            CfgSeChannelIdBox.Text = channelId;
            StudioStore.Save(_config);
        }

        CfgSeStatusText.Text = $"Validado ({displayName}) — a ligar WebSocket...";
        _seService.StartRealtime(_config.StreamElementsJwtToken);
    }

    private void RegisterDonation(DonationEntry entry)
    {
        _sessionDonations.Insert(0, entry);
        _sessionDonationsTotal += entry.Amount;
        UpdateDonationKpisUi();

        string msgPart = string.IsNullOrWhiteSpace(entry.Message) ? "" : $" — \"{entry.Message}\"";
        var feedItem = new TwitchEventItem(
            Badge: "DOACAO",
            ColorHex: "#F59E0B",
            User: entry.Donor,
            Detail: $"doou {entry.Amount:0.00} {entry.Currency} ({entry.Source}){msgPart}",
            Timestamp: entry.Timestamp);

        _eventFeed.Insert(0, feedItem);
        if (_eventFeed.Count > 60) _eventFeed.RemoveAt(_eventFeed.Count - 1);
        RenderEventFeed();

        SetStatus($"Nova doacao: {entry.Donor} — {entry.Amount:0.00} {entry.Currency}");
    }

    private void ResetDonationMetrics()
    {
        _sessionDonations.Clear();
        _sessionDonationsTotal = 0m;
        UpdateDonationKpisUi();
    }

    private void UpdateDonationKpisUi()
    {
        string curr = string.IsNullOrWhiteSpace(_config.DefaultCurrency) ? "EUR" : _config.DefaultCurrency;
        KpiDonationsText.Text = $"{_sessionDonationsTotal:0.00} {curr}";
        KpiDonationsSubText.Text = _sessionDonations.Count == 0
            ? "StreamElements / Manual"
            : $"{_sessionDonations.Count} doacao(oes) nesta sessao";
    }

    private async void SeConnectBtn_Click(object sender, RoutedEventArgs e)
    {
        _config.StreamElementsJwtToken = CfgSeJwtBox.Password.Trim();
        _config.StreamElementsChannelId = CfgSeChannelIdBox.Text.Trim();
        StudioStore.Save(_config);

        SeConnectBtn.IsEnabled = false;
        await ConnectStreamElementsAsync(showStatus: true);
        SeConnectBtn.IsEnabled = true;
    }

    private void SeDisconnectBtn_Click(object sender, RoutedEventArgs e)
    {
        _seService.StopRealtime();
        _config.StreamElementsJwtToken = string.Empty;
        StudioStore.Save(_config);
        CfgSeJwtBox.Clear();
        CfgSeStatusText.Text = "StreamElements desligada";
        CfgSeStatusText.Foreground = BrushFromHex("#94A3B8");
        SidebarSeDot.Fill = BrushFromHex("#64748B");
        SidebarSeStateText.Text = "SE: Desligada";
        SetStatus("StreamElements desligada.");
    }

    private void OpenSeDashboardBtn_Click(object sender, RoutedEventArgs e)
        => OpenExternalUrl("https://streamelements.com/dashboard/account/channels");

    private void AddManualDonationBtn_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Window
        {
            Title = "Registar Doacao Manual",
            Width = 380,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            Background = BrushFromHex("#0B0D12"),
            Owner = this
        };

        var donorBox = new TextBox { Style = (Style)FindResource("StudioTextBoxStyle"), Text = "Apoiante", Margin = new Thickness(0, 0, 0, 10) };
        var amountBox = new TextBox { Style = (Style)FindResource("StudioTextBoxStyle"), Text = "5.00", Margin = new Thickness(0, 0, 0, 10) };
        var sourceBox = new TextBox { Style = (Style)FindResource("StudioTextBoxStyle"), Text = "MBWay / PayPal", Margin = new Thickness(0, 0, 0, 10) };
        var msgBox = new TextBox { Style = (Style)FindResource("StudioTextBoxStyle"), Margin = new Thickness(0, 0, 0, 14) };

        var saveBtn = new Button { Content = "Adicionar Doacao", Style = (Style)FindResource("StudioPrimaryButtonStyle") };
        var cancelBtn = new Button { Content = "Cancelar", Style = (Style)FindResource("StudioSecondaryButtonStyle"), Margin = new Thickness(0, 0, 8, 0) };

        saveBtn.Click += (_, _) =>
        {
            var raw = amountBox.Text.Trim().Replace(',', '.');
            if (!decimal.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal val) || val <= 0)
            {
                MessageBox.Show("Introduz um valor valido maior que 0.", "AST Studio");
                return;
            }

            RegisterDonation(new DonationEntry
            {
                Donor = string.IsNullOrWhiteSpace(donorBox.Text) ? "Anonimo" : donorBox.Text.Trim(),
                Amount = val,
                Currency = string.IsNullOrWhiteSpace(_config.DefaultCurrency) ? "EUR" : _config.DefaultCurrency,
                Source = string.IsNullOrWhiteSpace(sourceBox.Text) ? "Manual" : sourceBox.Text.Trim(),
                Message = msgBox.Text.Trim(),
                Timestamp = DateTime.Now
            });
            dlg.Close();
        };
        cancelBtn.Click += (_, _) => dlg.Close();

        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        btns.Children.Add(cancelBtn);
        btns.Children.Add(saveBtn);

        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = "REGISTAR DOACAO MANUAL", FontFamily = new FontFamily("Consolas"), FontSize = 12, FontWeight = FontWeights.Bold, Foreground = BrushFromHex("#F59E0B"), Margin = new Thickness(0, 0, 0, 12) });
        stack.Children.Add(new TextBlock { Text = "NOME DO DOADOR", FontFamily = new FontFamily("Consolas"), FontSize = 10, Foreground = BrushFromHex("#94A3B8"), Margin = new Thickness(0, 0, 0, 3) });
        stack.Children.Add(donorBox);
        stack.Children.Add(new TextBlock { Text = $"VALOR ({_config.DefaultCurrency})", FontFamily = new FontFamily("Consolas"), FontSize = 10, Foreground = BrushFromHex("#94A3B8"), Margin = new Thickness(0, 0, 0, 3) });
        stack.Children.Add(amountBox);
        stack.Children.Add(new TextBlock { Text = "ORIGEM (EX: MBWAY, PAYPAL, STREAMELEMENTS)", FontFamily = new FontFamily("Consolas"), FontSize = 10, Foreground = BrushFromHex("#94A3B8"), Margin = new Thickness(0, 0, 0, 3) });
        stack.Children.Add(sourceBox);
        stack.Children.Add(new TextBlock { Text = "MENSAGEM (OPCIONAL)", FontFamily = new FontFamily("Consolas"), FontSize = 10, Foreground = BrushFromHex("#94A3B8"), Margin = new Thickness(0, 0, 0, 3) });
        stack.Children.Add(msgBox);
        stack.Children.Add(btns);

        dlg.Content = new Border
        {
            Background = BrushFromHex("#141925"),
            BorderBrush = BrushFromHex("#F59E0B"),
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(18),
            Child = stack
        };

        dlg.ShowDialog();
    }

    // ==================== GRAFICO DE EVOLUCAO NOS RELATORIOS ====================

    private void ReportsTrendCanvas_SizeChanged(object sender, SizeChangedEventArgs e) => RenderReportsTrendChart();

    private void RenderReportsTrendChart()
    {
        if (ReportsTrendCanvas == null) return;
        ReportsTrendCanvas.Children.Clear();

        double w = ReportsTrendCanvas.ActualWidth;
        double h = ReportsTrendCanvas.ActualHeight;
        if (w < 60 || h < 40) return;

        var recent = _config.Reports.Take(12).Reverse().ToList();
        if (recent.Count == 0)
        {
            var empty = new TextBlock
            {
                Text = "O grafico comparativo de pico/media de viewers aparece assim que gravares a primeira sessao.",
                Foreground = BrushFromHex("#64748B"),
                FontSize = 12
            };
            Canvas.SetLeft(empty, 10);
            Canvas.SetTop(empty, h / 2 - 10);
            ReportsTrendCanvas.Children.Add(empty);
            return;
        }

        int maxPeak = Math.Max(5, recent.Max(r => Math.Max(r.PeakViewers, r.AverageViewers)));
        double slotW = w / recent.Count;
        double barW = Math.Clamp(slotW * 0.42, 12, 42);
        double usableH = h - 32;

        for (int i = 0; i < recent.Count; i++)
        {
            var r = recent[i];
            double centerX = i * slotW + slotW / 2.0;

            double peakH = Math.Max(4, usableH * (r.PeakViewers / (double)maxPeak));
            var peakBar = new Border
            {
                Width = barW,
                Height = peakH,
                Background = BrushFromHex("#9146FF"),
                CornerRadius = new CornerRadius(4, 4, 0, 0),
                ToolTip = $"{r.StartedAt:dd/MM} — {r.Title}\nPico: {r.PeakViewers} | Media: {r.AverageViewers} | Doacoes: {r.DonationsAmount:0.00} {r.Currency}"
            };
            Canvas.SetLeft(peakBar, centerX - barW / 2.0);
            Canvas.SetTop(peakBar, usableH - peakH + 4);
            ReportsTrendCanvas.Children.Add(peakBar);

            if (r.AverageViewers > 0)
            {
                double avgH = Math.Max(3, usableH * (r.AverageViewers / (double)maxPeak));
                var avgBar = new Border
                {
                    Width = barW * 0.55,
                    Height = avgH,
                    Background = BrushFromHex("#10B981"),
                    CornerRadius = new CornerRadius(3, 3, 0, 0),
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(avgBar, centerX - (barW * 0.55) / 2.0);
                Canvas.SetTop(avgBar, usableH - avgH + 4);
                ReportsTrendCanvas.Children.Add(avgBar);
            }

            var lbl = new TextBlock
            {
                Text = r.StartedAt.ToString("dd/MM"),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 10,
                Foreground = BrushFromHex("#94A3B8")
            };
            Canvas.SetLeft(lbl, centerX - 16);
            Canvas.SetTop(lbl, h - 18);
            ReportsTrendCanvas.Children.Add(lbl);
        }
    }

    private async Task AutoSendReportDiscordAsync(StreamSessionReport report)
    {
        var (ok, msg) = await StudioServices.SendReportDiscordAsync(_config, report);
        SetStatus(ok ? "Relatorio pos-stream enviado automaticamente para o Discord!" : msg, isWarning: !ok);
    }

    private void DisposeStreamElements() => _seService.Dispose();
}
