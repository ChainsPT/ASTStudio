using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ASTStudio.Models;

namespace ASTStudio.Controls;

public partial class OverlaysWindow : Window
{
    private sealed record OverlaySpec(string Name, string Description, string Route, string SizeHint, bool SupportsPreview);

    private static readonly List<OverlaySpec> Specs = new()
    {
        new("Barra de Meta Animada (Meta #1)", "Sincroniza em tempo real com a primeira meta criada na aba Crescimento (podes mudar ?index=1 para a 2.a meta).", "/overlay/goal", "600 × 90 px", false),
        new("Faixa de Ultimos Eventos", "Mostra Ultimo Follow, Ultima Sub/Gift, Ultima Doacao e Ultimo Raid/Bits num lower-third elegante.", "/overlay/events", "920 × 70 px", false),
        new("Cartao de Patrocinador + Cronometro", "Transparente em repouso; desliza para o ecra automaticamente quando inicias um briefing na aba Crescimento.", "/overlay/sponsor", "540 × 175 px", true),
        new("Alertas Pop-up em Direto", "Anima alertas no ecra para novas Subs, Gifts, Doacoes, Bits e Raids (usa 'Testar Alerta no OBS' no topo).", "/overlay/alerts", "620 × 180 px", true),
        new("Widget Agora a Tocar (Musica)", "Mostra a musica atual com animacao lateral (alimentado automaticamente pelo Pack 5.4).", "/overlay/nowplaying", "460 × 95 px", true)
    };

    private readonly AstLocalServer _server;
    private readonly StudioProConfig _proCfg;
    private readonly Action _triggerTestAlert;
    private readonly Action<string, bool> _statusCallback;
    private string _theme = "dark";

    public OverlaysWindow(
        AstLocalServer server,
        StudioProConfig proCfg,
        Action triggerTestAlert,
        Action<string, bool> statusCallback)
    {
        InitializeComponent();
        _server = server;
        _proCfg = proCfg;
        _triggerTestAlert = triggerTestAlert;
        _statusCallback = statusCallback;

        UpdateServerBanner();
        UpdateThemeButtons();
        RenderCards();
    }

    private void UpdateServerBanner()
    {
        StartServerBtn.Visibility = _server.IsRunning ? Visibility.Collapsed : Visibility.Visible;
        if (!_server.IsRunning)
        {
            OverlayHintText.Text = "AVISO: O servidor local esta desligado. Clica em 'Ligar Servidor' acima para os Overlays funcionarem no OBS.";
            OverlayHintText.Foreground = new SolidColorBrush(Color.FromRgb(245, 158, 11));
        }
        else
        {
            OverlayHintText.Text = $"Servidor local ativo em http://127.0.0.1:{_server.Port} — cola os URLs como Fonte de Navegador no OBS Studio.";
            OverlayHintText.Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184));
        }
    }

    private void UpdateThemeButtons()
    {
        var active = new SolidColorBrush(Color.FromRgb(145, 70, 255));
        var idle = new SolidColorBrush(Color.FromRgb(44, 54, 78));
        ThemeDarkBtn.BorderBrush = _theme == "dark" ? active : idle;
        ThemeGlassBtn.BorderBrush = _theme == "glass" ? active : idle;
        ThemeMinimalBtn.BorderBrush = _theme == "minimal" ? active : idle;
    }

    private string BuildUrl(string route, bool preview)
    {
        string baseUrl = $"http://127.0.0.1:{_server.Port}{route}?theme={_theme}";
        if (route == "/overlay/goal") baseUrl += "&index=0";
        if (preview) baseUrl += "&preview=1";
        return baseUrl;
    }

    private void RenderCards()
    {
        OverlaysListPanel.Children.Clear();

        foreach (var spec in Specs)
        {
            string url = BuildUrl(spec.Route, preview: false);

            var card = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(20, 25, 37)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(35, 43, 62)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14, 11, 14, 11),
                Margin = new Thickness(0, 0, 0, 10)
            };

            var stack = new StackPanel();
            var top = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };

            var sizePill = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(26, 33, 50)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(44, 54, 78)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(7, 2, 7, 2),
                Child = new TextBlock { Text = $"OBS: {spec.SizeHint}", FontFamily = new FontFamily("Consolas"), FontSize = 10.5, Foreground = new SolidColorBrush(Color.FromRgb(169, 112, 255)) }
            };
            DockPanel.SetDock(sizePill, Dock.Right);
            top.Children.Add(sizePill);

            top.Children.Add(new TextBlock { Text = spec.Name, FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(241, 245, 249)), VerticalAlignment = VerticalAlignment.Center });
            stack.Children.Add(top);

            stack.Children.Add(new TextBlock { Text = spec.Description, FontSize = 11.5, Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });

            var urlDock = new DockPanel();
            var btns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0) };
            DockPanel.SetDock(btns, Dock.Right);

            var copyBtn = new Button { Content = "Copiar URL", Style = (Style)FindResource("StudioPrimaryButtonStyle"), Padding = new Thickness(10, 5, 10, 5), FontSize = 11, Margin = new Thickness(0, 0, 5, 0) };
            copyBtn.Click += (_, _) => { Clipboard.SetText(url); _statusCallback($"URL copiado ({spec.Name})!", false); };
            btns.Children.Add(copyBtn);

            if (spec.SupportsPreview)
            {
                string previewUrl = BuildUrl(spec.Route, preview: true);
                var prevBtn = new Button { Content = "Preview", Style = (Style)FindResource("StudioSecondaryButtonStyle"), Padding = new Thickness(9, 5, 9, 5), FontSize = 11, Margin = new Thickness(0, 0, 5, 0), ToolTip = "Abre com dados de demonstracao para veres o visual e posicionares no OBS" };
                prevBtn.Click += (_, _) => OpenUrl(previewUrl);
                btns.Children.Add(prevBtn);
            }
            else
            {
                var openBtn = new Button { Content = "Abrir", Style = (Style)FindResource("StudioSecondaryButtonStyle"), Padding = new Thickness(9, 5, 9, 5), FontSize = 11 };
                openBtn.Click += (_, _) => OpenUrl(url);
                btns.Children.Add(openBtn);
            }

            urlDock.Children.Add(btns);
            urlDock.Children.Add(new TextBox
            {
                Text = url,
                IsReadOnly = true,
                Style = (Style)FindResource("StudioTextBoxStyle"),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11
            });

            stack.Children.Add(urlDock);
            card.Child = stack;
            OverlaysListPanel.Children.Add(card);
        }
    }

    private void ThemeBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is string t)
        {
            _theme = t;
            UpdateThemeButtons();
            RenderCards();
        }
    }

    private void TestAlertBtn_Click(object sender, RoutedEventArgs e)
    {
        _triggerTestAlert();
        _statusCallback("Alerta de teste disparado para o Overlay OBS (/overlay/alerts)!", false);
    }

    private void StartServerBtn_Click(object sender, RoutedEventArgs e)
    {
        var (ok, msg) = _server.Start(_proCfg.RemotePort, _proCfg.RemotePin);
        _proCfg.RemoteEnabled = ok;
        StudioProStore.Save(_proCfg);
        _statusCallback(msg, !ok);
        UpdateServerBanner();
    }

    private static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }

    private void CloseBtn_Click(object sender, RoutedEventArgs e) => Close();
}
