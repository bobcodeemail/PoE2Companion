using System.IO;
using OpenCvSharp;
using PoE2Companion.Core.Models;

namespace PoE2Companion.Windows;

/// <summary>
/// Multi-scale OpenCV template matcher (Cv2.MatchTemplate + NMS) for scanning Path of Exile 2
/// Ritual reward grids using local user-provided PNG item icon templates.
/// </summary>
public sealed class RitualOpenCvMatcherService
{
    private static readonly double[] DefaultScales = [0.85, 0.92, 1.0, 1.08, 1.16];

    public string TemplatesDirectory { get; }

    public RitualOpenCvMatcherService(string? templatesDirectory = null)
    {
        TemplatesDirectory = string.IsNullOrWhiteSpace(templatesDirectory)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "PoE2Companion",
                "Templates",
                "Ritual")
            : templatesDirectory;

        Directory.CreateDirectory(TemplatesDirectory);
    }

    public IReadOnlyList<string> ListTemplateFiles()
    {
        if (!Directory.Exists(TemplatesDirectory))
            return [];

        return Directory.EnumerateFiles(TemplatesDirectory, "*.png", SearchOption.TopDirectoryOnly)
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public (IReadOnlyList<RitualTemplateMatch> Matches, int TemplatesChecked) ScanPngBytes(
        byte[] scenePngBytes,
        double confidenceThreshold = 0.72,
        bool multiScale = true)
    {
        if (scenePngBytes.Length == 0)
            return ([], 0);

        var templateFiles = ListTemplateFiles();
        if (templateFiles.Count == 0)
            return ([], 0);

        using var scene = Cv2.ImDecode(scenePngBytes, ImreadModes.Color);
        if (scene.Empty())
            return ([], templateFiles.Count);

        var rawHits = new List<RitualTemplateMatch>();
        var scales = multiScale ? DefaultScales : [1.0];

        foreach (var file in templateFiles)
        {
            using var template = Cv2.ImRead(file, ImreadModes.Color);
            if (template.Empty())
                continue;

            var itemName = Path.GetFileNameWithoutExtension(file);

            foreach (var scale in scales)
            {
                int tw = (int)Math.Round(template.Width * scale);
                int th = (int)Math.Round(template.Height * scale);
                if (tw < 12 || th < 12 || tw >= scene.Width || th >= scene.Height)
                    continue;

                using var scaled = Math.Abs(scale - 1.0) < 0.001
                    ? template.Clone()
                    : ResizeMat(template, tw, th);

                using var result = new Mat(scene.Rows - scaled.Rows + 1, scene.Cols - scaled.Cols + 1, MatType.CV_32FC1);
                Cv2.MatchTemplate(scene, scaled, result, TemplateMatchModes.CCoeffNormed);

                // Extract all local peaks above threshold in the response map
                using var working = result.Clone();
                for (int peak = 0; peak < 8; peak++)
                {
                    Cv2.MinMaxLoc(working, out _, out double maxVal, out _, out Point maxLoc);
                    if (maxVal < confidenceThreshold)
                        break;

                    rawHits.Add(new RitualTemplateMatch(
                        ItemName: itemName,
                        Confidence: maxVal,
                        X: maxLoc.X,
                        Y: maxLoc.Y,
                        Width: scaled.Width,
                        Height: scaled.Height));

                    // Suppress neighborhood around found peak so we can detect multiple copies of the same item
                    int rx = Math.Max(0, maxLoc.X - scaled.Width / 2);
                    int ry = Math.Max(0, maxLoc.Y - scaled.Height / 2);
                    int rw = Math.Min(working.Cols - rx, scaled.Width);
                    int rh = Math.Min(working.Rows - ry, scaled.Height);
                    if (rw > 0 && rh > 0)
                        working[new Rect(rx, ry, rw, rh)].SetTo(Scalar.All(0));
                }
            }
        }

        var suppressed = ApplyNonMaxSuppression(rawHits, iouThreshold: 0.35);
        return (suppressed, templateFiles.Count);
    }

    private static Mat ResizeMat(Mat src, int width, int height)
    {
        var dst = new Mat();
        Cv2.Resize(src, dst, new Size(width, height), 0, 0, InterpolationFlags.Area);
        return dst;
    }

    public static IReadOnlyList<RitualTemplateMatch> ApplyNonMaxSuppression(
        IReadOnlyList<RitualTemplateMatch> hits,
        double iouThreshold = 0.35)
    {
        var kept = new List<RitualTemplateMatch>();
        foreach (var candidate in hits.OrderByDescending(h => h.Confidence))
        {
            bool overlaps = kept.Any(existing => ComputeIoU(existing, candidate) >= iouThreshold);
            if (!overlaps)
                kept.Add(candidate);
        }
        return kept;
    }

    private static double ComputeIoU(RitualTemplateMatch a, RitualTemplateMatch b)
    {
        int x1 = Math.Max(a.X, b.X);
        int y1 = Math.Max(a.Y, b.Y);
        int x2 = Math.Min(a.X + a.Width, b.X + b.Width);
        int y2 = Math.Min(a.Y + a.Height, b.Y + b.Height);

        int interW = Math.Max(0, x2 - x1);
        int interH = Math.Max(0, y2 - y1);
        double interArea = interW * interH;
        if (interArea <= 0)
            return 0;

        double unionArea = (a.Width * a.Height) + (b.Width * b.Height) - interArea;
        return unionArea > 0 ? interArea / unionArea : 0;
    }
}
