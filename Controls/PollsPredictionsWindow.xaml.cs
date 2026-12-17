using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ASTStudio.Models;

namespace ASTStudio.Controls;

public partial class PollsPredictionsWindow : Window
{
    private readonly StudioConfig _cfg;
    private readonly Action<string, bool> _statusCallback;

    public PollsPredictionsWindow(StudioConfig cfg, Action<string, bool> statusCallback)
    {
        InitializeComponent();
        _cfg = cfg;
        _statusCallback = statusCallback;

        PollTitleBox.Text = "Qual o proximo jogo da live?";
        PollChoicesBox.Text = "Continuar o atual\r\nMudar de jogo";

        PredTitleBox.Text = "Vamos ganhar esta partida?";
        PredOutcomesBox.Text = "SIM (Vitoria)\r\nNAO (Derrota)";

        Loaded += async (_, _) => await RefreshAllAsync();
    }

    private void SetDialogStatus(string msg, bool warn = false)
    {
        DialogStatusText.Text = msg;
        DialogStatusText.Foreground = new SolidColorBrush(warn ? Color.FromRgb(245, 158, 11) : Color.FromRgb(16, 185, 129));
        _statusCallback(msg, warn);
    }

    private bool EnsureAuth()
    {
        if (!_cfg.IsTwitchAuthenticated || string.IsNullOrEmpty(_cfg.TwitchUserId))
        {
            SetDialogStatus("Liga primeiro a tua conta Twitch em Definicoes.", warn: true);
            return false;
        }
        return true;
    }

    private async void RefreshAllBtn_Click(object sender, RoutedEventArgs e) => await RefreshAllAsync();

    private async Task RefreshAllAsync()
    {
        if (!EnsureAuth()) return;
        await Task.WhenAll(RefreshPollAsync(), RefreshPredictionAsync());
    }

    private async Task RefreshPollAsync()
    {
        ActivePollPanel.Children.Clear();
        var (ok, poll, err) = await TwitchBroadcasterActions.GetLatestPollAsync(
            _cfg.TwitchClientId, _cfg.TwitchAccessToken, _cfg.TwitchUserId);

        if (!ok)
        {
            ActivePollPanel.Children.Add(new TextBlock { Text = err, Foreground = Brushes.Orange, TextWrapping = TextWrapping.Wrap, FontSize = 11.5 });
            return;
        }
        if (poll == null)
        {
            ActivePollPanel.Children.Add(new TextBlock { Text = "Sem sondagens recentes.", Foreground = Brushes.Gray, FontSize = 11.5 });
            return;
        }

        int totalVotes = Math.Max(1, poll.Choices.Sum(c => c.Votes));
        ActivePollPanel.Children.Add(new TextBlock { Text = $"[{poll.Status}] {poll.Title}", FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });

        foreach (var ch in poll.Choices)
        {
            double pct = (ch.Votes * 100.0) / totalVotes;
            ActivePollPanel.Children.Add(new TextBlock { Text = $"{ch.Title} — {ch.Votes} votos ({pct:0}%)", FontSize = 11.5, Foreground = Brushes.LightGray, Margin = new Thickness(0, 2, 0, 2) });
            ActivePollPanel.Children.Add(new ProgressBar { Value = pct, Maximum = 100, Height = 6, Background = new SolidColorBrush(Color.FromRgb(26, 33, 50)), Foreground = new SolidColorBrush(Color.FromRgb(145, 70, 255)), BorderThickness = new Thickness(0), Margin = new Thickness(0, 0, 0, 6) });
        }

        if (poll.Status == "ACTIVE")
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            var endBtn = new Button { Content = "Encerrar & Mostrar", Style = (Style)FindResource("StudioSecondaryButtonStyle"), Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(0, 0, 6, 0) };
            endBtn.Click += async (_, _) =>
            {
                var (eOk, eMsg) = await TwitchBroadcasterActions.EndPollAsync(_cfg.TwitchClientId, _cfg.TwitchAccessToken, _cfg.TwitchUserId, poll.Id, false);
                SetDialogStatus(eMsg, !eOk);
                await RefreshPollAsync();
            };
            var cancelBtn = new Button { Content = "Arquivar", Style = (Style)FindResource("StudioSecondaryButtonStyle"), Padding = new Thickness(8, 4, 8, 4) };
            cancelBtn.Click += async (_, _) =>
            {
                var (eOk, eMsg) = await TwitchBroadcasterActions.EndPollAsync(_cfg.TwitchClientId, _cfg.TwitchAccessToken, _cfg.TwitchUserId, poll.Id, true);
                SetDialogStatus(eMsg, !eOk);
                await RefreshPollAsync();
            };
            row.Children.Add(endBtn);
            row.Children.Add(cancelBtn);
            ActivePollPanel.Children.Add(row);
        }
    }

    private async Task RefreshPredictionAsync()
    {
        ActivePredPanel.Children.Clear();
        var (ok, pred, err) = await TwitchBroadcasterActions.GetLatestPredictionAsync(
            _cfg.TwitchClientId, _cfg.TwitchAccessToken, _cfg.TwitchUserId);

        if (!ok)
        {
            ActivePredPanel.Children.Add(new TextBlock { Text = err, Foreground = Brushes.Orange, TextWrapping = TextWrapping.Wrap, FontSize = 11.5 });
            return;
        }
        if (pred == null)
        {
            ActivePredPanel.Children.Add(new TextBlock { Text = "Sem previsoes recentes.", Foreground = Brushes.Gray, FontSize = 11.5 });
            return;
        }

        ActivePredPanel.Children.Add(new TextBlock { Text = $"[{pred.Status}] {pred.Title}", FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });

        bool canResolve = pred.Status == "ACTIVE" || pred.Status == "LOCKED";
        foreach (var o in pred.Outcomes)
        {
            var dock = new DockPanel { Margin = new Thickness(0, 3, 0, 4) };
            if (canResolve)
            {
                var winBtn = new Button { Content = "Vencedor", Style = (Style)FindResource("StudioSecondaryButtonStyle"), Padding = new Thickness(7, 2, 7, 2), FontSize = 10.5 };
                string oid = o.Id;
                winBtn.Click += async (_, _) =>
                {
                    var (uOk, uMsg) = await TwitchBroadcasterActions.UpdatePredictionAsync(_cfg.TwitchClientId, _cfg.TwitchAccessToken, _cfg.TwitchUserId, pred.Id, "RESOLVED", oid);
                    SetDialogStatus(uMsg, !uOk);
                    await RefreshPredictionAsync();
                };
                DockPanel.SetDock(winBtn, Dock.Right);
                dock.Children.Add(winBtn);
            }
            dock.Children.Add(new TextBlock
            {
                Text = $"{o.Title} — {o.ChannelPoints:N0} pts ({o.Users})",
                FontSize = 11.5,
                Foreground = Brushes.LightGray,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            });
            ActivePredPanel.Children.Add(dock);
        }

        if (canResolve)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            if (pred.Status == "ACTIVE")
            {
                var lockBtn = new Button { Content = "Trancar Apostas", Style = (Style)FindResource("StudioSecondaryButtonStyle"), Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(0, 0, 6, 0) };
                lockBtn.Click += async (_, _) =>
                {
                    var (uOk, uMsg) = await TwitchBroadcasterActions.UpdatePredictionAsync(_cfg.TwitchClientId, _cfg.TwitchAccessToken, _cfg.TwitchUserId, pred.Id, "LOCKED");
                    SetDialogStatus(uMsg, !uOk);
                    await RefreshPredictionAsync();
                };
                row.Children.Add(lockBtn);
            }
            var cancelBtn = new Button { Content = "Cancelar (Devolver Pontos)", Style = (Style)FindResource("StudioSecondaryButtonStyle"), Padding = new Thickness(8, 4, 8, 4) };
            cancelBtn.Click += async (_, _) =>
            {
                var (uOk, uMsg) = await TwitchBroadcasterActions.UpdatePredictionAsync(_cfg.TwitchClientId, _cfg.TwitchAccessToken, _cfg.TwitchUserId, pred.Id, "CANCELED");
                SetDialogStatus(uMsg, !uOk);
                await RefreshPredictionAsync();
            };
            row.Children.Add(cancelBtn);
            ActivePredPanel.Children.Add(row);
        }
    }

    private async void CreatePollBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureAuth()) return;
        int.TryParse(PollDurationBox.Text.Trim(), out int dur);
        if (dur < 15) dur = 60;
        var choices = PollChoicesBox.Text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

        var (ok, msg) = await TwitchBroadcasterActions.CreatePollAsync(
            _cfg.TwitchClientId, _cfg.TwitchAccessToken, _cfg.TwitchUserId, PollTitleBox.Text, choices, dur);
        SetDialogStatus(msg, !ok);
        await RefreshPollAsync();
    }

    private async void CreatePredBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureAuth()) return;
        int.TryParse(PredWindowBox.Text.Trim(), out int win);
        if (win < 30) win = 120;
        var outcomes = PredOutcomesBox.Text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

        var (ok, msg) = await TwitchBroadcasterActions.CreatePredictionAsync(
            _cfg.TwitchClientId, _cfg.TwitchAccessToken, _cfg.TwitchUserId, PredTitleBox.Text, outcomes, win);
        SetDialogStatus(msg, !ok);
        await RefreshPredictionAsync();
    }

    private void CloseBtn_Click(object sender, RoutedEventArgs e) => Close();
}
