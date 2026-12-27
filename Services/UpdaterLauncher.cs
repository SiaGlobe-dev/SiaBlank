/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace SiaBlank.Services;

/// <summary>Результат штатного запуска SiaUpdater без автоматической установки обновления.</summary>
public sealed record UpdaterLaunchResult(bool Started, bool Missing, string? UpdaterPath, string? Error);

/// <summary>
/// Запуск SiaUpdater для SiaBlank по контракту Args.cs: локальная копия программы →
/// эталонный каталог → путь publish.dir из мастер-реестра programs.extra (SQLite).
/// </summary>
public static class UpdaterLauncher
{
    private const string ProgramId = "SiaBlank";
    private const string UpdaterFileName = "SiaUpdater.exe";
    private const string ReferenceDirectory = @"C:\SiaGlobe\RELEASE-STORE-GITHUB\SiaUpdater";
    private const string CoreDatabase = @"C:\SiaGlobe\SYSTEM\DB\sia_globe_core.db";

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

    /// <summary>Порядок поиска сохраняется; одинаковые пути не дублируются.</summary>
    public static string[] CandidatePaths()
    {
        var candidates = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Add(string? path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            try
            {
                string full = Path.GetFullPath(path.Trim());
                if (seen.Add(full)) candidates.Add(full);
            }
            catch (ArgumentException) { }
            catch (NotSupportedException) { }
        }

        Add(Path.Combine(AppContext.BaseDirectory, UpdaterFileName));
        Add(Path.Combine(ReferenceDirectory, UpdaterFileName));
        string? registryDir = TryReadRegistryPublishDir();
        if (!string.IsNullOrWhiteSpace(registryDir))
            Add(Path.Combine(registryDir, UpdaterFileName));
        return candidates.ToArray();
    }

    /// <summary>Находит первый существующий файл, не запуская его (для диагностики и тестов).</summary>
    public static string? FindUpdater()
    {
        foreach (string path in CandidatePaths())
            if (File.Exists(path)) return path;
        return null;
    }

    /// <summary>Запускает ручную проверку с окном SiaUpdater; --auto не передаётся.</summary>
    public static UpdaterLaunchResult TryLaunch()
    {
        string[] candidates = CandidatePaths();
        string? lastError = null;
        string? lastPath = null;
        foreach (string path in candidates)
        {
            if (!File.Exists(path)) continue;
            lastPath = path;
            try
            {
                var start = new ProcessStartInfo(path, BuildArguments())
                {
                    WorkingDirectory = AppContext.BaseDirectory,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };
                var process = Process.Start(start);
                if (process is not null)
                    return new UpdaterLaunchResult(true, false, path, null);
                lastError = "Process.Start returned null";
            }
            catch (Exception error) when (error is System.ComponentModel.Win32Exception
                                           or InvalidOperationException or IOException
                                           or UnauthorizedAccessException)
            {
                lastError = error.Message;
            }
        }

        return lastPath is null
            ? new UpdaterLaunchResult(false, true, null, null)
            : new UpdaterLaunchResult(false, false, lastPath, lastError ?? "launch failed");
    }

    /// <summary>Штатные аргументы SiaUpdater для SiaBlank: ручная проверка с окном, без autо-установки.</summary>
    public static string BuildArguments()
    {
        string dir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string exe = Path.GetFileName(Environment.ProcessPath ?? ProgramId + ".exe");
        if (string.IsNullOrWhiteSpace(exe)) exe = ProgramId + ".exe";
        string version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.1.0";
        return "--check --id " + ProgramId
               + " --dir \"" + dir + "\""
               + " --exe \"" + exe + "\""
               + " --pid " + Environment.ProcessId
               + " --version " + version
               + " --mode " + BuildMode
               + " --name \"" + ProgramId + "\""
               + " --kill \"" + exe + "\" --log --show";
    }

    /// <summary>
    /// Реестр хранит запись SiaUpdater в programs.extra: {"publish":{"dir":"..."}}.
    /// Используется системная winsqlite3.dll, открытие только для чтения.
    /// </summary>
    public static string? TryReadRegistryPublishDir()
    {
        IntPtr db = IntPtr.Zero;
        IntPtr statement = IntPtr.Zero;
        string? extra = null;
        try
        {
            byte[] database = Encoding.UTF8.GetBytes(CoreDatabase + "\0");
            if (sqlite3_open_v2(database, out db, SqliteOpenReadOnly, IntPtr.Zero) != SqliteOk) return null;
            sqlite3_busy_timeout(db, 1000);
            byte[] query = Encoding.UTF8.GetBytes(
                "SELECT extra FROM programs WHERE id = 'SiaUpdater' LIMIT 1\0");
            if (sqlite3_prepare_v2(db, query, -1, out statement, IntPtr.Zero) != SqliteOk) return null;
            if (sqlite3_step(statement) != SqliteRow) return null;
            IntPtr text = sqlite3_column_text(statement, 0);
            if (text == IntPtr.Zero) return null;
            extra = Marshal.PtrToStringUTF8(text);
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            return null;
        }
        finally
        {
            if (statement != IntPtr.Zero) sqlite3_finalize(statement);
            if (db != IntPtr.Zero) sqlite3_close(db);
        }

        if (string.IsNullOrWhiteSpace(extra)) return null;
        try
        {
            using var document = JsonDocument.Parse(extra);
            if (document.RootElement.TryGetProperty("publish", out JsonElement publish)
                && publish.TryGetProperty("dir", out JsonElement dir)
                && dir.ValueKind == JsonValueKind.String)
            {
                return dir.GetString();
            }
        }
        catch (JsonException) { }
        return null;
    }

    private const int SqliteOk = 0;
    private const int SqliteRow = 100;
    private const int SqliteOpenReadOnly = 0x00000001;

    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    private static extern int sqlite3_open_v2(byte[] filename, out IntPtr db, int flags, IntPtr vfs);

    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    private static extern int sqlite3_busy_timeout(IntPtr db, int milliseconds);

    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    private static extern int sqlite3_prepare_v2(IntPtr db, byte[] statement, int bytes, out IntPtr prepared, IntPtr tail);

    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    private static extern int sqlite3_step(IntPtr statement);

    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    private static extern IntPtr sqlite3_column_text(IntPtr statement, int column);

    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    private static extern int sqlite3_finalize(IntPtr statement);

    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    private static extern int sqlite3_close(IntPtr db);
}
