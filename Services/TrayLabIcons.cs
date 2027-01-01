/* MIT License · Copyright (c) 2026 Elena Me · SiaGlobe (SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using SiaGlobe.UI.Kit.Theming;
using SkiaSharp;

namespace SiaBlank.Services;

public static class TrayLabIcons
{
    private const string CheckPath = "M5 12l4.5 4.5L19 7";
    private static readonly int[] Sizes = { 16, 20, 24, 32, 40, 48, 64 };

    private static string FileDirectory => Path.Combine(AppContext.BaseDirectory, "Assets", "TrayLab", "files");

    public static WindowIcon? Create(string source)
    {
        if (source == "none") return null;
        if (source == "vector") return CreateVector(SiaThemeRuntime.Current);
        if (source == "raster") return CreateRaster(Path.Combine(FileDirectory, "taskclock_luma_1.png"));
        if (source == "inspector_bitmap") return CreateInspectorBitmap();
        if (source.StartsWith("embedded:", StringComparison.Ordinal)) return Embedded(source["embedded:".Length..]);
        if (source.StartsWith("file:", StringComparison.Ordinal)) return File(source["file:".Length..]);
        if (source.StartsWith("stream:", StringComparison.Ordinal)) return Streamed(source["stream:".Length..]);
        throw new InvalidOperationException("Unknown icon source: " + source);
    }

    public static WindowIcon File(string fileName) => new(Path.Combine(FileDirectory, fileName));

    private static WindowIcon Streamed(string fileName)
    {
        using var stream = System.IO.File.OpenRead(Path.Combine(FileDirectory, fileName));
        return new WindowIcon(stream);
    }

    private static WindowIcon Embedded(string fileName)
    {
        using var raw = typeof(TrayLabIcons).Assembly.GetManifestResourceStream("SiaBlank.TrayLab." + fileName)
            ?? throw new InvalidOperationException("Embedded tray icon not found: " + fileName);
        var copy = new MemoryStream();
        raw.CopyTo(copy);
        copy.Position = 0;
        return new WindowIcon(copy);
    }

    public static WindowIcon? CreateVector(SiaThemeSpec theme)
    {
        var frames = new List<(int Size, byte[] Png)>();
        foreach (int size in Sizes)
        {
            byte[]? png = CreateVectorPng(theme, size);
            if (png is not null) frames.Add((size, png));
        }
        if (frames.Count == 0) return null;
        return new WindowIcon(new MemoryStream(Pack(frames), writable: false));
    }

    private static byte[]? CreateVectorPng(SiaThemeSpec theme, int size)
    {
        try
        {
            var info = new SKImageInfo(size, size, SKColorType.Rgba8888, SKAlphaType.Premul);
            using var surface = SKSurface.Create(info);
            if (surface is null) return null;
            var canvas = surface.Canvas;
            canvas.Clear(SKColors.Transparent);
            float scale = size / 32f;
            float radius = (float)theme.ButtonRadius * scale;
            using (var background = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Fill, Color = Parse(theme.Accent) })
                canvas.DrawRoundRect(new SKRect(0, 0, size, size), radius, radius, background);
            canvas.Save();
            float glyphScale = size / 24f;
            canvas.Scale(glyphScale);
            using (var stroke = new SKPaint
                   {
                       IsAntialias = true,
                       Style = SKPaintStyle.Stroke,
                       Color = Parse(theme.LogoFg),
                       StrokeWidth = 1.75f,
                       StrokeCap = SKStrokeCap.Round,
                       StrokeJoin = SKStrokeJoin.Round,
                   })
            using (var path = SKPath.ParseSvgPathData(CheckPath))
                if (path is not null) canvas.DrawPath(path, stroke);
            canvas.Restore();
            using var image = surface.Snapshot();
            using var data = image.Encode(SKEncodedImageFormat.Png, 100);
            return data?.ToArray();
        }
        catch
        {
            return null;
        }
    }

    private static WindowIcon? CreateRaster(string path)
    {
        using var source = SKBitmap.Decode(path);
        if (source is null) return null;
        var frames = new List<(int Size, byte[] Png)>();
        foreach (int size in Sizes)
        {
            using var surface = SKSurface.Create(new SKImageInfo(size, size, SKColorType.Rgba8888, SKAlphaType.Premul));
            if (surface is null) continue;
            surface.Canvas.Clear(SKColors.Transparent);
            using var image = SKImage.FromBitmap(source);
            using var paint = new SKPaint { IsAntialias = true };
            surface.Canvas.DrawImage(image, new SKRect(0, 0, size, size), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear), paint);
            using var snapshot = surface.Snapshot();
            using var data = snapshot.Encode(SKEncodedImageFormat.Png, 100);
            if (data is not null) frames.Add((size, data.ToArray()));
        }
        return frames.Count == 0 ? null : new WindowIcon(new MemoryStream(Pack(frames), writable: false));
    }

    private static byte[] Pack(List<(int Size, byte[] Png)> frames)
    {
        using var ico = new MemoryStream();
        using (var writer = new BinaryWriter(ico, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write((ushort)0);
            writer.Write((ushort)1);
            writer.Write((ushort)frames.Count);
            uint offset = (uint)(6 + 16 * frames.Count);
            foreach (var frame in frames)
            {
                writer.Write((byte)(frame.Size >= 256 ? 0 : frame.Size));
                writer.Write((byte)(frame.Size >= 256 ? 0 : frame.Size));
                writer.Write((byte)0);
                writer.Write((byte)0);
                writer.Write((ushort)1);
                writer.Write((ushort)32);
                writer.Write((uint)frame.Png.Length);
                writer.Write(offset);
                offset += (uint)frame.Png.Length;
            }
            foreach (var frame in frames) writer.Write(frame.Png);
        }
        return ico.ToArray();
    }

    private static WindowIcon CreateInspectorBitmap()
    {
        var bitmap = new RenderTargetBitmap(new PixelSize(32, 32), new Vector(96, 96));
        using (var context = bitmap.CreateDrawingContext())
        {
            context.DrawRectangle(new SolidColorBrush(Color.Parse("#1A56DB")), null, new Rect(0, 0, 32, 32), 8, 8);
            var text = new FormattedText("W", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface("Segoe UI", FontStyle.Normal, FontWeight.Bold), 14, Brushes.White);
            context.DrawText(text, new Point((32 - text.Width) / 2, (32 - text.Height) / 2));
        }
        return new WindowIcon(bitmap);
    }

    private static SKColor Parse(string hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return SKColors.White;
        try { return SKColor.Parse(hex); }
        catch { return SKColors.White; }
    }
}
