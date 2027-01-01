/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System;
using System.IO;
using System.Reflection;
using System.Text.Json;
using SiaBlank.Services;
using SiaGlobe.UI.Kit.Contracts;

namespace SiaBlank;

/// <summary>
/// Прикладная часть SiaBlank для SiaGlobe.UI.Kit. Здесь нет разметки, цветов, шрифтов
/// или геометрии: только метаданные сборки, локализация, счётчик канала и запуск SiaSetup.
/// </summary>
public sealed class BlankProgramHost : ISiaProgramHost
{
    private static string VersionText => Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.1.0";
    public string ApplicationId => "SiaBlank";
    public string Version => VersionText;
    public string BuildMode => UpdaterLauncher.BuildMode;
    public string BuildTime
    {
        get
        {
            try { return File.GetLastWriteTime(Environment.ProcessPath ?? typeof(BlankProgramHost).Assembly.Location).ToString("dd.MM.yyyy HH:mm"); }
            catch { return "—"; }
        }
    }
    public string BookNumber => ReadConfigString("book_number") is { Length: > 0 } value ? value : "SiaBlank-Demo-0001";
    public string GetText(string key) => Localizer.Instance[key];
    public string FormatText(string key, params object[] args) => Localizer.Instance.Format(key, args);
    public void SetLanguage(string language) => Localizer.Instance.SetLanguage(language, persist: false);
    public string PipeName => ReadConfigString("pipe_name") is { Length: > 0 } value ? value : "sia.blank";
    public Func<int>? CommandCountProvider { get; set; }
    public Action<string, string>? UpdateWarningHandler { get; set; }
    public int CommandCount => CommandCountProvider?.Invoke() ?? 0;
    public event Action<int>? CommandCountChanged { add { } remove { } }

    private static string? ReadConfigString(string name)
    {
        try
        {
            string path = Path.Combine(AppContext.BaseDirectory, "config.json");
            if (!File.Exists(path)) return null;
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
            return doc.RootElement.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString()?.Trim() : null;
        }
        catch { return null; }
    }

    /// <summary>Штатный вход обновления — иконка в шапке SiaShellWindow (команда updates.check манифеста).</summary>
    public string? ExecuteCommand(string command)
    {
        if (command != SiaBuiltInCommands.UpdatesCheck) return null;
        SiaGlobe.UI.Kit.Updates.SiaSetupLaunchResult launch = SiaGlobe.UI.Kit.Updates.SiaSetupLauncher.TryLaunch(
            AppContext.BaseDirectory, "SiaSetup-System-Utilities-SiaGlobe.exe");
        if (launch.Started) return Localizer.Instance["settings.update_started"];
        SiaGlobe.UI.Kit.Windows.SiaUpdateNoticeWindow.ShowForActive(launch);
        return SiaGlobe.UI.Kit.Windows.SiaUpdateNoticeWindow.MessageForActive(launch);
    }
}
