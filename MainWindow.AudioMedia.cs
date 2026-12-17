using System;
using System.IO;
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
    private static readonly string[] SoundPadPalette =
    {
        "#9146FF", "#10B981", "#F59E0B", "#38BDF8", "#EC4899", "#EF4444"
    };

    private readonly WindowsMediaService _mediaService = new();
    private readonly SoundboardService _soundboard = new();
    private readonly DispatcherTimer _mediaPollTimer = new();
    private NowPlayingSnapshot _latestMedia = new(false, false, "", "", "", "");
    private bool _loadingAudioUi;

    private void InitializeAudioAndMedia()
    {
        _loadingAudioUi = true;
        PopulateSoundboardDevices();
        SoundboardMasterSlider.Value = Math.Round(Math.Clamp(_proConfig.SoundboardMasterVolume, 0.0, 1.0) * 100.0);
        SoundboardMasterPctText.Text = $"{(int)SoundboardMasterSlider.Value}%";
        AudioWriteTxtCheck.IsChecked = _proConfig.WriteNowPlayingTxt;
        _loadingAudioUi = false;

        RenderSoundboardPads();

        _mediaPollTimer.Interval = TimeSpan.FromSeconds(2);
        _mediaPollTimer.Tick += async (_, _) => await PollWindowsMediaAsync();
        _mediaPollTimer.Start();
        _ = PollWindowsMediaAsync();
    }

    private void DisposeAudioAndMedia()
    {
        _mediaPollTimer.Stop();
        _soundboard.Dispose();
    }

    private void PopulateSoundboardDevices()
    {
        SoundboardDeviceCombo.Items.Clear();
        var devices = SoundboardService.GetOutputDevices();
        int selectedIdx = 0;

        for (int i = 0; i < devices.Count; i++)
        {
            SoundboardDeviceCombo.Items.Add(devices[i]);
            if (devices[i].DeviceNumber == _proConfig.SoundboardOutputDevice)
                selectedIdx = i;
        }

        SoundboardDeviceCombo.DisplayMemberPath = nameof(AudioDeviceOption.DisplayName);
        if (SoundboardDeviceCombo.Items.Count > 0)
            SoundboardDeviceCombo.SelectedIndex = selectedIdx;
    }

    // ==================== AGORA A TOCAR (WINDOWS SMTC) ====================

    private async Task PollWindowsMediaAsync()
    {
        var snap = await _mediaService.GetCurrentAsync();
        _latestMedia = snap;

        // Alimenta automaticamente o Overlay OBS (/overlay/nowplaying) e o AST Remote
        _nowPlayingActive = snap.IsPlaying;
        _nowPlayingTitle = snap.Title;
        _nowPlayingArtist = snap.Artist;

        _mediaService.SyncNowPlayingTxt(snap, _proConfig.WriteNowPlayingTxt);

        if (snap.HasSession)
        {
            string line = string.IsNullOrWhiteSpace(snap.Artist) ? snap.Title : $"{snap.Title} — {snap.Artist}";
            DashNowPlayingTitle.Text = line;
            DashNowPlayingTitle.Foreground = BrushFromHex(snap.IsPlaying ? "#F1F5F9" : "#94A3B8");
            DashNowPlayingMeta.Text = snap.IsPlaying ? $"A TOCAR ({snap.SourceApp})" : $"EM PAUSA ({snap.SourceApp})";
            DashMediaPlayPauseBtn.Content = snap.IsPlaying ? "⏸" : "▶";

            AudioNowPlayingTitle.Text = snap.Title;
            AudioNowPlayingArtist.Text = string.IsNullOrWhiteSpace(snap.Artist) ? "Artista desconhecido" : snap.Artist;
            AudioNowPlayingApp.Text = snap.IsPlaying
                ? $"A TOCAR • {snap.SourceApp}" + (string.IsNullOrWhiteSpace(snap.Album) ? "" : $" • {snap.Album}")
                : $"EM PAUSA • {snap.SourceApp}";
            AudioPlayPauseBtn.Content = snap.IsPlaying ? "⏸ Pausa" : "▶ Tocar";
        }
        else
        {
            DashNowPlayingTitle.Text = "Sem musica detetada";
            DashNowPlayingTitle.Foreground = BrushFromHex("#64748B");
            DashNowPlayingMeta.Text = "Abre Spotify, YouTube Music ou navegador";
            DashMediaPlayPauseBtn.Content = "▶";

            AudioNowPlayingTitle.Text = "Nenhuma musica ativa";
            AudioNowPlayingArtist.Text = "Inicia musica no Spotify, YouTube Music, Apple Music ou navegador.";
            AudioNowPlayingApp.Text = "A aguardar sessao media do Windows...";
            AudioPlayPauseBtn.Content = "▶ Tocar";
        }
    }

    private async void MediaPrevBtn_Click(object sender, RoutedEventArgs e)
    {
        await _mediaService.PreviousTrackAsync();
        await Task.Delay(250);
        await PollWindowsMediaAsync();
    }

    private async void MediaPlayPauseBtn_Click(object sender, RoutedEventArgs e)
    {
        await _mediaService.TogglePlayPauseAsync();
        await Task.Delay(250);
        await PollWindowsMediaAsync();
    }

    private async void MediaNextBtn_Click(object sender, RoutedEventArgs e)
    {
        await _mediaService.NextTrackAsync();
        await Task.Delay(250);
        await PollWindowsMediaAsync();
    }

    private async void SendNowPlayingChatBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!_latestMedia.HasSession)
        {
            SetStatus("Nenhuma musica ativa para enviar ao chat.", isWarning: true);
            return;
        }

        string template = string.IsNullOrWhiteSpace(_proConfig.NowPlayingChatTemplate)
            ? "Agora a tocar: {titulo} — {artista}"
            : _proConfig.NowPlayingChatTemplate;

        string msg = template
            .Replace("{titulo}", _latestMedia.Title, StringComparison.OrdinalIgnoreCase)
            .Replace("{artista}", string.IsNullOrWhiteSpace(_latestMedia.Artist) ? "Desconhecido" : _latestMedia.Artist, StringComparison.OrdinalIgnoreCase);

        if (_config.IsTwitchAuthenticated && !string.IsNullOrEmpty(_config.TwitchUserId))
        {
            var (ok, resp) = await TwitchBroadcasterActions.SendAnnouncementAsync(
                _config.TwitchClientId, _config.TwitchAccessToken, _config.TwitchUserId, msg, "green");
            SetStatus(ok ? $"Musica enviada para o chat: {msg}" : resp, isWarning: !ok);
        }
        else
        {
            Clipboard.SetText(msg);
            SetStatus($"Copiado (Twitch offline): {msg}");
        }
    }

    private void AudioWriteTxtCheck_Click(object sender, RoutedEventArgs e)
    {
        if (_loadingAudioUi) return;
        _proConfig.WriteNowPlayingTxt = AudioWriteTxtCheck.IsChecked == true;
        StudioProStore.Save(_proConfig);
        _mediaService.SyncNowPlayingTxt(_latestMedia, _proConfig.WriteNowPlayingTxt);
        SetStatus(_proConfig.WriteNowPlayingTxt
            ? $"Ficheiro OBS ativo: {WindowsMediaService.NowPlayingTxtPath}"
            : "Escrita de NowPlaying.txt desativada.");
    }

    private void OpenNowPlayingTxtFolderBtn_Click(object sender, RoutedEventArgs e)
    {
        _mediaService.SyncNowPlayingTxt(_latestMedia, true);
        Clipboard.SetText(WindowsMediaService.NowPlayingTxtPath);
        SetStatus($"Caminho de NowPlaying.txt copiado para o OBS: {WindowsMediaService.NowPlayingTxtPath}");
    }

    private void GoToAudioViewBtn_Click(object sender, RoutedEventArgs e) => SwitchView("Audio");

    // ==================== SOUNDBOARD DE ESTUDIO ====================

    private void SoundboardDeviceCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingAudioUi) return;
        if (SoundboardDeviceCombo.SelectedItem is AudioDeviceOption opt)
        {
            _proConfig.SoundboardOutputDevice = opt.DeviceNumber;
            StudioProStore.Save(_proConfig);
            SetStatus($"Saida de audio do Soundboard: {opt.DisplayName}");
        }
    }

    private void SoundboardRefreshDevicesBtn_Click(object sender, RoutedEventArgs e)
    {
        _loadingAudioUi = true;
        PopulateSoundboardDevices();
        _loadingAudioUi = false;
        SetStatus("Lista de dispositivos de saida de audio atualizada.");
    }

    private void SoundboardMasterSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loadingAudioUi || SoundboardMasterPctText == null) return;
        int pct = (int)Math.Round(e.NewValue);
        SoundboardMasterPctText.Text = $"{pct}%";
        _proConfig.SoundboardMasterVolume = pct / 100.0;
        StudioProStore.Save(_proConfig);
    }

    private void SoundboardStopAllBtn_Click(object sender, RoutedEventArgs e)
    {
        _soundboard.StopAll();
        SetStatus("Todos os sons do Soundboard foram parados.");
    }

    private void AddSoundPadBtn_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Selecionar Efeitos Sonoros para o Soundboard",
            Filter = "Ficheiros de Audio (*.mp3;*.wav;*.m4a;*.aiff;*.wma)|*.mp3;*.wav;*.m4a;*.aiff;*.wma|Todos os ficheiros (*.*)|*.*",
            Multiselect = true
        };

        if (dlg.ShowDialog(this) != true) return;

        foreach (var path in dlg.FileNames)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            string color = SoundPadPalette[_proConfig.SoundboardPads.Count % SoundPadPalette.Length];
            _proConfig.SoundboardPads.Add(new SoundboardPad
            {
                Name = name,
                FilePath = path,
                Volume = 0.85,
                ColorHex = color
            });
        }

        StudioProStore.Save(_proConfig);
        RenderSoundboardPads();
        SetStatus($"{dlg.FileNames.Length} efeito(s) adicionado(s) ao Soundboard!");
    }

    private void TriggerSoundPadByIndex(int index)
    {
        if (index < 0 || index >= _proConfig.SoundboardPads.Count) return;
        PlaySoundPad(_proConfig.SoundboardPads[index]);
    }

    private RemoteActionResult TriggerSoundPadById(string id)
    {
        var pad = _proConfig.SoundboardPads.FirstOrDefault(p => p.Id == id);
        if (pad == null) return new RemoteActionResult(false, "Som nao encontrado.");
        var (ok, msg) = _soundboard.PlayPad(pad, _proConfig.SoundboardMasterVolume, _proConfig.SoundboardOutputDevice);
        Dispatcher.Invoke(() => SetStatus(msg, !ok));
        return new RemoteActionResult(ok, msg);
    }

    private void PlaySoundPad(SoundboardPad pad)
    {
        var (ok, msg) = _soundboard.PlayPad(pad, _proConfig.SoundboardMasterVolume, _proConfig.SoundboardOutputDevice);
        SetStatus(msg, !ok);
    }

    private void RenderSoundboardPads()
    {
        if (SoundboardPadsPanel == null) return;
        SoundboardPadsPanel.Children.Clear();

        if (_proConfig.SoundboardPads.Count == 0)
        {
            SoundboardPadsPanel.Children.Add(new Border
            {
                Background = BrushFromHex("#0F121A"),
                BorderBrush = BrushFromHex("#232B3E"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(18),
                Child = new TextBlock
                {
                    Text = "Ainda nao tens sons carregados. Clica em '+ Adicionar Som (.mp3/.wav)' acima para criar a tua grelha de Soundboard (podes selecionar varios ficheiros de uma vez).",
                    Foreground = BrushFromHex("#94A3B8"),
                    FontSize = 12.5,
                    TextWrapping = TextWrapping.Wrap,
                    MaxWidth = 620
                }
            });
            return;
        }

        for (int i = 0; i < _proConfig.SoundboardPads.Count; i++)
        {
            var pad = _proConfig.SoundboardPads[i];
            int padNum = i + 1;
            string accent = string.IsNullOrWhiteSpace(pad.ColorHex) ? "#9146FF" : pad.ColorHex;

            var card = new Border
            {
                Width = 205,
                Background = BrushFromHex("#0F121A"),
                BorderBrush = BrushFromHex(accent),
                BorderThickness = new Thickness(1.4),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(11, 9, 11, 9),
                Margin = new Thickness(0, 0, 10, 10)
            };

            var stack = new StackPanel();

            var top = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var rightBtns = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(rightBtns, Dock.Right);

            var editBtn = new Button
            {
                Content = "✎",
                Width = 22,
                Height = 22,
                Padding = new Thickness(0),
                FontSize = 11,
                Style = (Style)FindResource("StudioSecondaryButtonStyle"),
                Margin = new Thickness(0, 0, 4, 0),
                ToolTip = "Renomear ou trocar cor"
            };
            editBtn.Click += (_, _) => EditSoundPadDialog(pad);

            rightBtns.Children.Add(editBtn);
            rightBtns.Children.Add(MakeMiniDeleteButton(() =>
            {
                _proConfig.SoundboardPads.Remove(pad);
                StudioProStore.Save(_proConfig);
                RenderSoundboardPads();
            }));
            top.Children.Add(rightBtns);

            string hkText = padNum <= 6 ? $"Ctrl+Alt+{padNum}" : $"#{padNum}";
            top.Children.Add(new Border
            {
                Background = BrushFromHex("#1A2132"),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 2, 6, 2),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = hkText, FontFamily = new FontFamily("Consolas"), FontSize = 9.5, Foreground = BrushFromHex(accent) }
            });
            stack.Children.Add(top);

            var playBtn = new Button
            {
                Content = new TextBlock
                {
                    Text = pad.Name,
                    FontSize = 13,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White,
                    TextTrimming = TextTrimming.CharacterEllipsis
                },
                Height = 44,
                Background = BrushFromHex("#1A2132"),
                BorderBrush = BrushFromHex(accent),
                Style = (Style)FindResource("StudioSecondaryButtonStyle"),
                Margin = new Thickness(0, 0, 0, 8),
                ToolTip = $"Reproduzir '{pad.Name}' ({Path.GetFileName(pad.FilePath)})"
            };
            playBtn.Click += (_, _) => PlaySoundPad(pad);
            stack.Children.Add(playBtn);

            var volRow = new DockPanel();
            int volPct = (int)Math.Round(Math.Clamp(pad.Volume, 0.0, 1.0) * 100.0);
            var pctLbl = new TextBlock
            {
                Text = $"{volPct}%",
                FontFamily = new FontFamily("Consolas"),
                FontSize = 10,
                Foreground = BrushFromHex("#94A3B8"),
                Width = 34,
                TextAlignment = TextAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(pctLbl, Dock.Right);
            volRow.Children.Add(pctLbl);

            var slider = new Slider
            {
                Minimum = 0,
                Maximum = 100,
                Value = volPct,
                IsMoveToPointEnabled = true,
                VerticalAlignment = VerticalAlignment.Center
            };
            slider.ValueChanged += (_, ev) =>
            {
                int v = (int)Math.Round(ev.NewValue);
                pctLbl.Text = $"{v}%";
                pad.Volume = v / 100.0;
            };
            slider.PreviewMouseUp += (_, _) => StudioProStore.Save(_proConfig);
            volRow.Children.Add(slider);

            stack.Children.Add(volRow);
            card.Child = stack;
            SoundboardPadsPanel.Children.Add(card);
        }
    }

    private void EditSoundPadDialog(SoundboardPad pad)
    {
        string? newName = PromptQuickInput("EDITAR SOM DO SOUNDBOARD", "Nome do botao:", pad.Name);
        if (string.IsNullOrWhiteSpace(newName)) return;

        pad.Name = newName;
        int curIdx = Array.IndexOf(SoundPadPalette, pad.ColorHex);
        pad.ColorHex = SoundPadPalette[(curIdx + 1) % SoundPadPalette.Length];
        StudioProStore.Save(_proConfig);
        RenderSoundboardPads();
    }
}
