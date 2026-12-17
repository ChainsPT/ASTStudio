using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ASTStudio.Models;

namespace ASTStudio;

public partial class MainWindow
{
    private ObsStateSnapshot _mixerObsState = new();
    private bool _mixerPanelExpanded = true;
    private bool _isPanicBrbActive;
    private string _prePanicScene = string.Empty;
    private string _prePanicMutedMic = string.Empty;
    private bool _panicForcedEmoteOnly;
    private DateTime _lastSliderSendUtc = DateTime.MinValue;

    private void InitializeObsMixerAndPanic()
    {
        _obsService.StateUpdated += st => Dispatcher.Invoke(() => RenderObsMixerAndSources(st));
        UpdatePanicButtonUi();
    }

    private void ToggleObsMixerPanelBtn_Click(object sender, RoutedEventArgs e)
    {
        _mixerPanelExpanded = !_mixerPanelExpanded;
        ObsMixerSection.Visibility = _mixerPanelExpanded ? Visibility.Visible : Visibility.Collapsed;
        ToggleObsMixerPanelBtn.Content = _mixerPanelExpanded ? "Mixer ▴" : "Mixer ▾";
    }

    private async void ObsRefreshMixerBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!_obsService.IsConnected)
        {
            SetStatus("Liga primeiro ao OBS Studio.", isWarning: true);
            return;
        }
        await _obsService.RefreshMixerAndSourcesAsync();
        SetStatus("Mixer de audio e fontes da cena sincronizados com o OBS.");
    }

    private async void ObsToggleReplayBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!_obsService.IsConnected)
        {
            SetStatus("Liga primeiro ao OBS Studio.", isWarning: true);
            return;
        }
        await _obsService.ToggleReplayBufferAsync();
    }

    private async void ObsSaveReplayBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!_obsService.IsConnected)
        {
            SetStatus("Liga primeiro ao OBS Studio para guardar o Replay Buffer.", isWarning: true);
            return;
        }
        await _obsService.SaveReplayBufferAsync();
        if (_proConfig.SoundAlertsEnabled) _alerts.Play(StudioSoundKind.Confirm);
        SetStatus("Replay Buffer guardado pelo OBS Studio!");
    }

    private void RenderObsMixerAndSources(ObsStateSnapshot st)
    {
        _mixerObsState = st;

        if (ObsReplayToggleBtn != null)
        {
            ObsReplayToggleBtn.Content = st.IsReplayBufferActive ? "BUF: ON" : "BUF: OFF";
            ObsReplayToggleBtn.BorderBrush = BrushFromHex(st.IsReplayBufferActive ? "#F59E0B" : "#2C364E");
        }

        if (ObsAudioMixerPanel == null || ObsSceneSourcesPanel == null) return;

        ObsAudioMixerPanel.Children.Clear();
        ObsSceneSourcesPanel.Children.Clear();

        if (!st.IsConnected)
        {
            ObsMixerSceneLabel.Text = "OBS desligado";
            ObsAudioMixerPanel.Children.Add(new TextBlock
            {
                Text = "Liga o OBS Studio para controlar o volume e Mute do Microfone, Audio do PC e Musica em direto.",
                FontSize = 11.5,
                Foreground = BrushFromHex("#64748B"),
                TextWrapping = TextWrapping.Wrap
            });
            ObsSceneSourcesPanel.Children.Add(new TextBlock
            {
                Text = "As fontes da cena ativa (Webcam, Jogo, Overlays) aparecem aqui para mostrar/esconder num clique.",
                FontSize = 11.5,
                Foreground = BrushFromHex("#64748B"),
                TextWrapping = TextWrapping.Wrap
            });
            return;
        }

        ObsMixerSceneLabel.Text = $"Cena ativa: {st.CurrentScene} ({st.SceneItems.Count} fontes)";

        // 1. Mixer de Audio
        if (st.AudioInputs.Count == 0)
        {
            ObsAudioMixerPanel.Children.Add(new TextBlock
            {
                Text = "Nenhuma fonte de audio detetada. Clica em 'Atualizar' ou confirma as fontes no OBS.",
                FontSize = 11.5,
                Foreground = BrushFromHex("#64748B")
            });
        }
        else
        {
            foreach (var audio in st.AudioInputs)
            {
                var input = audio;
                int pct = (int)Math.Round(Math.Clamp(Math.Sqrt(Math.Max(0, input.VolumeMul)) * 100.0, 0, 100));

                var row = new Grid { Margin = new Thickness(0, 0, 0, 6) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(135) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(58) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(42) });

                var nameTxt = new TextBlock
                {
                    Text = input.Name,
                    FontSize = 11.5,
                    FontWeight = FontWeights.Medium,
                    Foreground = BrushFromHex(input.IsMuted ? "#64748B" : "#F1F5F9"),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    ToolTip = input.Name,
                    Margin = new Thickness(0, 0, 6, 0)
                };

                var muteBtn = new Button
                {
                    Content = input.IsMuted ? "MUTE" : "ON",
                    Style = (Style)FindResource("StudioSecondaryButtonStyle"),
                    Padding = new Thickness(6, 2, 6, 2),
                    FontSize = 10,
                    Margin = new Thickness(0, 0, 8, 0),
                    Background = BrushFromHex(input.IsMuted ? "#3B1219" : "#122B22"),
                    BorderBrush = BrushFromHex(input.IsMuted ? "#EF4444" : "#10B981"),
                    Foreground = BrushFromHex(input.IsMuted ? "#FCA5A5" : "#6EE7B7")
                };
                muteBtn.Click += async (_, _) => await _obsService.ToggleInputMuteAsync(input.Name);

                var pctTxt = new TextBlock
                {
                    Text = $"{pct}%",
                    FontFamily = new FontFamily("Consolas"),
                    FontSize = 10.5,
                    Foreground = BrushFromHex(input.IsMuted ? "#64748B" : "#A970FF"),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center
                };

                var slider = new Slider
                {
                    Minimum = 0,
                    Maximum = 100,
                    Value = pct,
                    VerticalAlignment = VerticalAlignment.Center,
                    IsMoveToPointEnabled = true
                };

                slider.ValueChanged += async (_, e) =>
                {
                    int newPct = (int)Math.Round(e.NewValue);
                    pctTxt.Text = $"{newPct}%";
                    if ((DateTime.UtcNow - _lastSliderSendUtc).TotalMilliseconds < 70) return;
                    _lastSliderSendUtc = DateTime.UtcNow;
                    double mul = Math.Pow(newPct / 100.0, 2.0);
                    await _obsService.SetInputVolumeMulAsync(input.Name, mul);
                };

                slider.PreviewMouseUp += async (_, _) =>
                {
                    double mul = Math.Pow(slider.Value / 100.0, 2.0);
                    await _obsService.SetInputVolumeMulAsync(input.Name, mul);
                };

                Grid.SetColumn(nameTxt, 0);
                Grid.SetColumn(muteBtn, 1);
                Grid.SetColumn(slider, 2);
                Grid.SetColumn(pctTxt, 3);

                row.Children.Add(nameTxt);
                row.Children.Add(muteBtn);
                row.Children.Add(slider);
                row.Children.Add(pctTxt);
                ObsAudioMixerPanel.Children.Add(row);
            }
        }

        // 2. Fontes da Cena Atual (Show / Hide)
        if (st.SceneItems.Count == 0)
        {
            ObsSceneSourcesPanel.Children.Add(new TextBlock
            {
                Text = "Sem fontes nesta cena.",
                FontSize = 11.5,
                Foreground = BrushFromHex("#64748B")
            });
        }
        else
        {
            foreach (var item in st.SceneItems)
            {
                var src = item;
                var btn = new Button
                {
                    Content = src.IsEnabled ? $"● {src.SourceName}" : $"○ {src.SourceName}",
                    Style = (Style)FindResource("StudioSecondaryButtonStyle"),
                    Padding = new Thickness(9, 4, 9, 4),
                    FontSize = 11,
                    Margin = new Thickness(0, 0, 6, 6),
                    Background = BrushFromHex(src.IsEnabled ? "#142420" : "#121621"),
                    BorderBrush = BrushFromHex(src.IsEnabled ? "#10B981" : "#2C364E"),
                    Foreground = BrushFromHex(src.IsEnabled ? "#E2E8F0" : "#64748B"),
                    ToolTip = src.IsEnabled ? "Visivel — clica para esconder no OBS" : "Oculta — clica para mostrar no OBS"
                };
                string sceneName = st.CurrentScene;
                btn.Click += async (_, _) => await _obsService.SetSceneItemEnabledAsync(sceneName, src.SceneItemId, !src.IsEnabled);
                ObsSceneSourcesPanel.Children.Add(btn);
            }
        }
    }

    // ==================== MACRO BOTAO DE PANICO / BRB ====================

    private async void PanicBrbBtn_Click(object sender, RoutedEventArgs e)
    {
        var res = await ExecutePanicBrbMacroAsync();
        SetStatus(res.Message, isWarning: !res.Ok);
    }

    private void UpdatePanicButtonUi()
    {
        if (ObsPanicBtn == null) return;
        if (_isPanicBrbActive)
        {
            ObsPanicBtn.Content = "SAIR DE BRB";
            ObsPanicBtn.Background = BrushFromHex("#DC2626");
            ObsPanicBtn.BorderBrush = BrushFromHex("#FCA5A5");
            ObsPanicBtn.Foreground = Brushes.White;
        }
        else
        {
            ObsPanicBtn.Content = "PANICO / BRB";
            ObsPanicBtn.Background = BrushFromHex("#2B1218");
            ObsPanicBtn.BorderBrush = BrushFromHex("#EF4444");
            ObsPanicBtn.Foreground = BrushFromHex("#FCA5A5");
        }
    }

    private async Task<RemoteActionResult> ExecutePanicBrbMacroAsync()
    {
        var actionsDone = new List<string>();

        if (!_isPanicBrbActive)
        {
            _isPanicBrbActive = true;
            _prePanicScene = _mixerObsState.CurrentScene;
            _prePanicMutedMic = string.Empty;
            _panicForcedEmoteOnly = false;

            if (_obsService.IsConnected)
            {
                // 1. Mudar para cena BRB/Pausa
                string? targetScene = !string.IsNullOrWhiteSpace(_proConfig.PanicSceneName)
                    ? _proConfig.PanicSceneName.Trim()
                    : _mixerObsState.Scenes.FirstOrDefault(s =>
                        s.Contains("BRB", StringComparison.OrdinalIgnoreCase) ||
                        s.Contains("Pausa", StringComparison.OrdinalIgnoreCase) ||
                        s.Contains("Volto", StringComparison.OrdinalIgnoreCase) ||
                        s.Contains("Intervalo", StringComparison.OrdinalIgnoreCase));

                if (!string.IsNullOrWhiteSpace(targetScene))
                {
                    await _obsService.SetSceneAsync(targetScene);
                    actionsDone.Add($"Cena '{targetScene}'");
                }

                // 2. Silenciar Microfone
                string? micName = !string.IsNullOrWhiteSpace(_proConfig.PanicMuteMicName)
                    ? _proConfig.PanicMuteMicName.Trim()
                    : _mixerObsState.AudioInputs
                        .Select(a => a.Name)
                        .FirstOrDefault(n =>
                            n.Contains("Mic", StringComparison.OrdinalIgnoreCase) ||
                            n.Contains("Micro", StringComparison.OrdinalIgnoreCase) ||
                            n.Contains("Voz", StringComparison.OrdinalIgnoreCase));

                if (!string.IsNullOrWhiteSpace(micName))
                {
                    await _obsService.SetInputMuteAsync(micName, true);
                    _prePanicMutedMic = micName;
                    actionsDone.Add($"Mute '{micName}'");
                }
            }

            // 3. Chat So Emotes + Aviso na Twitch
            if (_config.IsTwitchAuthenticated && !string.IsNullOrEmpty(_config.TwitchUserId))
            {
                if (_proConfig.PanicEnableEmoteOnly && !_chatEmoteOn)
                {
                    var (eOk, _) = await TwitchBroadcasterActions.UpdateChatSettingAsync(
                        _config.TwitchClientId, _config.TwitchAccessToken, _config.TwitchUserId,
                        new { emote_mode = true }, "So Emotes ON");
                    if (eOk)
                    {
                        _chatEmoteOn = true;
                        _panicForcedEmoteOnly = true;
                        Dispatcher.Invoke(() => ChatEmoteOnlyBtn.BorderBrush = BrushFromHex("#A970FF"));
                        actionsDone.Add("Chat So Emotes");
                    }
                }

                if (_proConfig.PanicSendChatAnnouncement && !string.IsNullOrWhiteSpace(_proConfig.PanicChatMessage))
                {
                    var (aOk, _) = await TwitchBroadcasterActions.SendAnnouncementAsync(
                        _config.TwitchClientId, _config.TwitchAccessToken, _config.TwitchUserId,
                        _proConfig.PanicChatMessage, "orange");
                    if (aOk) actionsDone.Add("Aviso Chat");
                }
            }

            Dispatcher.Invoke(() =>
            {
                UpdatePanicButtonUi();
                if (_proConfig.SoundAlertsEnabled) _alerts.Play(StudioSoundKind.HealthWarning);
            });

            string summary = actionsDone.Count > 0 ? string.Join(" + ", actionsDone) : "Estado BRB ativo (liga OBS/Twitch para automacao completa)";
            return new RemoteActionResult(true, $"PANICO / BRB ATIVO: {summary}");
        }
        else
        {
            _isPanicBrbActive = false;

            if (_obsService.IsConnected)
            {
                if (!string.IsNullOrWhiteSpace(_prePanicScene))
                {
                    await _obsService.SetSceneAsync(_prePanicScene);
                    actionsDone.Add($"Cena '{_prePanicScene}'");
                }

                if (!string.IsNullOrWhiteSpace(_prePanicMutedMic))
                {
                    await _obsService.SetInputMuteAsync(_prePanicMutedMic, false);
                    actionsDone.Add($"Unmute '{_prePanicMutedMic}'");
                }
            }

            if (_panicForcedEmoteOnly && _config.IsTwitchAuthenticated && !string.IsNullOrEmpty(_config.TwitchUserId))
            {
                var (eOk, _) = await TwitchBroadcasterActions.UpdateChatSettingAsync(
                    _config.TwitchClientId, _config.TwitchAccessToken, _config.TwitchUserId,
                    new { emote_mode = false }, "Chat restaurado");
                if (eOk)
                {
                    _chatEmoteOn = false;
                    _panicForcedEmoteOnly = false;
                    Dispatcher.Invoke(() => ChatEmoteOnlyBtn.BorderBrush = BrushFromHex("#2C364E"));
                    actionsDone.Add("Chat Normal");
                }
            }

            Dispatcher.Invoke(() =>
            {
                UpdatePanicButtonUi();
                if (_proConfig.SoundAlertsEnabled) _alerts.Play(StudioSoundKind.Confirm);
            });

            string summary = actionsDone.Count > 0 ? string.Join(" + ", actionsDone) : "Modo BRB desativado";
            return new RemoteActionResult(true, $"DE VOLTA A LIVE: {summary}");
        }
    }

    private void ConfigurePanicBtn_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Window
        {
            Title = "Configurar Botao de Panico / BRB",
            Width = 450,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            Background = BrushFromHex("#0B0D12"),
            Owner = this
        };

        var sceneCombo = new ComboBox { IsEditable = true, Height = 32, Margin = new Thickness(0, 0, 0, 10), Text = _proConfig.PanicSceneName };
        foreach (var sc in _mixerObsState.Scenes) sceneCombo.Items.Add(sc);

        var micCombo = new ComboBox { IsEditable = true, Height = 32, Margin = new Thickness(0, 0, 0, 10), Text = _proConfig.PanicMuteMicName };
        foreach (var au in _mixerObsState.AudioInputs) micCombo.Items.Add(au.Name);

        var emoteChk = new CheckBox { Content = "Ativar chat 'So Emotes' durante o Panico/BRB", IsChecked = _proConfig.PanicEnableEmoteOnly, Foreground = BrushFromHex("#F1F5F9"), Margin = new Thickness(0, 0, 0, 6) };
        var chatChk = new CheckBox { Content = "Enviar anuncio automatico no chat da Twitch", IsChecked = _proConfig.PanicSendChatAnnouncement, Foreground = BrushFromHex("#F1F5F9"), Margin = new Thickness(0, 0, 0, 8) };
        var msgBox = new TextBox { Style = (Style)FindResource("StudioTextBoxStyle"), Text = _proConfig.PanicChatMessage, Margin = new Thickness(0, 0, 0, 14) };

        var saveBtn = new Button { Content = "Guardar Macro", Style = (Style)FindResource("StudioPrimaryButtonStyle") };
        var cancelBtn = new Button { Content = "Cancelar", Style = (Style)FindResource("StudioSecondaryButtonStyle"), Margin = new Thickness(0, 0, 8, 0) };

        saveBtn.Click += (_, _) =>
        {
            _proConfig.PanicSceneName = sceneCombo.Text.Trim();
            _proConfig.PanicMuteMicName = micCombo.Text.Trim();
            _proConfig.PanicEnableEmoteOnly = emoteChk.IsChecked == true;
            _proConfig.PanicSendChatAnnouncement = chatChk.IsChecked == true;
            _proConfig.PanicChatMessage = msgBox.Text.Trim();
            StudioProStore.Save(_proConfig);
            SetStatus("Macro do Botao de Panico / BRB guardada!");
            dlg.Close();
        };
        cancelBtn.Click += (_, _) => dlg.Close();

        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        btns.Children.Add(cancelBtn);
        btns.Children.Add(saveBtn);

        var sp = new StackPanel();
        sp.Children.Add(new TextBlock { Text = "CONFIGURAR MACRO PANICO / BRB (CTRL+SHIFT+P)", FontFamily = new FontFamily("Consolas"), FontSize = 12, FontWeight = FontWeights.Bold, Foreground = BrushFromHex("#FCA5A5"), Margin = new Thickness(0, 0, 0, 10) });
        sp.Children.Add(new TextBlock { Text = "CENA OBS PARA BRB / PRIVACIDADE (VAZIO = AUTO-DETETAR 'BRB'/'PAUSA')", FontFamily = new FontFamily("Consolas"), FontSize = 9.5, Foreground = BrushFromHex("#94A3B8"), Margin = new Thickness(0, 0, 0, 4) });
        sp.Children.Add(sceneCombo);
        sp.Children.Add(new TextBlock { Text = "MICROFONE A SILENCIAR NO OBS (VAZIO = AUTO-DETETAR 'MIC')", FontFamily = new FontFamily("Consolas"), FontSize = 9.5, Foreground = BrushFromHex("#94A3B8"), Margin = new Thickness(0, 0, 0, 4) });
        sp.Children.Add(micCombo);
        sp.Children.Add(emoteChk);
        sp.Children.Add(chatChk);
        sp.Children.Add(new TextBlock { Text = "MENSAGEM DE ANUNCIO NO CHAT", FontFamily = new FontFamily("Consolas"), FontSize = 9.5, Foreground = BrushFromHex("#94A3B8"), Margin = new Thickness(0, 2, 0, 4) });
        sp.Children.Add(msgBox);
        sp.Children.Add(btns);

        dlg.Content = new Border
        {
            Background = BrushFromHex("#141925"),
            BorderBrush = BrushFromHex("#EF4444"),
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(18),
            Child = sp
        };

        dlg.ShowDialog();
    }
}
