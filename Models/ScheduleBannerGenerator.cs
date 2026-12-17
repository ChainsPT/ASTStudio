using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ASTStudio.Models;

public static class ScheduleBannerGenerator
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

    public static string GenerateSchedulePng(StudioConfig studio, List<WeeklyScheduleSlot> slots, string weekLabel = "")
    {
        Directory.CreateDirectory(GoingLiveBlaster.BannersFolder);
        string outputPath = Path.Combine(GoingLiveBlaster.BannersFolder, "ASTStudio_Horario_Semanal_1280x720.png");

        string channel = string.IsNullOrWhiteSpace(studio.TwitchChannel)
            ? "AST STUDIO"
            : studio.TwitchChannel.Trim().TrimStart('@').ToUpperInvariant();
        string link = StudioServices.BuildTwitchLink(studio.TwitchChannel).Replace("https://", "");
        string subTitle = string.IsNullOrWhiteSpace(weekLabel)
            ? $"SEMANA DE {DateTime.Now:dd/MM/yyyy} • HORA LOCAL"
            : weekLabel.Trim().ToUpperInvariant();

        const int w = 1280;
        const int h = 720;

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            // Fundo gradiente Broadcast Studio Dark
            var bgGrad = new LinearGradientBrush(
                Color.FromRgb(11, 13, 18),
                Color.FromRgb(22, 16, 40),
                new Point(0, 0), new Point(1, 1));
            dc.DrawRectangle(bgGrad, null, new Rect(0, 0, w, h));

            // Barra lateral esquerda Twitch Violet
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(145, 70, 255)), null, new Rect(0, 0, 14, h));

            // Moldura principal
            var frameRect = new Rect(44, 38, w - 88, h - 76);
            dc.DrawRoundedRectangle(
                new SolidColorBrush(Color.FromArgb(220, 15, 18, 26)),
                new Pen(new SolidColorBrush(Color.FromRgb(42, 51, 74)), 2),
                frameRect, 20, 20);

            // Cabecalho
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(145, 70, 255)), null, new Rect(80, 64, 210, 34), 8, 8);
            DrawText(dc, "HORARIO SEMANAL", 96, 70, 16, FontWeights.Bold, Brushes.White, 190, 28);

            DrawText(dc, subTitle, 306, 71, 15, FontWeights.SemiBold, new SolidColorBrush(Color.FromRgb(148, 163, 184)), 560, 28);
            DrawText(dc, channel, 80, 108, 36, FontWeights.Bold, new SolidColorBrush(Color.FromRgb(241, 245, 249)), 680, 50);

            // Grelha 2 colunas x 4 linhas (7 dias + 1 cartao CTA da Twitch)
            double gridY = 172;
            double colW = 544;
            double gapX = 32;
            double rowH = 104;
            double gapY = 14;

            for (int i = 0; i < Math.Min(7, slots.Count); i++)
            {
                var slot = slots[i];
                int col = i < 4 ? 0 : 1;
                int row = i < 4 ? i : (i - 4);
                double x = 80 + col * (colW + gapX);
                double y = gridY + row * (rowH + gapY);

                var cardRect = new Rect(x, y, colW, rowH);
                if (slot.IsStreamDay)
                {
                    dc.DrawRoundedRectangle(
                        new SolidColorBrush(Color.FromRgb(20, 25, 37)),
                        new Pen(new SolidColorBrush(Color.FromRgb(145, 70, 255)), 1.8),
                        cardRect, 12, 12);

                    dc.DrawRoundedRectangle(
                        new SolidColorBrush(Color.FromRgb(16, 185, 129)),
                        null, new Rect(x + 12, y + 18, 6, rowH - 36), 3, 3);

                    DrawText(dc, slot.DayName.ToUpperInvariant(), x + 32, y + 16, 20, FontWeights.Bold,
                        new SolidColorBrush(Color.FromRgb(241, 245, 249)), 300, 32);

                    // Pill da Hora
                    dc.DrawRoundedRectangle(
                        new SolidColorBrush(Color.FromRgb(38, 25, 68)),
                        new Pen(new SolidColorBrush(Color.FromRgb(145, 70, 255)), 1),
                        new Rect(x + colW - 142, y + 14, 124, 34), 8, 8);
                    DrawText(dc, string.IsNullOrWhiteSpace(slot.TimeText) ? "21:00" : slot.TimeText.Trim(),
                        x + colW - 128, y + 19, 17, FontWeights.Bold, new SolidColorBrush(Color.FromRgb(196, 181, 253)), 104, 26);

                    DrawText(dc, string.IsNullOrWhiteSpace(slot.GameOrTopic) ? "Live na Twitch" : slot.GameOrTopic.Trim(),
                        x + 32, y + 54, 18, FontWeights.Medium, new SolidColorBrush(Color.FromRgb(203, 213, 225)), colW - 52, 34);
                }
                else
                {
                    dc.DrawRoundedRectangle(
                        new SolidColorBrush(Color.FromRgb(13, 16, 24)),
                        new Pen(new SolidColorBrush(Color.FromRgb(30, 38, 56)), 1),
                        cardRect, 12, 12);

                    DrawText(dc, slot.DayName.ToUpperInvariant(), x + 24, y + 18, 19, FontWeights.SemiBold,
                        new SolidColorBrush(Color.FromRgb(100, 116, 139)), 260, 30);

                    DrawText(dc, "OFFLINE / FOLGA", x + colW - 165, y + 20, 13, FontWeights.Bold,
                        new SolidColorBrush(Color.FromRgb(71, 85, 105)), 150, 24);

                    DrawText(dc, string.IsNullOrWhiteSpace(slot.GameOrTopic) ? "Descanso" : slot.GameOrTopic.Trim(),
                        x + 24, y + 55, 16, FontWeights.Normal, new SolidColorBrush(Color.FromRgb(71, 85, 105)), colW - 44, 30);
                }
            }

            // 8.o bloco (canto inferior direito): Cartao CTA Twitch
            double ctaX = 80 + colW + gapX;
            double ctaY = gridY + 3 * (rowH + gapY);
            var ctaGrad = new LinearGradientBrush(
                Color.FromRgb(119, 44, 232),
                Color.FromRgb(145, 70, 255),
                new Point(0, 0), new Point(1, 1));
            dc.DrawRoundedRectangle(ctaGrad, null, new Rect(ctaX, ctaY, colW, rowH), 12, 12);

            DrawText(dc, "ACOMPANHA EM DIRETO NA TWITCH", ctaX + 24, ctaY + 18, 14, FontWeights.Bold,
                new SolidColorBrush(Color.FromRgb(233, 213, 255)), colW - 48, 26);
            DrawText(dc, link, ctaX + 24, ctaY + 46, 24, FontWeights.Bold, Brushes.White, colW - 48, 40);
        }

        var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(visual);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(rtb));
        using var fs = File.Create(outputPath);
        encoder.Save(fs);
        return outputPath;
    }

    public static async Task<(bool Ok, string Message)> SendScheduleDiscordAsync(StudioConfig studio, string pngPath)
    {
        if (string.IsNullOrWhiteSpace(studio.DiscordWebhookUrl))
            return (false, "Configura primeiro o Discord Webhook em Definicoes.");
        if (!File.Exists(pngPath))
            return (false, "Gera primeiro a imagem PNG do horario.");

        try
        {
            byte[] pngBytes = await File.ReadAllBytesAsync(pngPath);
            string link = StudioServices.BuildTwitchLink(studio.TwitchChannel);
            var payload = new
            {
                username = "AST Studio • Horario",
                content = $"Novo horario semanal de lives publicado! Acompanha em {link}",
                embeds = new[]
                {
                    new
                    {
                        title = "Horario Semanal de Streams",
                        url = link,
                        color = 9520895,
                        image = new { url = "attachment://horario_semanal.png" },
                        footer = new { text = "AST Studio • Horario Semanal" },
                        timestamp = DateTime.UtcNow.ToString("O")
                    }
                }
            };

            using var form = new MultipartFormDataContent();
            form.Add(new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"), "payload_json");
            var imgPart = new ByteArrayContent(pngBytes);
            imgPart.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            form.Add(imgPart, "files[0]", "horario_semanal.png");

            using var resp = await Http.PostAsync(studio.DiscordWebhookUrl.Trim(), form);
            return resp.IsSuccessStatusCode
                ? (true, "Horario semanal enviado para o Discord com imagem PNG!")
                : (false, $"Discord devolveu HTTP {(int)resp.StatusCode}.");
        }
        catch (Exception ex)
        {
            return (false, $"Erro ao enviar horario: {ex.Message}");
        }
    }

    private static void DrawText(DrawingContext dc, string text, double x, double y, double size, FontWeight weight, Brush brush, double maxW, double maxH)
    {
        var ft = new FormattedText(
            text,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, weight, FontStretches.Normal),
            size,
            brush,
            1.0)
        {
            MaxTextWidth = maxW,
            MaxTextHeight = maxH,
            Trimming = TextTrimming.CharacterEllipsis
        };
        dc.DrawText(ft, new Point(x, y));
    }
}
