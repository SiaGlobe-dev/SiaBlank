/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System;
using System.Diagnostics;
using System.IO;

namespace SiaBlank.Services;

/// <summary>Результат открытия SiaSetup из папки комплекта.</summary>
public sealed record UpdaterLaunchResult(bool Started, bool Missing, string? UpdaterPath, string? Error);

/// <summary>SiaBlank открывает SiaSetup-Utils-SiaGlobe.exe из родительской папки комплекта.</summary>
public static class UpdaterLauncher
{
    public const string SetupFileName = "SiaSetup-Utils-SiaGlobe.exe";

    public static string BuildMode
    {
        get
        {
#if DEBUG
            return "debug";
#else
            return "release";
#endif
        }
    }

    public static string InstallDirectory
    {
        get
        {
            var appDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return Directory.GetParent(appDir)?.FullName ?? appDir;
        }
    }

    /// <summary>Единственный кандидат — именной установщик в папке комплекта.</summary>
    public static string[] CandidatePaths() => new[] { Path.Combine(InstallDirectory, SetupFileName) };

    public static string? FindUpdater()
    {
        string path = CandidatePaths()[0];
        return File.Exists(path) ? path : null;
    }

    public static UpdaterLaunchResult TryLaunch()
    {
        string path = CandidatePaths()[0];
        if (!File.Exists(path)) return new UpdaterLaunchResult(false, true, null, null);
        try
        {
            Process.Start(new ProcessStartInfo(path)
            {
                WorkingDirectory = InstallDirectory,
                UseShellExecute = true
            });
            return new UpdaterLaunchResult(true, false, path, null);
        }
        catch (Exception ex)
        {
            return new UpdaterLaunchResult(false, false, path, ex.Message);
        }
    }

    /// <summary>Аргументы не передаются: SiaSetup сам показывает выбор обновлений.</summary>
    public static string BuildArguments() => string.Empty;

    /// <summary>Совместимость диагностики: папка комплекта, откуда запускается SiaSetup.</summary>
    public static string? TryReadRegistryPublishDir() => InstallDirectory;
}
