using System.Threading.Tasks;
using System.Windows;

namespace ASTStudio;

public partial class MainWindow
{
    private void OpenGoingLiveBlaster_Click(object sender, RoutedEventArgs e)
    {
        SaveStreamFields();
        var win = new Controls.GoingLiveWindow(_config, OpenSocialWithUrlAsync, (msg, warn) => SetStatus(msg, warn))
        {
            Owner = this
        };
        win.ShowDialog();
    }

    public async Task OpenSocialWithUrlAsync(string key, string? customUrl = null)
    {
        _activeSocialKey = key;
        _activeNav = "Social";

        ViewDashboard.Visibility = Visibility.Collapsed;
        ViewPlanner.Visibility = Visibility.Collapsed;
        ViewSocial.Visibility = Visibility.Visible;
        ViewGrowth.Visibility = Visibility.Collapsed;
        ViewAudio.Visibility = Visibility.Collapsed;
        ViewReports.Visibility = Visibility.Collapsed;
        ViewSettings.Visibility = Visibility.Collapsed;

        HighlightNavButton(NavDashboardBtn, false);
        HighlightNavButton(NavPlannerBtn, false);
        HighlightNavButton(NavSocialBtn, true);
        HighlightNavButton(NavGrowthBtn, false);
        HighlightNavButton(NavAudioBtn, false);
        HighlightNavButton(NavReportsBtn, false);
        HighlightNavButton(NavSettingsBtn, false);

        await ActivateSocialTabAsync(key);

        if (!string.IsNullOrWhiteSpace(customUrl) &&
            _socialViews.TryGetValue(key, out var view) &&
            view.CoreWebView2 != null)
        {
            view.CoreWebView2.Navigate(customUrl);
        }
    }
}

