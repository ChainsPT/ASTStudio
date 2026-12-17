using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using ASTStudio.Models;

namespace ASTStudio;

public partial class MainWindow
{
    private StudioProConfig _proConfig = new();
    private readonly GlobalHotkeyManager _hotkeys = new();
    private readonly StudioAlertService _alerts = new();

    private List<string> _latestObsScenes = new();
    private long _lastObsSkippedFrames;
    private DateTime _lastHealthAlertUtc = DateTime.MinValue;

    private bool _chatSlowOn;
    private bool _chatFollowerOn;
    private bool _chatEmoteOn;

    private void InitializeProLive()
    {
        _proConfig = StudioProStore.Load();
        UpdateProTogglesUi();

        _hotkeys.HotkeyPressed += id => Dispatcher.InvokeAsync(() => HandleGlobalHotkeyAsync(id));
        if (_proConfig.HotkeysEnabled)
        {
            int count = _hotkeys.RegisterDefaultHotkeys(this);
            if (count > 0)
                SetStatus($"Atalhos globais ativos ({count}): Ctrl+Shift+M/C/P/R/1/2/3.");
        }

        _twitchService.LiveEventReceived += ev =>
        {
            if (!_proConfig.SoundAlertsEnabled) return;
            if (ev.Badge is "SUB" or "RESUB" or "GIFT" or "RAID" or "BITS")
                _alerts.Play(StudioSoundKind.SubOrRaid);
        };

        _seService.DonationReceived += _ =>
        {
            if (_proConfig.SoundAlertsEnabled)
                _alerts.Play(StudioSoundKind.Donation);
        };

        _obsService.StateUpdated += OnObsHealthCheck;
    }

    private void OnObsHealthCheck(ObsStateSnapshot st)
    {
        _latestObsScenes = new List<string>(st.Scenes);

        if (!st.IsConnected || !_proConfig.ObsHealthAlertsEnabled)
        {
            _lastObsSkippedFrames = 0;
            return;
        }

        bool highCpu = st.CpuUsage >= _proConfig.ObsCpuAlertThreshold;
        bool droppedJump = st.IsStreaming && st.SkippedFrames >= _lastObsSkippedFrames + 15;
        _lastObsSkippedFrames = st.SkippedFrames;

        if ((highCpu || droppedJump) && (DateTime.UtcNow - _lastHealthAlertUtc) > TimeSpan.FromSeconds(30))
        {
            _lastHealthAlertUtc = DateTime.UtcNow;
            if (_proConfig.SoundAlertsEnabled)
                _alerts.Play(StudioSoundKind.HealthWarning);

            string reason = droppedJump
                ? $"ALERTA OBS: Perda de frames detetada ({st.SkippedFrames} dropped frames)!"
                : $"ALERTA OBS: CPU elevado ({st.CpuUsage:0.0}% >= {_proConfig.ObsCpuAlertThreshold:0}%)!";

            Dispatcher.Invoke(() =>
            {
                HealthAlertBanner.Visibility = Visibility.Visible;
                HealthAlertText.Text = reason;
                SetStatus(reason, isWarning: true);
            });
        }
    }

    private async Task HandleGlobalHotkeyAsync(int id)
    {
        switch (id)
        {
            case GlobalHotkeyManager.IdMarker:
                MarkerNoteBox.Text = "Momento (Atalho Ctrl+Shift+M)";
                AddMarker();
                if (_proConfig.SoundAlertsEnabled) _alerts.Play(StudioSoundKind.Confirm);
                break;

            case GlobalHotkeyManager.IdClip:
                CreateClipBtn_Click(this, new RoutedEventArgs());
                if (_proConfig.SoundAlertsEnabled) _alerts.Play(StudioSoundKind.Confirm);
                break;

            case GlobalHotkeyManager.IdObsScene1:
                await SwitchObsSceneByIndexAsync(0);
                break;
            case GlobalHotkeyManager.IdObsScene2:
                await SwitchObsSceneByIndexAsync(1);
                break;
            case GlobalHotkeyManager.IdObsScene3:
                await SwitchObsSceneByIndexAsync(2);
                break;
            case GlobalHotkeyManager.IdPanicBrb:
                var pRes = await ExecutePanicBrbMacroAsync();
                SetStatus(pRes.Message, !pRes.Ok);
                break;
            case GlobalHotkeyManager.IdReplayBuffer:
                ObsSaveReplayBtn_Click(this, new RoutedEventArgs());
                break;
            case >= GlobalHotkeyManager.IdSoundPad1 and <= GlobalHotkeyManager.IdSoundPad6:
                TriggerSoundPadByIndex(id - GlobalHotkeyManager.IdSoundPad1);
                break;
        }
    }

    private async Task SwitchObsSceneByIndexAsync(int idx)
    {
        if (!_obsService.IsConnected || idx >= _latestObsScenes.Count) return;
        string scene = _latestObsScenes[idx];
        await _obsService.SetSceneAsync(scene);
        if (_proConfig.SoundAlertsEnabled) _alerts.Play(StudioSoundKind.Confirm);
        SetStatus($"OBS alterado por atalho para cena: {scene}");
    }

    private void UpdateProTogglesUi()
    {
        ToggleHotkeysBtn.Content = _proConfig.HotkeysEnabled ? "HOTKEYS: ON" : "HOTKEYS: OFF";
        ToggleHotkeysBtn.BorderBrush = BrushFromHex(_proConfig.HotkeysEnabled ? "#10B981" : "#2C364E");

        ToggleSoundsBtn.Content = _proConfig.SoundAlertsEnabled ? "SONS: ON" : "SONS: OFF";
        ToggleSoundsBtn.BorderBrush = BrushFromHex(_proConfig.SoundAlertsEnabled ? "#10B981" : "#2C364E");
    }

    private void DismissHealthAlertBtn_Click(object sender, RoutedEventArgs e)
        => HealthAlertBanner.Visibility = Visibility.Collapsed;

    private void ToggleHotkeysBtn_Click(object sender, RoutedEventArgs e)
    {
        _proConfig.HotkeysEnabled = !_proConfig.HotkeysEnabled;
        StudioProStore.Save(_proConfig);

        if (_proConfig.HotkeysEnabled)
        {
            int n = _hotkeys.RegisterDefaultHotkeys(this);
            SetStatus($"Atalhos globais ativados ({n} registados: Ctrl+Shift+M, C, 1, 2, 3).");
        }
        else
        {
            _hotkeys.UnregisterAll();
            SetStatus("Atalhos globais desativados.");
        }
        UpdateProTogglesUi();
    }

    private void ToggleSoundsBtn_Click(object sender, RoutedEventArgs e)
    {
        _proConfig.SoundAlertsEnabled = !_proConfig.SoundAlertsEnabled;
        StudioProStore.Save(_proConfig);
        if (_proConfig.SoundAlertsEnabled) _alerts.Play(StudioSoundKind.Confirm);
        UpdateProTogglesUi();
        SetStatus(_proConfig.SoundAlertsEnabled ? "Alertas sonoros de estudio ativados." : "Alertas sonoros silenciados.");
    }

    private bool CheckTwitchReadyForAction()
    {
        if (!_config.IsTwitchAuthenticated || string.IsNullOrEmpty(_config.TwitchUserId))
        {
            SetStatus("Liga a conta Twitch em Definicoes para usar as Acoes Rapidas.", isWarning: true);
            return false;
        }
        return true;
    }

    private async void QuickAdBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!CheckTwitchReadyForAction()) return;
        if (sender is Button b && int.TryParse(b.Tag?.ToString(), out int secs))
        {
            var (ok, msg) = await TwitchBroadcasterActions.StartCommercialAsync(
                _config.TwitchClientId, _config.TwitchAccessToken, _config.TwitchUserId, secs);
            SetStatus(msg, isWarning: !ok);
        }
    }

    private async void ChatSlowBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!CheckTwitchReadyForAction()) return;
        _chatSlowOn = !_chatSlowOn;
        var (ok, msg) = await TwitchBroadcasterActions.UpdateChatSettingAsync(
            _config.TwitchClientId, _config.TwitchAccessToken, _config.TwitchUserId,
            new { slow_mode = _chatSlowOn, slow_mode_wait_time = 10 },
            _chatSlowOn ? "Modo Lento (10s) ativado no chat." : "Modo Lento desativado.");
        if (!ok) _chatSlowOn = !_chatSlowOn;
        ChatSlowBtn.BorderBrush = BrushFromHex(_chatSlowOn ? "#A970FF" : "#2C364E");
        SetStatus(msg, isWarning: !ok);
    }

    private async void ChatFollowersBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!CheckTwitchReadyForAction()) return;
        _chatFollowerOn = !_chatFollowerOn;
        var (ok, msg) = await TwitchBroadcasterActions.UpdateChatSettingAsync(
            _config.TwitchClientId, _config.TwitchAccessToken, _config.TwitchUserId,
            new { follower_mode = _chatFollowerOn, follower_mode_duration = 10 },
            _chatFollowerOn ? "Chat So Seguidores (10m) ativado." : "Chat aberto a todos.");
        if (!ok) _chatFollowerOn = !_chatFollowerOn;
        ChatFollowersBtn.BorderBrush = BrushFromHex(_chatFollowerOn ? "#A970FF" : "#2C364E");
        SetStatus(msg, isWarning: !ok);
    }

    private async void ChatEmoteOnlyBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!CheckTwitchReadyForAction()) return;
        _chatEmoteOn = !_chatEmoteOn;
        var (ok, msg) = await TwitchBroadcasterActions.UpdateChatSettingAsync(
            _config.TwitchClientId, _config.TwitchAccessToken, _config.TwitchUserId,
            new { emote_mode = _chatEmoteOn },
            _chatEmoteOn ? "Modo So Emotes ativado." : "Modo So Emotes desativado.");
        if (!ok) _chatEmoteOn = !_chatEmoteOn;
        ChatEmoteOnlyBtn.BorderBrush = BrushFromHex(_chatEmoteOn ? "#A970FF" : "#2C364E");
        SetStatus(msg, isWarning: !ok);
    }

    private async void QuickAnnounceBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!CheckTwitchReadyForAction()) return;
        string? txt = PromptQuickInput("ANUNCIO DESTACADO NO CHAT", "Mensagem a destacar no chat da Twitch:", "Bem-vindos a live! Sigam as redes sociais!");
        if (string.IsNullOrWhiteSpace(txt)) return;

        var (ok, msg) = await TwitchBroadcasterActions.SendAnnouncementAsync(
            _config.TwitchClientId, _config.TwitchAccessToken, _config.TwitchUserId, txt);
        SetStatus(msg, isWarning: !ok);
    }

    private async void QuickShoutoutBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!CheckTwitchReadyForAction()) return;
        string? ch = PromptQuickInput("SHOUTOUT NA TWITCH", "Nome do canal Twitch para fazer Shoutout:", "");
        if (string.IsNullOrWhiteSpace(ch)) return;

        var (ok, msg) = await TwitchBroadcasterActions.SendShoutoutAsync(
            _config.TwitchClientId, _config.TwitchAccessToken, _config.TwitchUserId, ch);
        SetStatus(msg, isWarning: !ok);
    }

    private async void QuickRaidBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!CheckTwitchReadyForAction()) return;
        string? ch = PromptQuickInput("INICIAR RAID", "Nome do canal Twitch destino (ou escreve 'cancelar' para cancelar raid ativa):", "");
        if (string.IsNullOrWhiteSpace(ch)) return;

        var (ok, msg) = string.Equals(ch.Trim(), "cancelar", StringComparison.OrdinalIgnoreCase)
            ? await TwitchBroadcasterActions.CancelRaidAsync(_config.TwitchClientId, _config.TwitchAccessToken, _config.TwitchUserId)
            : await TwitchBroadcasterActions.StartRaidAsync(_config.TwitchClientId, _config.TwitchAccessToken, _config.TwitchUserId, ch);
        SetStatus(msg, isWarning: !ok);
    }

    private void OpenPollsPredictionsBtn_Click(object sender, RoutedEventArgs e)
    {
        var win = new Controls.PollsPredictionsWindow(_config, (msg, warn) => SetStatus(msg, warn))
        {
            Owner = this
        };
        win.ShowDialog();
    }

    private string? PromptQuickInput(string title, string label, string defaultVal)
    {
        string? result = null;
        var dlg = new Window
        {
            Title = title,
            Width = 420,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            Background = BrushFromHex("#0B0D12"),
            Owner = this
        };

        var box = new TextBox { Style = (Style)FindResource("StudioTextBoxStyle"), Text = defaultVal, Margin = new Thickness(0, 0, 0, 14) };
        var okBtn = new Button { Content = "Confirmar", Style = (Style)FindResource("StudioPrimaryButtonStyle") };
        var cancelBtn = new Button { Content = "Cancelar", Style = (Style)FindResource("StudioSecondaryButtonStyle"), Margin = new Thickness(0, 0, 8, 0) };

        okBtn.Click += (_, _) => { result = box.Text.Trim(); dlg.Close(); };
        cancelBtn.Click += (_, _) => dlg.Close();
        box.KeyDown += (_, ke) => { if (ke.Key == System.Windows.Input.Key.Enter) { result = box.Text.Trim(); dlg.Close(); } };

        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        btns.Children.Add(cancelBtn);
        btns.Children.Add(okBtn);

        var sp = new StackPanel();
        sp.Children.Add(new TextBlock { Text = title, FontFamily = new System.Windows.Media.FontFamily("Consolas"), FontSize = 12, FontWeight = FontWeights.Bold, Foreground = BrushFromHex("#A970FF"), Margin = new Thickness(0, 0, 0, 8) });
        sp.Children.Add(new TextBlock { Text = label, FontSize = 12, Foreground = BrushFromHex("#94A3B8"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
        sp.Children.Add(box);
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

        dlg.Loaded += (_, _) => { box.Focus(); box.SelectAll(); };
        dlg.ShowDialog();
        return result;
    }

    private void DisposeProLive()
    {
        _hotkeys.Dispose();
        _alerts.Dispose();
    }
}
