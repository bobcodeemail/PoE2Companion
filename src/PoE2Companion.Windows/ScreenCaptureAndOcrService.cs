using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using PoE2Companion.Core.Models;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace PoE2Companion.Windows;

/// <summary>
/// Captures screen regions and runs offline Windows WinRT OCR (Windows.Media.Ocr)
/// with optional 2x upscaling to improve recognition on PoE 2's stylized Fontin text.
/// </summary>
public sealed class ScreenCaptureAndOcrService
{
    public byte[] CaptureRegionPngBytes(int x, int y, int width, int height)
    {
        if (width <= 0 || height <= 0)
            return [];

        using var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.CopyFromScreen(x, y, 0, 0, new Size(width, height), CopyPixelOperation.SourceCopy);
        }

        using var ms = new MemoryStream();
        bitmap.Save(ms, ImageFormat.Png);
        return ms.ToArray();
    }

    public string SaveCursorTemplatePng(string directoryPath, string itemName, int boxSize = 56)
    {
        Directory.CreateDirectory(directoryPath);
        var (cx, cy) = OverlayWindowHelper.GetCursorScreenPosition();
        int x = Math.Max(0, cx - boxSize / 2);
        int y = Math.Max(0, cy - boxSize / 2);

        var safeName = string.Concat(itemName.Trim().Select(c =>
            Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        if (string.IsNullOrWhiteSpace(safeName))
            safeName = $"template_{DateTime.Now:yyyyMMdd_HHmmss}";

        var fullPath = Path.Combine(directoryPath, $"{safeName}.png");
        var bytes = CaptureRegionPngBytes(x, y, boxSize, boxSize);
        File.WriteAllBytes(fullPath, bytes);
        return fullPath;
    }

    public async Task<IReadOnlyList<OcrTextBox>> CaptureRegionAndReadTextAsync(
        int x,
        int y,
        int width,
        int height,
        double upscaleFactor = 2.0)
    {
        if (width <= 0 || height <= 0)
            return [];

        var engine = OcrEngine.TryCreateFromUserProfileLanguages();
        if (engine is null)
            return [];

        double scale = Math.Clamp(upscaleFactor, 1.0, 3.0);

        using var rawBitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(rawBitmap))
        {
            g.CopyFromScreen(x, y, 0, 0, new Size(width, height), CopyPixelOperation.SourceCopy);
        }

        using var prepared = scale > 1.01
            ? UpscaleForOcr(rawBitmap, scale)
            : (Bitmap)rawBitmap.Clone();

        using var ms = new MemoryStream();
        prepared.Save(ms, ImageFormat.Png);

        using var ras = new InMemoryRandomAccessStream();
        using (var output = ras.GetOutputStreamAt(0))
        using (var writer = new DataWriter(output))
        {
            writer.WriteBytes(ms.ToArray());
            await writer.StoreAsync();
            await output.FlushAsync();
        }

        var decoder = await BitmapDecoder.CreateAsync(ras);
        using var softwareBitmap = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
        var ocrResult = await engine.RecognizeAsync(softwareBitmap);

        var lines = new List<OcrTextBox>();
        foreach (var line in ocrResult.Lines)
        {
            if (line.Words.Count == 0)
                continue;

            double minX = line.Words.Min(w => w.BoundingRect.X) / scale;
            double minY = line.Words.Min(w => w.BoundingRect.Y) / scale;
            double maxX = line.Words.Max(w => w.BoundingRect.X + w.BoundingRect.Width) / scale;
            double maxY = line.Words.Max(w => w.BoundingRect.Y + w.BoundingRect.Height) / scale;

            lines.Add(new OcrTextBox(line.Text, minX, minY, maxX - minX, maxY - minY));
        }

        return lines;
    }

    private static Bitmap UpscaleForOcr(Bitmap source, double scale)
    {
        int w = Math.Max(1, (int)Math.Round(source.Width * scale));
        int h = Math.Max(1, (int)Math.Round(source.Height * scale));
        var dest = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(dest);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.SmoothingMode = SmoothingMode.HighQuality;
        g.DrawImage(source, 0, 0, w, h);
        return dest;
    }
}
