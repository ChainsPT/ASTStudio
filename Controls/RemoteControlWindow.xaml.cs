using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using QRCoder;
using ASTStudio.Models;

namespace ASTStudio.Controls;

public partial class RemoteControlWindow : Window
{
    private readonly AstLocalServer _server;
    private readonly StudioProConfig _proCfg;
    private readonly Action<string, bool> _statusCallback;
    private bool _loading;

    public RemoteControlWindow(AstLocalServer server, StudioProConfig proCfg, Action<string, bool> statusCallback)
    {
        InitializeComponent();
        _server = server;
        _proCfg = proCfg;
        _statusCallback = statusCallback;

        _loading = true;
        foreach (var ip in AstLocalServer.GetLocalLanAddresses())
            IpComboBox.Items.Add(ip);
        if (IpComboBox.Items.Count > 0) IpComboBox.SelectedIndex = 0;

        PortBox.Text = _proCfg.RemotePort.ToString();
        PinBox.Text = _server.Pin;
        _loading = false;

        RefreshVisuals();
    }

    private string BuildCurrentUrl(bool loopback = false)
    {
        string host = loopback ? "127.0.0.1" : (IpComboBox.SelectedItem?.ToString() ?? "127.0.0.1");
        return $"http://{host}:{_server.Port}/remote?pin={_server.Pin}";
    }

    private void RefreshVisuals()
    {
        bool on = _server.IsRunning;
        ServerStateText.Text = on ? $"ATIVO (PORTA {_server.Port})" : "DESLIGADO";
        ServerStateText.Foreground = new SolidColorBrush(on ? Color.FromRgb(16, 185, 129) : Color.FromRgb(248, 113, 113));
        ServerDot.Fill = ServerStateText.Foreground;
        ToggleServerBtn.Content = on ? "Desligar" : "Ligar";

        PinBox.Text = _server.Pin;
        string url = BuildCurrentUrl();
        FullUrlBox.Text = url;

        try
        {
            using var gen = new QRCodeGenerator();
            using var data = gen.CreateQrCode(url, QRCodeGenerator.ECCLevel.Q);
            using var qr = new PngByteQRCode(data);
            byte[] bytes = qr.GetGraphic(8);

            var bmp = new BitmapImage();
            using var ms = new MemoryStream(bytes);
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.StreamSource = ms;
            bmp.EndInit();
            bmp.Freeze();
            QrImage.Source = bmp;
        }
        catch { }
    }

    private void IpComboBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!_loading) RefreshVisuals();
    }

    private void ToggleServerBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_server.IsRunning)
        {
            _server.Stop();
            _proCfg.RemoteEnabled = false;
            StudioProStore.Save(_proCfg);
            _statusCallback("AST Remote desligado.", false);
        }
        else
        {
            var (ok, msg) = _server.Start(_proCfg.RemotePort, _proCfg.RemotePin);
            _proCfg.RemoteEnabled = ok;
            StudioProStore.Save(_proCfg);
            _statusCallback(msg, !ok);
        }
        RefreshVisuals();
    }

    private void NewPinBtn_Click(object sender, RoutedEventArgs e)
    {
        string pin = AstLocalServer.GenerateRandomPin();
        _proCfg.RemotePin = pin;
        _server.Pin = pin;
        StudioProStore.Save(_proCfg);
        RefreshVisuals();
        _statusCallback("Novo PIN de seguranca gerado para o AST Remote.", false);
    }

    private void ApplyPortBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(PortBox.Text.Trim(), out int port) || port < 1024 || port > 65535)
        {
            _statusCallback("Escolhe uma porta valida entre 1024 e 65535.", true);
            return;
        }

        _proCfg.RemotePort = port;
        _proCfg.RemoteEnabled = true;
        StudioProStore.Save(_proCfg);

        var (ok, msg) = _server.Start(port, _proCfg.RemotePin);
        _statusCallback(msg, !ok);
        RefreshVisuals();
    }

    private void CopyUrlBtn_Click(object sender, RoutedEventArgs e)
    {
        Clipboard.SetText(FullUrlBox.Text);
        _statusCallback("Link do AST Remote copiado!", false);
    }

    private void TestLocalBtn_Click(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo(BuildCurrentUrl(loopback: true)) { UseShellExecute = true }); } catch { }
    }

    private void CloseBtn_Click(object sender, RoutedEventArgs e) => Close();
}
