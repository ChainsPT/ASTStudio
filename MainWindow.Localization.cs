using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ASTStudio.Controls;
using ASTStudio.Models;

namespace ASTStudio;

public partial class MainWindow
{
    private bool _twitchActionsExpanded = true;

    private void InitializeOrganizationAndLocalization()
    {
        StudioLocalization.Initialize(_proConfig.Language);
        ApplyCurrentLanguageToUi();

        ApplyGrowthSectionFilter("All");
        ApplySettingsSectionFilter("All");

        PreviewKeyDown += (_, ke) =>
        {
            if (ke.Key == Key.K && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                ke.Handled = true;
                OpenCommandPalette();
            }
        };
    }

    private void LangToggleBtn_Click(object sender, RoutedEventArgs e)
    {
        string next = StudioLocalization.IsEnglish ? "pt-PT" : "en-US";
        SwitchAppLanguage(next);
    }

    private void SettingsLangPtBtn_Click(object sender, RoutedEventArgs e) => SwitchAppLanguage("pt-PT");
    private void SettingsLangEnBtn_Click(object sender, RoutedEventArgs e) => SwitchAppLanguage("en-US");

    private void SwitchAppLanguage(string lang)
    {
        _proConfig.Language = lang;
        StudioProStore.Save(_proConfig);
        StudioLocalization.SetLanguage(lang);
        ApplyCurrentLanguageToUi();

        SetStatus(StudioLocalization.Pick(
            "Idioma alterado para Portugu\u00EAs (PT-PT).",
            "Interface language switched to English (EN)."));
    }

    private void ApplyCurrentLanguageToUi()
    {
        StudioLocalization.ApplyToObjectTree(this);
        if (TrayIcon?.ContextMenu != null)
            StudioLocalization.ApplyToContextMenu(TrayIcon.ContextMenu);

        bool en = StudioLocalization.IsEnglish;

        if (LangToggleBtn != null)
        {
            LangToggleBtn.Content = en ? "EN" : "PT";
            LangToggleBtn.ToolTip = StudioLocalization.Pick(
                "Mudar idioma da interface para Ingl\u00EAs (EN)",
                "Switch interface language to Portuguese (PT-PT)");
        }

        if (SettingsLangPtBtn != null && SettingsLangEnBtn != null)
        {
            SettingsLangPtBtn.BorderBrush = BrushFromHex(!en ? "#9146FF" : "#2C364E");
            SettingsLangPtBtn.Background = BrushFromHex(!en ? "#24193E" : "#1A2132");
            SettingsLangEnBtn.BorderBrush = BrushFromHex(en ? "#9146FF" : "#2C364E");
            SettingsLangEnBtn.Background = BrushFromHex(en ? "#24193E" : "#1A2132");
        }

        if (CmdPaletteBtn != null)
        {
            CmdPaletteBtn.Content = en ? "\u2315 Search  Ctrl+K" : "\u2315 Pesquisar  Ctrl+K";
            CmdPaletteBtn.ToolTip = StudioLocalization.Pick(
                "Pesquisa r\u00E1pida de funcionalidades e comandos (Ctrl+K)",
                "Quick command & feature search palette (Ctrl+K)");
        }

        // Atualizar etiquetas dinamicas para ficarem coerentes no idioma ativo
        ToggleSessionBtn.Content = _isSessionRunning
            ? StudioLocalization.Pick("TERMINAR SESS\u00C3O", "END SESSION")
            : StudioLocalization.Pick("INICIAR SESS\u00C3O", "START SESSION");

        LiveStatusText.Text = _isSessionRunning
            ? StudioLocalization.Pick("EM DIRETO", "LIVE")
            : "OFFLINE";

        CompactModeBtn.Content = _proConfig.CompactModeEnabled
            ? "NORMAL"
            : StudioLocalization.Pick("COMPACTO", "COMPACT");

        if (ObsPanicBtn != null)
            ObsPanicBtn.Content = _isPanicBrbActive
                ? StudioLocalization.Pick("SAIR DE BRB", "EXIT BRB")
                : StudioLocalization.Pick("P\u00C2NICO / BRB", "PANIC / BRB");

        if (ToggleSoundsBtn != null)
            ToggleSoundsBtn.Content = _proConfig.SoundAlertsEnabled
                ? StudioLocalization.Pick("SONS: ON", "SOUNDS: ON")
                : StudioLocalization.Pick("SONS: OFF", "SOUNDS: OFF");

        if (DashObsConnectBtn != null)
            DashObsConnectBtn.Content = _obsService.IsConnected
                ? StudioLocalization.Pick("Desligar OBS", "Disconnect OBS")
                : StudioLocalization.Pick("Ligar OBS", "Connect OBS");

        if (ToggleTwitchActionsBtn != null)
            ToggleTwitchActionsBtn.Content = _twitchActionsExpanded
                ? StudioLocalization.Pick("A\u00E7\u00F5es \u25B4", "Actions \u25B4")
                : StudioLocalization.Pick("A\u00E7\u00F5es \u25BE", "Actions \u25BE");

        if (ToggleObsMixerPanelBtn != null)
            ToggleObsMixerPanelBtn.Content = _mixerPanelExpanded ? "Mixer \u25B4" : "Mixer \u25BE";

        UpdateLocalizedTrayLabels();
    }

    private void UpdateLocalizedTrayLabels()
    {
        if (TraySessionItem == null) return;

        TraySessionItem.Header = _isSessionRunning
            ? StudioLocalization.Pick("Terminar Sess\u00E3o (Gerar Relat\u00F3rio)", "End Session (Generate Report)")
            : StudioLocalization.Pick("Iniciar Sess\u00E3o", "Start Session");

        TrayMinToggleItem.Header = _config.MinimizeToTray
            ? StudioLocalization.Pick("[ON] Minimizar para a Bandeja", "[ON] Minimize to Tray")
            : StudioLocalization.Pick("[OFF] Minimizar para a Bandeja", "[OFF] Minimize to Tray");

        TrayCloseToggleItem.Header = _config.CloseToTray
            ? StudioLocalization.Pick("[ON] Fechar [X] para a Bandeja", "[ON] Close [X] to Tray")
            : StudioLocalization.Pick("[OFF] Fechar [X] para a Bandeja", "[OFF] Close [X] to Tray");

        TrayIcon.ToolTipText = _isSessionRunning
            ? StudioLocalization.Pick(
                $"AST Studio \u2014 EM DIRETO ({_currentViewers} espectadores) \u2022 Duplo clique para abrir",
                $"AST Studio \u2014 LIVE ({_currentViewers} viewers) \u2022 Double-click to open")
            : StudioLocalization.Pick(
                "AST Studio \u2014 Centro de Produ\u00E7\u00E3o (Duplo clique para abrir)",
                "AST Studio \u2014 Creator Studio Hub (Double-click to open)");
    }

    // ==================== COLAPSAR ACOES TWITCH NO PAINEL LIVE ====================

    private void ToggleTwitchActionsBtn_Click(object sender, RoutedEventArgs e)
    {
        _twitchActionsExpanded = !_twitchActionsExpanded;
        TwitchQuickActionsSection.Visibility = _twitchActionsExpanded ? Visibility.Visible : Visibility.Collapsed;
        ToggleTwitchActionsBtn.Content = _twitchActionsExpanded
            ? StudioLocalization.Pick("A\u00E7\u00F5es \u25B4", "Actions \u25B4")
            : StudioLocalization.Pick("A\u00E7\u00F5es \u25BE", "Actions \u25BE");
    }

    // ==================== FILTROS DE SECCAO: CRESCIMENTO ====================

    private void GrowthFilterBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is string tag)
            ApplyGrowthSectionFilter(tag);
    }

    private void ApplyGrowthSectionFilter(string section)
    {
        if (GrowthTopGrid == null) return;

        bool all = section == "All";
        bool showGoals = all || section == "Goals";
        bool showSponsors = all || section == "Sponsors";
        bool showSchedule = all || section == "Schedule";
        bool showTimers = all || section == "Timers";

        GrowthTopGrid.Visibility = (showGoals || showSponsors) ? Visibility.Visible : Visibility.Collapsed;
        GrowthGoalsCard.Visibility = showGoals ? Visibility.Visible : Visibility.Collapsed;
        GrowthSponsorsCard.Visibility = showSponsors ? Visibility.Visible : Visibility.Collapsed;

        GrowthColLeft.Width = showGoals ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        GrowthColGap.Width = (showGoals && showSponsors) ? new GridLength(16) : new GridLength(0);
        GrowthColRight.Width = showSponsors ? new GridLength(1.15, GridUnitType.Star) : new GridLength(0);

        GrowthScheduleCard.Visibility = showSchedule ? Visibility.Visible : Visibility.Collapsed;
        GrowthTimersCard.Visibility = showTimers ? Visibility.Visible : Visibility.Collapsed;

        HighlightFilterPill(GrowthFilterAllBtn, all);
        HighlightFilterPill(GrowthFilterGoalsBtn, section == "Goals");
        HighlightFilterPill(GrowthFilterSponsorsBtn, section == "Sponsors");
        HighlightFilterPill(GrowthFilterScheduleBtn, section == "Schedule");
        HighlightFilterPill(GrowthFilterTimersBtn, section == "Timers");
    }

    // ==================== FILTROS DE SECCAO: DEFINICOES ====================

    private void SettingsFilterBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is string tag)
            ApplySettingsSectionFilter(tag);
    }

    private void ApplySettingsSectionFilter(string section)
    {
        if (SettingsTwitchCard == null) return;

        bool all = section == "All";
        SettingsTwitchCard.Visibility = (all || section == "Twitch") ? Visibility.Visible : Visibility.Collapsed;
        SettingsObsCard.Visibility = (all || section == "OBS") ? Visibility.Visible : Visibility.Collapsed;
        SettingsChannelCard.Visibility = (all || section == "Channel") ? Visibility.Visible : Visibility.Collapsed;
        SettingsSeCard.Visibility = (all || section == "SE") ? Visibility.Visible : Visibility.Collapsed;
        SettingsSystemCard.Visibility = (all || section == "System") ? Visibility.Visible : Visibility.Collapsed;

        HighlightFilterPill(SetFilterAllBtn, all);
        HighlightFilterPill(SetFilterTwitchBtn, section == "Twitch");
        HighlightFilterPill(SetFilterObsBtn, section == "OBS");
        HighlightFilterPill(SetFilterSeBtn, section == "SE");
        HighlightFilterPill(SetFilterChannelBtn, section == "Channel");
        HighlightFilterPill(SetFilterSystemBtn, section == "System");
    }

    private void HighlightFilterPill(Button? btn, bool active)
    {
        if (btn == null) return;
        btn.Background = BrushFromHex(active ? "#24193E" : "#1A2132");
        btn.BorderBrush = BrushFromHex(active ? "#9146FF" : "#2C364E");
        btn.Foreground = BrushFromHex(active ? "#FFFFFF" : "#CBD5E1");
    }

    // ==================== PALETA DE COMANDOS (CTRL+K) ====================

    private void CmdPaletteBtn_Click(object sender, RoutedEventArgs e) => OpenCommandPalette();

    private void OpenCommandPalette()
    {
        string nav = StudioLocalization.Pick("Navega\u00E7\u00E3o", "Navigation");
        string live = StudioLocalization.Pick("Em Direto", "Live Action");
        string tool = StudioLocalization.Pick("Ferramenta", "Tool");
        string sys = StudioLocalization.Pick("Sistema", "System");

        var cmds = new List<PaletteCommandItem>
        {
            new() { Title = StudioLocalization.Pick("Ir para Painel Live", "Go to Live Control"), Subtitle = StudioLocalization.Pick("KPIs, OBS, Mixer, Eventos, Presets e Marcadores", "KPIs, OBS, Mixer, Feed, Presets & Markers"), Category = nav, Keywords = "dashboard live painel inicio home kpi", Execute = () => SwitchView("Dashboard") },
            new() { Title = StudioLocalization.Pick("Ir para \u00C1udio & M\u00E9dia", "Go to Audio & Media"), Subtitle = StudioLocalization.Pick("Agora a Tocar (Spotify/YT) e Soundboard", "Now Playing (Spotify/YT) & Soundboard"), Category = nav, Keywords = "audio media musica music spotify soundboard sons", Execute = () => SwitchView("Audio") },
            new() { Title = StudioLocalization.Pick("Ir para Organiza\u00E7\u00E3o", "Go to Stream Planner"), Subtitle = StudioLocalization.Pick("Checklist Pr\u00E9-Live, Gui\u00E3o, Notas e Ideias", "Pre-Live Checklist, Run of Show, Notes & Ideas"), Category = nav, Keywords = "organizacao planner checklist guiao notas ideias", Execute = () => SwitchView("Planner") },
            new() { Title = StudioLocalization.Pick("Ir para Crescimento: Metas & Patrocinadores", "Go to Growth: Goals & Sponsors"), Subtitle = StudioLocalization.Pick("Metas em tempo real e briefings com cron\u00F3metro", "Real-time goals & sponsor briefings with timer"), Category = nav, Keywords = "crescimento growth metas goals patrocinadores sponsors", Execute = () => { SwitchView("Growth"); ApplyGrowthSectionFilter("All"); } },
            new() { Title = StudioLocalization.Pick("Abrir Hor\u00E1rio Semanal (Gerador PNG)", "Open Weekly Schedule (PNG Generator)"), Subtitle = StudioLocalization.Pick("Criar cart\u00E3o 1280\u00D7720 para Discord e redes", "Generate 1280\u00D7720 card for Discord & socials"), Category = nav, Keywords = "horario schedule png semana banner calendario", Execute = () => { SwitchView("Growth"); ApplyGrowthSectionFilter("Schedule"); } },
            new() { Title = StudioLocalization.Pick("Abrir Timers Autom\u00E1ticos no Chat", "Open Automated Chat Timers"), Subtitle = StudioLocalization.Pick("Configurar an\u00FAncios peri\u00F3dicos no chat da Twitch", "Configure periodic Twitch chat announcements"), Category = nav, Keywords = "timers bot chat automatico anuncios", Execute = () => { SwitchView("Growth"); ApplyGrowthSectionFilter("Timers"); } },
            new() { Title = StudioLocalization.Pick("Ir para Redes Sociais (Multi-Browser)", "Go to Social Hub (Multi-Browser)"), Subtitle = StudioLocalization.Pick("Twitch, X, Instagram, TikTok, YouTube, Discord e SE", "Twitch, X, Instagram, TikTok, YouTube, Discord & SE"), Category = nav, Keywords = "redes sociais social twitter instagram tiktok youtube discord", Execute = () => SwitchView("Social") },
            new() { Title = StudioLocalization.Pick("Ir para Relat\u00F3rios & An\u00E1lise por Jogo", "Go to Reports & Game Analytics"), Subtitle = StudioLocalization.Pick("Hist\u00F3rico, gr\u00E1fico, CSV, Cap\u00EDtulos YouTube e Clips", "History, chart, CSV, YouTube Chapters & Clips"), Category = nav, Keywords = "relatorios reports analytics jogo game csv youtube capitulos", Execute = () => SwitchView("Reports") },
            new() { Title = StudioLocalization.Pick("Ir para Defini\u00E7\u00F5es", "Go to Settings"), Subtitle = StudioLocalization.Pick("Twitch OAuth, OBS, StreamElements, Backup e Idioma", "Twitch OAuth, OBS, StreamElements, Backup & Language"), Category = nav, Keywords = "definicoes settings config twitch obs streamelements backup", Execute = () => { SwitchView("Settings"); ApplySettingsSectionFilter("All"); } },

            new() { Title = StudioLocalization.Pick("Abrir Overlays Locais OBS", "Open Local OBS Overlays"), Subtitle = StudioLocalization.Pick("URLs Browser Source (Metas, Eventos, Patrocinador, Alertas, M\u00FAsica)", "Browser Source URLs (Goals, Events, Sponsor, Alerts, Music)"), Category = tool, Keywords = "overlays obs browser source alertas", Execute = () => OpenOverlaysWindowBtn_Click(this, new RoutedEventArgs()) },
            new() { Title = StudioLocalization.Pick("Abrir AST Remote (Telem\u00F3vel QR Code)", "Open AST Remote (Mobile QR Code)"), Subtitle = StudioLocalization.Pick("Stream Deck sem fios na rede Wi-Fi", "Wireless Stream Deck on local Wi-Fi"), Category = tool, Keywords = "remote telemovel mobile qr code stream deck", Execute = () => OpenRemoteWindowBtn_Click(this, new RoutedEventArgs()) },
            new() { Title = StudioLocalization.Pick("Abrir Going Live Blaster", "Open Going Live Blaster"), Subtitle = StudioLocalization.Pick("Notificar Discord e preparar banners das redes", "Notify Discord & prepare social banners"), Category = tool, Keywords = "going live blaster anuncio banner discord", Execute = () => OpenGoingLiveBlaster_Click(this, new RoutedEventArgs()) },
            new() { Title = StudioLocalization.Pick("Abrir Sondagens & Previs\u00F5es Twitch", "Open Twitch Polls & Predictions"), Subtitle = StudioLocalization.Pick("Criar e encerrar polls e predictions em direto", "Create and resolve live polls & predictions"), Category = tool, Keywords = "sondagens polls previsoes predictions votacao", Execute = () => OpenPollsPredictionsBtn_Click(this, new RoutedEventArgs()) },

            new() { Title = StudioLocalization.Pick("Ativar / Sair de P\u00E2nico / BRB (Ctrl+Shift+P)", "Toggle Panic / BRB Macro (Ctrl+Shift+P)"), Subtitle = StudioLocalization.Pick("Muda cena OBS, silencia microfone e protege chat", "Switches OBS scene, mutes mic & protects chat"), Category = live, Keywords = "panico panic brb pausa emergencia mute", Execute = () => PanicBrbBtn_Click(this, new RoutedEventArgs()) },
            new() { Title = StudioLocalization.Pick("Criar Clip na Twitch (Ctrl+Shift+C)", "Create Twitch Clip (Ctrl+Shift+C)"), Subtitle = StudioLocalization.Pick("Gera clip dos \u00FAltimos 30s e guarda na galeria", "Creates a clip and logs it to session gallery"), Category = live, Keywords = "clip criar twitch", Execute = () => CreateClipBtn_Click(this, new RoutedEventArgs()) },
            new() { Title = StudioLocalization.Pick("Guardar Replay Buffer OBS (Ctrl+Shift+R)", "Save OBS Replay Buffer (Ctrl+Shift+R)"), Subtitle = StudioLocalization.Pick("Grava os \u00FAltimos segundos no OBS Studio", "Saves instant replay in OBS Studio"), Category = live, Keywords = "replay buffer obs gravar", Execute = () => ObsSaveReplayBtn_Click(this, new RoutedEventArgs()) },
            new() { Title = StudioLocalization.Pick("Registar Doa\u00E7\u00E3o Manual", "Log Manual Donation"), Subtitle = StudioLocalization.Pick("Adicionar doa\u00E7\u00E3o MBWay/PayPal \u00E0 sess\u00E3o e metas", "Add manual donation to session & goals"), Category = live, Keywords = "doacao donation mbway paypal dinheiro", Execute = () => AddManualDonationBtn_Click(this, new RoutedEventArgs()) },
            new() { Title = StudioLocalization.Pick("Parar Todos os Sons do Soundboard", "Stop All Soundboard Sounds"), Subtitle = StudioLocalization.Pick("Interrompe efeitos sonoros ativos imediatamente", "Immediately stops active sound effects"), Category = live, Keywords = "parar stop som soundboard silencio", Execute = () => SoundboardStopAllBtn_Click(this, new RoutedEventArgs()) },

            new() { Title = StudioLocalization.Pick("Alternar Idioma: Portugu\u00EAs (PT-PT) \u2194 English (EN)", "Switch Language: English (EN) \u2194 Portugu\u00EAs (PT-PT)"), Subtitle = StudioLocalization.Pick("Muda imediatamente toda a interface", "Instantly switches the entire UI"), Category = sys, Keywords = "idioma language portugues english pt en traduzir", Execute = () => LangToggleBtn_Click(this, new RoutedEventArgs()) },
            new() { Title = StudioLocalization.Pick("Alternar Modo Compacto / Normal", "Toggle Compact / Normal Mode"), Subtitle = StudioLocalization.Pick("Layout vertical otimizado para 2.\u00BA ecr\u00E3", "Vertical layout optimized for 2nd monitor"), Category = sys, Keywords = "compacto compact vertical ecra monitor", Execute = () => CompactModeBtn_Click(this, new RoutedEventArgs()) },
            new() { Title = StudioLocalization.Pick("Exportar Backup (.zip)", "Export Backup (.zip)"), Subtitle = StudioLocalization.Pick("Guardar defini\u00E7\u00F5es, presets, metas, hor\u00E1rio e relat\u00F3rios", "Save settings, presets, goals, schedule & reports"), Category = sys, Keywords = "backup zip copia seguranca exportar", Execute = () => ExportBackupBtn_Click(this, new RoutedEventArgs()) },
            new() { Title = StudioLocalization.Pick("Exportar Relat\u00F3rios CSV (Excel)", "Export Reports CSV (Excel)"), Subtitle = StudioLocalization.Pick("Folha de c\u00E1lculo com todas as streams", "Spreadsheet of all recorded streams"), Category = sys, Keywords = "csv excel exportar relatorios", Execute = () => ExportReportsCsvBtn_Click(this, new RoutedEventArgs()) }
        };

        var palette = new CommandPaletteWindow(cmds) { Owner = this };
        palette.ShowDialog();
    }
}
