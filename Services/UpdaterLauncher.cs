/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System;
using System.IO;
using SiaGlobe.UI.Kit.Updates;

namespace SiaBlank.Services;

/// <summary>Результат открытия SiaSetup из папки комплекта.</summary>
public sealed record UpdaterLaunchResult(bool Started, bool Missing, string? UpdaterPath, string? Error);

/// <summary>SiaBlank открывает именной SiaSetup-System-Utilities-SiaGlobe.exe из родительской папки комплекта.</summary>
public static class UpdaterLauncher
{
    public const string SetupFileName = "SiaSetup-System-Utilities-SiaGlobe.exe";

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
        SiaSetupLaunchResult result = SiaSetupLauncher.TryLaunch(AppContext.BaseDirectory, SetupFileName);
        return result.Outcome switch
        {
            SiaSetupLaunchOutcome.Started => new UpdaterLaunchResult(true, false, result.ExpectedPath, null),
            SiaSetupLaunchOutcome.Missing => new UpdaterLaunchResult(false, true, result.ExpectedPath, null),
            SiaSetupLaunchOutcome.Cancelled => new UpdaterLaunchResult(false, false, result.ExpectedPath, "запуск отменён в UAC"),
            _ => new UpdaterLaunchResult(false, false, result.ExpectedPath, result.Error),
        };
    }

    /// <summary>Аргументы не передаются: SiaSetup сам показывает выбор обновлений.</summary>
    public static string BuildArguments() => string.Empty;

    /// <summary>Совместимость диагностики: папка комплекта, откуда запускается SiaSetup.</summary>
    public static string? TryReadRegistryPublishDir() => InstallDirectory;
}
