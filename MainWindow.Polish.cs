using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using ASTStudio.Models;

namespace ASTStudio;

public partial class MainWindow
{
    private double _normalWidthBackup = 1460;
    private string _latestUpdateUrl = string.Empty;

    private async Task InitializePolishAndSystemAsync()
    {
        if (string.IsNullOrWhiteSpace(_proConfig.GitHubRepoSlug))
        {
            _proConfig.GitHubRepoSlug = "ChainsPT/ASTStudio";
            StudioProStore.Save(_proConfig);
        }

        LoadPolishSettingsIntoUi();

        if (_proConfig.CompactModeEnabled)
            ApplyCompactMode(true, resizeWindow: true);

        bool startMinimizedArg = Environment.GetCommandLineArgs()
            .Any(a => string.Equals(a, "--minimized", StringComparison.OrdinalIgnoreCase));
        if (startMinimizedArg)
            HideToTray();

        if (!string.IsNullOrWhiteSpace(_proConfig.GitHubRepoSlug))
            _ = CheckForUpdatesSilentlyAsync();
    }

    private void LoadPolishSettingsIntoUi()
    {
        CfgStartWithWindowsCheck.IsChecked = StudioSystemTools.IsStartWithWindowsEnabled();
        CfgObsHealthAlertsCheck.IsChecked = _proConfig.ObsHealthAlertsEnabled;
        CfgObsCpuLimitBox.Text = _proConfig.ObsCpuAlertThreshold.ToString("0", CultureInfo.InvariantCulture);
        CfgGitHubRepoBox.Text = _proConfig.GitHubRepoSlug;
        CfgUpdateStatusText.Text = $"Versao instalada: v{StudioSystemTools.GetCurrentAppVersion()}";
    }

    private void SavePolishSettings()
    {
        _proConfig.ObsHealthAlertsEnabled = CfgObsHealthAlertsCheck.IsChecked == true;
        if (double.TryParse(CfgObsCpuLimitBox.Text.Trim().Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out double cpu))
            _proConfig.ObsCpuAlertThreshold = Math.Clamp(cpu, 40, 99);

        _proConfig.GitHubRepoSlug = CfgGitHubRepoBox.Text.Trim();
        _proConfig.StartWithWindows = CfgStartWithWindowsCheck.IsChecked == true;
        StudioProStore.Save(_proConfig);

        var (ok, msg) = StudioSystemTools.SetStartWithWindows(_proConfig.StartWithWindows);
        if (!ok) SetStatus(msg, isWarning: true);
    }

    // ==================== MODO COMPACTO (MONITOR VERTICAL) ====================

    private void CompactModeBtn_Click(object sender, RoutedEventArgs e)
    {
        bool next = !_proConfig.CompactModeEnabled;
        _proConfig.CompactModeEnabled = next;
        StudioProStore.Save(_proConfig);
        ApplyCompactMode(next, resizeWindow: true);
    }

    private void ApplyCompactMode(bool compact, bool resizeWindow)
    {
        if (compact)
        {
            if (WindowState == WindowState.Maximized)
                WindowState = WindowState.Normal;

            if (Width >= 900) _normalWidthBackup = Width;

            MinWidth = 480;
            SidebarCol.Width = new GridLength(0);
            SidebarSepCol.Width = new GridLength(0);
            CompactNavBar.Visibility = Visibility.Visible;
            TitleBadgeBorder.Visibility = Visibility.Collapsed;

            DashKpiGrid.Columns = 2;
            DashLeftCol.Width = new GridLength(1, GridUnitType.Star);
            DashMidCol.Width = new GridLength(0);
            DashRightCol.Width = new GridLength(0);
            Grid.SetColumn(DashRightPanel, 0);
            Grid.SetRow(DashRightPanel, 1);
            DashRightPanel.Margin = new Thickness(0, 14, 0, 0);

            if (resizeWindow) Width = 540;

            CompactModeBtn.Content = "NORMAL";
            CompactModeBtn.BorderBrush = BrushFromHex("#9146FF");
            SetStatus("Modo Compacto ativo (otimizado para monitor vertical / 2.o ecra).");
        }
        else
        {
            SidebarCol.Width = new GridLength(205);
            SidebarSepCol.Width = new GridLength(1);
            CompactNavBar.Visibility = Visibility.Collapsed;
            TitleBadgeBorder.Visibility = Visibility.Visible;

            DashKpiGrid.Columns = 4;
            DashLeftCol.Width = new GridLength(1.25, GridUnitType.Star);
            DashMidCol.Width = new GridLength(14);
            DashRightCol.Width = new GridLength(1, GridUnitType.Star);
            Grid.SetColumn(DashRightPanel, 2);
            Grid.SetRow(DashRightPanel, 0);
            DashRightPanel.Margin = new Thickness(0);

            MinWidth = 1100;
            if (resizeWindow) Width = Math.Max(1180, _normalWidthBackup);

            CompactModeBtn.Content = "COMPACTO";
            CompactModeBtn.BorderBrush = BrushFromHex("#2C364E");
            SetStatus("Modo Normal restaurado.");
        }
    }

    // ==================== EXPORTACAO CSV ====================

    private void ExportReportsCsvBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_config.Reports.Count == 0)
        {
            SetStatus("Ainda nao ha sessoes nos Relatorios para exportar.", isWarning: true);
            return;
        }

        var dlg = new SaveFileDialog
        {
            Title = "Exportar Historico de Streams (CSV)",
            Filter = "Ficheiro CSV (*.csv)|*.csv",
            FileName = $"ASTStudio_Relatorios_{DateTime.Now:yyyyMMdd}.csv"
        };

        if (dlg.ShowDialog(this) == true)
        {
            try
            {
                StudioSystemTools.ExportReportsCsv(_config.Reports, dlg.FileName);
                SetStatus($"Historico exportado para CSV ({_config.Reports.Count} sessoes).");
            }
            catch (Exception ex)
            {
                SetStatus($"Erro ao exportar CSV: {ex.Message}", isWarning: true);
            }
        }
    }

    private void OpenReportsFolderBtn_Click(object sender, RoutedEventArgs e)
        => OpenExternalUrl(StudioStore.ReportsFolder);

    // ==================== BACKUP & RESTAURO ====================

    private void ExportBackupBtn_Click(object sender, RoutedEventArgs e)
    {
        SaveStreamFields();
        SavePolishSettings();

        var dlg = new SaveFileDialog
        {
            Title = "Criar Backup do AST Studio",
            Filter = "Arquivo ZIP (*.zip)|*.zip",
            FileName = $"ASTStudio_Backup_{DateTime.Now:yyyyMMdd_HHmm}.zip"
        };

        if (dlg.ShowDialog(this) == true)
        {
            var (ok, msg) = StudioSystemTools.CreateBackupZip(dlg.FileName);
            SetStatus(msg, isWarning: !ok);
        }
    }

    private void RestoreBackupBtn_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Restaurar Backup do AST Studio",
            Filter = "Arquivo ZIP (*.zip)|*.zip"
        };

        if (dlg.ShowDialog(this) != true) return;

        var confirm = MessageBox.Show(
            "Restaurar este backup vai substituir as definicoes, checklist, presets, metas, horario e historico de relatorios atuais.\n\nOs teus logins das redes sociais (WebView2) NAO serao apagados.\n\nQueres continuar?",
            "AST Studio — Restaurar Backup",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return;

        var (ok, msg) = StudioSystemTools.RestoreBackupZip(dlg.FileName);
        if (!ok)
        {
            SetStatus(msg, isWarning: true);
            return;
        }

        _loadingUi = true;
        _config = StudioStore.Load();
        _proConfig = StudioProStore.Load();
        LoadConfigIntoUi();
        LoadPolishSettingsIntoUi();
        RenderChecklist();
        RenderSegments();
        RenderIdeas();
        RenderReports();
        RenderPresets();
        RenderGoals();
        RenderSponsors();
        RenderScheduleEditor();
        UpdateProTogglesUi();
        _loadingUi = false;

        SetStatus(msg);
    }

    // ==================== ARRANQUE & ATUALIZACOES GITHUB ====================

    private void StartWithWindowsCheck_Click(object sender, RoutedEventArgs e)
    {
        bool enable = CfgStartWithWindowsCheck.IsChecked == true;
        var (ok, msg) = StudioSystemTools.SetStartWithWindows(enable);
        if (!ok) CfgStartWithWindowsCheck.IsChecked = !enable;
        _proConfig.StartWithWindows = CfgStartWithWindowsCheck.IsChecked == true;
        StudioProStore.Save(_proConfig);
        SetStatus(msg, isWarning: !ok);
    }

    private async Task CheckForUpdatesSilentlyAsync()
    {
        var res = await StudioSystemTools.CheckGitHubUpdateAsync(_proConfig.GitHubRepoSlug);
        if (res.Ok && res.HasUpdate)
        {
            _latestUpdateUrl = res.ReleaseUrl;
            CfgUpdateStatusText.Text = res.Message;
            CfgUpdateStatusText.Foreground = BrushFromHex("#10B981");
            OpenUpdateReleaseBtn.Visibility = Visibility.Visible;
            SetStatus(res.Message);
        }
    }

    private async void CheckUpdatesBtn_Click(object sender, RoutedEventArgs e)
    {
        _proConfig.GitHubRepoSlug = CfgGitHubRepoBox.Text.Trim();
        StudioProStore.Save(_proConfig);

        CheckUpdatesBtn.IsEnabled = false;
        CfgUpdateStatusText.Text = "A verificar releases no GitHub...";
        CfgUpdateStatusText.Foreground = BrushFromHex("#A970FF");

        var res = await StudioSystemTools.CheckGitHubUpdateAsync(_proConfig.GitHubRepoSlug);
        CheckUpdatesBtn.IsEnabled = true;

        _latestUpdateUrl = res.ReleaseUrl;
        CfgUpdateStatusText.Text = res.Message;
        CfgUpdateStatusText.Foreground = BrushFromHex(!res.Ok ? "#F87171" : (res.HasUpdate ? "#10B981" : "#94A3B8"));
        OpenUpdateReleaseBtn.Visibility = res.HasUpdate ? Visibility.Visible : Visibility.Collapsed;
        SetStatus(res.Message, isWarning: !res.Ok);
    }

    private void OpenUpdateReleaseBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(_latestUpdateUrl))
            OpenExternalUrl(_latestUpdateUrl);
    }
}
