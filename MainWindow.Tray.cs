using System;
using System.Windows;
using ASTStudio.Models;

namespace ASTStudio;

public partial class MainWindow
{
    private WindowState _lastVisibleState = WindowState.Normal;
    private bool _isExplicitExit;

    private void InitializeTray()
    {
        try
        {
            TrayIcon.ForceCreate(enablesEfficiencyMode: false);
        }
        catch
        {
        }

        if (TrayIcon.ContextMenu != null)
            TrayIcon.ContextMenu.Opened += (_, _) => UpdateTrayMenuText();

        UpdateTrayMenuText();
    }

    private void HideToTray()
    {
        if (WindowState != WindowState.Minimized)
            _lastVisibleState = WindowState;

        Hide();
        UpdateTrayMenuText();
    }

    private void RestoreFromTray()
    {
        Show();
        WindowState = _lastVisibleState == WindowState.Minimized ? WindowState.Normal : _lastVisibleState;
        Activate();
        Focus();
    }

    private void UpdateTrayMenuText()
    {
        UpdateLocalizedTrayLabels();
    }

    private void HideToTrayBtn_Click(object sender, RoutedEventArgs e) => HideToTray();

    private void TrayIcon_DoubleClick(object sender, RoutedEventArgs e) => RestoreFromTray();

    private void TrayShow_Click(object sender, RoutedEventArgs e) => RestoreFromTray();

    private void TrayToggleSession_Click(object sender, RoutedEventArgs e)
    {
        bool wasRunning = _isSessionRunning;
        ToggleSessionBtn_Click(sender, e);
        if (wasRunning)
            RestoreFromTray();
    }

    private void TrayGoingLive_Click(object sender, RoutedEventArgs e)
    {
        RestoreFromTray();
        OpenGoingLiveBlaster_Click(sender, e);
    }

    private void TrayManualDonation_Click(object sender, RoutedEventArgs e)
    {
        RestoreFromTray();
        AddManualDonationBtn_Click(sender, e);
    }

    private void TrayMinToggle_Click(object sender, RoutedEventArgs e)
    {
        _config.MinimizeToTray = !_config.MinimizeToTray;
        StudioStore.Save(_config);
        UpdateTrayMenuText();
    }

    private void TrayCloseToggle_Click(object sender, RoutedEventArgs e)
    {
        _config.CloseToTray = !_config.CloseToTray;
        StudioStore.Save(_config);
        UpdateTrayMenuText();
    }

    private void TrayExit_Click(object sender, RoutedEventArgs e)
    {
        _isExplicitExit = true;
        Close();
    }
}
