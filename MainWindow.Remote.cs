using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using ASTStudio.Models;

namespace ASTStudio;

public partial class MainWindow
{
    private readonly AstLocalServer _localServer = new();
    private ObsStateSnapshot _remoteObsSnapshot = new();

    private void InitializeRemoteServer()
    {
        _obsService.StateUpdated += st => _remoteObsSnapshot = st;

        if (string.IsNullOrWhiteSpace(_proConfig.RemotePin))
        {
            _proConfig.RemotePin = AstLocalServer.GenerateRandomPin();
            StudioProStore.Save(_proConfig);
        }

        _localServer.GetStateHandler = BuildRemoteStateAsync;
        _localServer.ExecuteActionHandler = ExecuteRemoteActionAsync;

        if (_proConfig.RemoteEnabled)
        {
            var (ok, msg) = _localServer.Start(_proConfig.RemotePort, _proConfig.RemotePin);
            UpdateRemoteButtonVisual();
            if (!ok) SetStatus(msg, isWarning: true);
        }
        else
        {
            UpdateRemoteButtonVisual();
        }
    }

    private void DisposeRemoteServer() => _localServer.Dispose();

    private void UpdateRemoteButtonVisual()
    {
        if (RemoteOpenBtn == null) return;
        RemoteOpenBtn.BorderBrush = BrushFromHex(_localServer.IsRunning ? "#10B981" : "#2C364E");
    }

    private void OpenRemoteWindowBtn_Click(object sender, RoutedEventArgs e)
    {
        var win = new Controls.RemoteControlWindow(_localServer, _proConfig, (msg, warn) => SetStatus(msg, warn))
        {
            Owner = this
        };
        win.ShowDialog();
        UpdateRemoteButtonVisual();
    }

    private Task<object> BuildRemoteStateAsync()
    {
        return Dispatcher.InvokeAsync<object>(() =>
        {
            string uptime = "00:00:00";
            if (_isSessionRunning)
            {
                var sp = DateTime.Now - _sessionStartedAt;
                if (sp < TimeSpan.Zero) sp = TimeSpan.Zero;
                uptime = $"{(int)sp.TotalHours:D2}:{sp.Minutes:D2}:{sp.Seconds:D2}";
            }

            return new
            {
                isSessionRunning = _isSessionRunning,
                uptime,
                viewers = _currentViewers,
                subs = _sessionNewSubs + _sessionGiftSubs,
                donationsText = $"{_sessionDonationsTotal:0.00} {_config.DefaultCurrency}",
                obsConnected = _remoteObsSnapshot.IsConnected,
                obsStreaming = _remoteObsSnapshot.IsStreaming,
                obsRecording = _remoteObsSnapshot.IsRecording,
                obsFps = _remoteObsSnapshot.ActiveFps.ToString("0"),
                obsCpu = _remoteObsSnapshot.CpuUsage.ToString("0.0"),
                obsDrop = _remoteObsSnapshot.SkippedFrames,
                currentScene = _remoteObsSnapshot.CurrentScene,
                scenes = _remoteObsSnapshot.Scenes,
                chatSlow = _chatSlowOn,
                chatFollowers = _chatFollowerOn,
                chatEmote = _chatEmoteOn,
                presets = _proConfig.Presets.Select(p => new { id = p.Id, name = p.Name, category = p.Category }).ToList(),
                nowPlaying = new { isPlaying = _nowPlayingActive, title = _nowPlayingTitle, artist = _nowPlayingArtist },
                soundPads = _proConfig.SoundboardPads.Select(p => new { id = p.Id, name = p.Name, color = p.ColorHex }).ToList(),
                events = _eventFeed.Take(6).Select(e => new { badge = e.Badge, color = e.ColorHex, user = e.User, detail = e.Detail }).ToList()
            };
        }).Task;
    }

    private async Task<RemoteActionResult> ExecuteRemoteActionAsync(string action, string value)
    {
        switch (action)
        {
            case "obs_scene":
                if (!_obsService.IsConnected) return new RemoteActionResult(false, "OBS desligado.");
                await _obsService.SetSceneAsync(value);
                Dispatcher.Invoke(() => SetStatus($"AST Remote: cena OBS -> {value}"));
                return new RemoteActionResult(true, $"Cena OBS: {value}");

            case "obs_stream":
                if (!_obsService.IsConnected) return new RemoteActionResult(false, "OBS desligado.");
                await _obsService.ToggleStreamAsync();
                return new RemoteActionResult(true, "OBS Stream alternado!");

            case "obs_record":
                if (!_obsService.IsConnected) return new RemoteActionResult(false, "OBS desligado.");
                await _obsService.ToggleRecordAsync();
                return new RemoteActionResult(true, "OBS Gravacao alternada!");

            case "obs_replay":
                if (!_obsService.IsConnected) return new RemoteActionResult(false, "OBS desligado.");
                await _obsService.SaveReplayBufferAsync();
                Dispatcher.Invoke(() => SetStatus("AST Remote: Replay Buffer guardado no OBS!"));
                return new RemoteActionResult(true, "Replay Buffer guardado!");

            case "marker":
                return await Dispatcher.InvokeAsync(() =>
                {
                    MarkerNoteBox.Text = string.IsNullOrWhiteSpace(value) ? "Momento (AST Remote)" : value;
                    AddMarker();
                    if (_proConfig.SoundAlertsEnabled) _alerts.Play(StudioSoundKind.Confirm);
                    return new RemoteActionResult(true, "Marcador registado!");
                }).Task;

            case "clip":
                if (!_config.IsTwitchAuthenticated || string.IsNullOrEmpty(_config.TwitchUserId))
                    return new RemoteActionResult(false, "Liga primeiro a conta Twitch.");
                var (cOk, editUrl, cMsg) = await _twitchService.CreateClipAsync(
                    _config.TwitchClientId, _config.TwitchAccessToken, _config.TwitchUserId);
                if (cOk && !string.IsNullOrEmpty(editUrl))
                    Dispatcher.Invoke(() => { Clipboard.SetText(editUrl); RegisterSessionClip(editUrl, "Clip (AST Remote)"); SetStatus(cMsg); });
                return new RemoteActionResult(cOk, cMsg);

            case "ad":
                if (!_config.IsTwitchAuthenticated || string.IsNullOrEmpty(_config.TwitchUserId))
                    return new RemoteActionResult(false, "Liga primeiro a conta Twitch.");
                int.TryParse(value, out int secs);
                if (secs <= 0) secs = 30;
                var (aOk, aMsg) = await TwitchBroadcasterActions.StartCommercialAsync(
                    _config.TwitchClientId, _config.TwitchAccessToken, _config.TwitchUserId, secs);
                Dispatcher.Invoke(() => SetStatus(aMsg, !aOk));
                return new RemoteActionResult(aOk, aMsg);

            case "chat_slow":
                return await ToggleRemoteChatModeAsync("slow");

            case "chat_followers":
                return await ToggleRemoteChatModeAsync("followers");

            case "chat_emote":
                return await ToggleRemoteChatModeAsync("emote");

            case "toggle_session":
                return await Dispatcher.InvokeAsync(() =>
                {
                    ToggleSessionBtn_Click(this, new RoutedEventArgs());
                    return new RemoteActionResult(true, _isSessionRunning ? "Sessao iniciada!" : "Sessao terminada e relatorio gerado!");
                }).Task;

            case "preset":
                var preset = _proConfig.Presets.FirstOrDefault(p => p.Id == value);
                if (preset == null) return new RemoteActionResult(false, "Preset nao encontrado.");
                await Dispatcher.InvokeAsync(() => ApplyStreamPresetAsync(preset)).Task.Unwrap();
                return new RemoteActionResult(true, $"Preset '{preset.Name}' aplicado!");

            case "media_prev":
                await _mediaService.PreviousTrackAsync();
                return new RemoteActionResult(true, "Faixa anterior");
            case "media_playpause":
                await _mediaService.TogglePlayPauseAsync();
                return new RemoteActionResult(true, "Play / Pausa alternado");
            case "media_next":
                await _mediaService.NextTrackAsync();
                return new RemoteActionResult(true, "Faixa seguinte");
            case "sound_play":
                return TriggerSoundPadById(value);
            case "sound_stop_all":
                _soundboard.StopAll();
                return new RemoteActionResult(true, "Todos os sons parados!");
            case "panic_brb":
                return await ExecutePanicBrbMacroAsync();

            default:
                return new RemoteActionResult(false, $"Acao desconhecida: {action}");
        }
    }

    private async Task<RemoteActionResult> ToggleRemoteChatModeAsync(string kind)
    {
        if (!_config.IsTwitchAuthenticated || string.IsNullOrEmpty(_config.TwitchUserId))
            return new RemoteActionResult(false, "Liga primeiro a conta Twitch.");

        if (kind == "slow")
        {
            _chatSlowOn = !_chatSlowOn;
            var (ok, msg) = await TwitchBroadcasterActions.UpdateChatSettingAsync(
                _config.TwitchClientId, _config.TwitchAccessToken, _config.TwitchUserId,
                new { slow_mode = _chatSlowOn, slow_mode_wait_time = 10 },
                _chatSlowOn ? "Modo Lento (10s) ON" : "Modo Lento OFF");
            if (!ok) _chatSlowOn = !_chatSlowOn;
            Dispatcher.Invoke(() => { ChatSlowBtn.BorderBrush = BrushFromHex(_chatSlowOn ? "#A970FF" : "#2C364E"); SetStatus(msg, !ok); });
            return new RemoteActionResult(ok, msg);
        }
        if (kind == "followers")
        {
            _chatFollowerOn = !_chatFollowerOn;
            var (ok, msg) = await TwitchBroadcasterActions.UpdateChatSettingAsync(
                _config.TwitchClientId, _config.TwitchAccessToken, _config.TwitchUserId,
                new { follower_mode = _chatFollowerOn, follower_mode_duration = 10 },
                _chatFollowerOn ? "Chat So Seguidores ON" : "Chat aberto a todos");
            if (!ok) _chatFollowerOn = !_chatFollowerOn;
            Dispatcher.Invoke(() => { ChatFollowersBtn.BorderBrush = BrushFromHex(_chatFollowerOn ? "#A970FF" : "#2C364E"); SetStatus(msg, !ok); });
            return new RemoteActionResult(ok, msg);
        }

        _chatEmoteOn = !_chatEmoteOn;
        var (eOk, eMsg) = await TwitchBroadcasterActions.UpdateChatSettingAsync(
            _config.TwitchClientId, _config.TwitchAccessToken, _config.TwitchUserId,
            new { emote_mode = _chatEmoteOn },
            _chatEmoteOn ? "So Emotes ON" : "So Emotes OFF");
        if (!eOk) _chatEmoteOn = !_chatEmoteOn;
        Dispatcher.Invoke(() => { ChatEmoteOnlyBtn.BorderBrush = BrushFromHex(_chatEmoteOn ? "#A970FF" : "#2C364E"); SetStatus(eMsg, !eOk); });
        return new RemoteActionResult(eOk, eMsg);
    }

    private async Task<RemoteActionResult> TriggerQuickPanicBrbAsync()
    {
        if (_obsService.IsConnected)
        {
            var brbScene = _remoteObsSnapshot.Scenes.FirstOrDefault(s =>
                s.Contains("BRB", StringComparison.OrdinalIgnoreCase) ||
                s.Contains("Pausa", StringComparison.OrdinalIgnoreCase) ||
                s.Contains("Volto", StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrEmpty(brbScene))
                await _obsService.SetSceneAsync(brbScene);
        }

        if (_config.IsTwitchAuthenticated && !string.IsNullOrEmpty(_config.TwitchUserId))
        {
            await TwitchBroadcasterActions.SendAnnouncementAsync(
                _config.TwitchClientId, _config.TwitchAccessToken, _config.TwitchUserId,
                "Pausa rapida! Voltamos ja dentro de momentos.", "orange");
        }

        Dispatcher.Invoke(() =>
        {
            if (_proConfig.SoundAlertsEnabled) _alerts.Play(StudioSoundKind.HealthWarning);
            SetStatus("PANICO / BRB disparado via AST Remote!", isWarning: true);
        });
        return new RemoteActionResult(true, "Modo Panico / BRB ativado!");
    }
}
