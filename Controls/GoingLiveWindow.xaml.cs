using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ASTStudio.Models;

namespace ASTStudio.Controls;

public partial class GoingLiveWindow : Window
{
    private readonly StudioConfig _studio;
    private readonly BlasterConfig _blaster;
    private readonly Func<string, string?, Task> _openSocialCallback;
    private readonly Action<string, bool> _statusCallback;
    private string? _lastPostBanner;

    public GoingLiveWindow(
        StudioConfig studio,
        Func<string, string?, Task> openSocialCallback,
        Action<string, bool> statusCallback)
    {
        InitializeComponent();
        _studio = studio;
        _blaster = GoingLiveBlaster.LoadConfig();
        _openSocialCallback = openSocialCallback;
        _statusCallback = statusCallback;

        MessageBoxText.Text = StudioServices.BuildGoingLiveMessage(_studio);

        ChkDiscord.IsChecked = _blaster.SendDiscord;
        ChkDiscordBanner.IsChecked = _blaster.AttachBannerToDiscord;
        ChkBluesky.IsChecked = _blaster.SendBluesky;
        ChkTelegram.IsChecked = _blaster.SendTelegram;
        ChkX.IsChecked = _blaster.OpenX;
        ChkThreads.IsChecked = _blaster.OpenThreads;
        ChkInstagram.IsChecked = _blaster.PrepInstagram;
        ChkTikTok.IsChecked = _blaster.PrepTikTok;
        ChkYouTube.IsChecked = _blaster.PrepYouTube;

        DiscordPingBox.Text = _blaster.DiscordPing;
        ExtraWebhooksBox.Text = _blaster.ExtraDiscordWebhooks;
        BskyHandleBox.Text = _blaster.BlueskyHandle;
        BskyPassBox.Password = _blaster.BlueskyAppPassword;
        TgTokenBox.Password = _blaster.TelegramBotToken;
        TgChatBox.Text = _blaster.TelegramChatId;
    }

    private void SaveUiToBlasterConfig()
    {
        _blaster.SendDiscord = ChkDiscord.IsChecked == true;
        _blaster.AttachBannerToDiscord = ChkDiscordBanner.IsChecked == true;
        _blaster.SendBluesky = ChkBluesky.IsChecked == true;
        _blaster.SendTelegram = ChkTelegram.IsChecked == true;
        _blaster.OpenX = ChkX.IsChecked == true;
        _blaster.OpenThreads = ChkThreads.IsChecked == true;
        _blaster.PrepInstagram = ChkInstagram.IsChecked == true;
        _blaster.PrepTikTok = ChkTikTok.IsChecked == true;
        _blaster.PrepYouTube = ChkYouTube.IsChecked == true;

        _blaster.DiscordPing = DiscordPingBox.Text.Trim();
        _blaster.ExtraDiscordWebhooks = ExtraWebhooksBox.Text.Trim();
        _blaster.BlueskyHandle = BskyHandleBox.Text.Trim();
        _blaster.BlueskyAppPassword = BskyPassBox.Password.Trim();
        _blaster.TelegramBotToken = TgTokenBox.Password.Trim();
        _blaster.TelegramChatId = TgChatBox.Text.Trim();

        GoingLiveBlaster.SaveConfig(_blaster);
    }

    private async void LaunchBtn_Click(object sender, RoutedEventArgs e)
    {
        SaveUiToBlasterConfig();
        var msg = MessageBoxText.Text.Trim();
        if (string.IsNullOrEmpty(msg)) return;

        LaunchBtn.IsEnabled = false;
        LaunchBtn.Content = "A DISPARAR...";
        ResultsPanel.Children.Clear();
        ResultsBorder.Visibility = Visibility.Visible;

        var results = new List<BlasterResult>();
        string link = StudioServices.BuildTwitchLink(_studio.TwitchChannel);

        // 1. Gerar Banners PNG + Copiar texto
        string? postBanner = null;
        try
        {
            var generated = GoingLiveBlaster.GenerateLiveBanners(_studio);
            postBanner = generated.PostBannerPath;
            _lastPostBanner = postBanner;
            Clipboard.SetText(msg);
            results.Add(new BlasterResult("Banners PNG", true, "Story (9:16) e Post (16:9) gerados + texto copiado."));
        }
        catch (Exception ex)
        {
            results.Add(new BlasterResult("Banners PNG", false, ex.Message));
        }

        // 2. Envios 100% Automaticos em paralelo
        var tasks = new List<Task<BlasterResult>>();
        if (_blaster.SendDiscord) tasks.Add(GoingLiveBlaster.SendDiscordAsync(_studio, _blaster, msg, postBanner));
        if (_blaster.SendBluesky) tasks.Add(GoingLiveBlaster.SendBlueskyAsync(_blaster, msg, link));
        if (_blaster.SendTelegram) tasks.Add(GoingLiveBlaster.SendTelegramAsync(_blaster, msg));

        if (tasks.Count > 0)
            results.AddRange(await Task.WhenAll(tasks));

        // 3. Compositores 1-Clique & Kit Visual
        if (_blaster.OpenX)
        {
            var intentUrl = $"https://x.com/intent/tweet?text={Uri.EscapeDataString(msg)}";
            await _openSocialCallback("x", intentUrl);
            results.Add(new BlasterResult("X / Twitter", true, "Compositor aberto no AST Studio ja preenchido."));
        }

        if (_blaster.OpenThreads)
        {
            OpenExternal($"https://www.threads.net/intent/post?text={Uri.EscapeDataString(msg)}");
            results.Add(new BlasterResult("Threads", true, "Compositor aberto no navegador ja preenchido."));
        }

        if (_blaster.PrepInstagram)
        {
            if (!_blaster.OpenX) await _openSocialCallback("instagram", null);
            results.Add(new BlasterResult("Instagram", true, "Banner Story 9:16 pronto em Pasta Banners."));
        }

        if (_blaster.PrepTikTok)
        {
            if (!_blaster.OpenX && !_blaster.PrepInstagram) await _openSocialCallback("tiktok", null);
            results.Add(new BlasterResult("TikTok", true, "Banner Story 9:16 pronto + texto na area de transferencia."));
        }

        if (_blaster.PrepYouTube)
        {
            if (!_blaster.OpenX && !_blaster.PrepInstagram && !_blaster.PrepTikTok) await _openSocialCallback("youtube", null);
            results.Add(new BlasterResult("YouTube", true, "Banner Post 16:9 pronto (clica em Copiar Banner 16:9)."));
        }

        foreach (var r in results)
        {
            ResultsPanel.Children.Add(new TextBlock
            {
                Text = $"{(r.Success ? "[OK]" : "[AVISO]")} {r.Platform}: {r.Detail}",
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11,
                Foreground = new SolidColorBrush(r.Success ? Color.FromRgb(16, 185, 129) : Color.FromRgb(245, 158, 11)),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 2)
            });
        }

        _statusCallback("Going Live Blaster concluido!", false);
        LaunchBtn.Content = "DISPARAR PARA TODAS";
        LaunchBtn.IsEnabled = true;
    }

    private void ResetMsgBtn_Click(object sender, RoutedEventArgs e)
        => MessageBoxText.Text = StudioServices.BuildGoingLiveMessage(_studio);

    private void CopyTextBtn_Click(object sender, RoutedEventArgs e)
    {
        Clipboard.SetText(MessageBoxText.Text.Trim());
        _statusCallback("Texto Going Live copiado!", false);
    }

    private void CopyPostBannerBtn_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_lastPostBanner) || !File.Exists(_lastPostBanner))
            _lastPostBanner = GoingLiveBlaster.GenerateLiveBanners(_studio).PostBannerPath;

        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.UriSource = new Uri(_lastPostBanner, UriKind.Absolute);
        bmp.EndInit();
        bmp.Freeze();
        Clipboard.SetImage(bmp);
        _statusCallback("Banner PNG (1280x720) copiado! Faz Ctrl+V no X, Discord ou YouTube.", false);
    }

    private void OpenBannersBtn_Click(object sender, RoutedEventArgs e)
    {
        GoingLiveBlaster.GenerateLiveBanners(_studio);
        OpenExternal(GoingLiveBlaster.BannersFolder);
    }

    private static void OpenExternal(string target)
    {
        try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); } catch { }
    }

    private void CloseBtn_Click(object sender, RoutedEventArgs e)
    {
        SaveUiToBlasterConfig();
        Close();
    }
}
