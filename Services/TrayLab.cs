/* MIT License · Copyright (c) 2026 Elena Me · SiaGlobe (SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;

namespace SiaBlank.Services;

public enum TrayLifecycle
{
    Standard,
    MotionBeforeAdd,
    MotionUpdateAfterAdd,
    HiddenThenShow,
    SetIconAfterShow,
}

public sealed record TrayVariant(int Number, string Id, string IconSource, TrayLifecycle Lifecycle);

public sealed class TrayLab : IDisposable
{
    private static readonly TrayVariant[] Catalog =
    {
        new(1, "taskrun_vector", "vector", TrayLifecycle.Standard),
        new(2, "taskrun_embedded", "embedded:taskrun_icon.ico", TrayLifecycle.Standard),
        new(3, "taskclock_raster_ico", "raster", TrayLifecycle.Standard),
        new(4, "taskclock_png", "file:taskclock_luma_1.png", TrayLifecycle.Standard),
        new(5, "taskclock_ico_file", "file:taskclock_tray.ico", TrayLifecycle.Standard),
        new(6, "edit_embedded", "embedded:edit_icon.ico", TrayLifecycle.Standard),
        new(7, "maxstart_embedded", "embedded:maxstart_icon.ico", TrayLifecycle.Standard),
        new(8, "numlock_embedded", "embedded:numlock_icon.ico", TrayLifecycle.Standard),
        new(9, "pogoda_embedded", "embedded:pogoda_icon.ico", TrayLifecycle.Standard),
        new(10, "radio_embedded", "embedded:radio_icon.ico", TrayLifecycle.Standard),
        new(11, "screens_embedded", "embedded:screens_icon.ico", TrayLifecycle.Standard),
        new(12, "volume_embedded", "embedded:volume_icon.ico", TrayLifecycle.Standard),
        new(13, "zapret_embedded", "embedded:zapret_icon.ico", TrayLifecycle.Standard),
        new(14, "motion_file", "file:motion_tray.ico", TrayLifecycle.MotionBeforeAdd),
        new(15, "motion_update", "none", TrayLifecycle.MotionUpdateAfterAdd),
        new(16, "inspector_bitmap", "inspector_bitmap", TrayLifecycle.Standard),
        new(17, "inspector_stream", "stream:taskclock_tray.ico", TrayLifecycle.Standard),
        new(18, "activity_no_icon", "none", TrayLifecycle.Standard),
        new(19, "barclock_no_icon", "none", TrayLifecycle.Standard),
        new(20, "hidden_then_show", "vector", TrayLifecycle.HiddenThenShow),
        new(21, "set_icon_after_show", "vector", TrayLifecycle.SetIconAfterShow),
        new(22, "screens_root_embedded", "embedded:screens_root_icon.ico", TrayLifecycle.Standard),
        new(23, "taskrun_tray_file", "file:taskrun_tray.ico", TrayLifecycle.Standard),
    };

    private readonly TrayIcons _icons = new();
    private readonly Dictionary<string, TrayIcon> _active = new(StringComparer.Ordinal);

    public static IReadOnlyList<TrayVariant> Variants => Catalog;
    public string LastMessage { get; private set; } = "";
    public int ActiveCount => _active.Count;
    public event Action? Changed;

    public TrayLab(Application app)
    {
        TrayIcon.SetIcons(app, _icons);
    }

    public static TrayVariant? Find(string id) => Catalog.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
    public bool IsActive(string id) => _active.ContainsKey(id);
    public IReadOnlyList<string> ActiveIds => Catalog.Where(x => _active.ContainsKey(x.Id)).Select(x => x.Id).ToArray();

    public void Toggle(string id)
    {
        var variant = Find(id);
        if (variant is null)
        {
            LastMessage = Localizer.Instance.Format("tray.unknown_fmt", id);
            Changed?.Invoke();
            return;
        }
        if (Remove(id))
        {
            LastMessage = Localizer.Instance.Format("tray.status_removed_fmt", Code(variant), Label(variant), ActiveCount);
            Changed?.Invoke();
            return;
        }
        try
        {
            var tray = Build(variant);
            _active.Add(variant.Id, tray);
            LastMessage = Localizer.Instance.Format("tray.status_added_fmt", Code(variant), Label(variant), ActiveCount);
        }
        catch (Exception error)
        {
            LastMessage = Localizer.Instance.Format("tray.status_failed_fmt", Code(variant), error.Message);
        }
        Changed?.Invoke();
    }

    public void ClearAll()
    {
        foreach (var tray in _active.Values.ToArray()) Drop(tray);
        _active.Clear();
        LastMessage = Localizer.Instance["tray.status_cleared"];
        Changed?.Invoke();
    }

    private TrayIcon Build(TrayVariant variant)
    {
        var title = Label(variant);
        var tray = new TrayIcon
        {
            ToolTipText = Localizer.Instance.Format("tray.tooltip_fmt", Code(variant), title),
            Menu = BuildMenu(variant),
        };
        try
        {
            var icon = TrayLabIcons.Create(variant.IconSource);
            switch (variant.Lifecycle)
            {
                case TrayLifecycle.MotionBeforeAdd:
                    tray.IsVisible = true;
                    tray.IsVisible = false;
                    tray.Icon = icon;
                    tray.IsVisible = true;
                    _icons.Add(tray);
                    break;
                case TrayLifecycle.MotionUpdateAfterAdd:
                    tray.IsVisible = true;
                    _icons.Add(tray);
                    tray.IsVisible = false;
                    tray.Icon = TrayLabIcons.File("motion_recording.ico");
                    tray.IsVisible = true;
                    break;
                case TrayLifecycle.HiddenThenShow:
                    tray.IsVisible = false;
                    _icons.Add(tray);
                    tray.Icon = icon;
                    tray.IsVisible = true;
                    break;
                case TrayLifecycle.SetIconAfterShow:
                    tray.IsVisible = true;
                    _icons.Add(tray);
                    tray.Icon = icon;
                    break;
                default:
                    if (icon is not null) tray.Icon = icon;
                    tray.IsVisible = true;
                    _icons.Add(tray);
                    break;
            }
            return tray;
        }
        catch
        {
            Drop(tray);
            throw;
        }
    }

    private NativeMenu BuildMenu(TrayVariant variant)
    {
        var menu = new NativeMenu();
        menu.Add(new NativeMenuItem(Localizer.Instance.Format("tray.menu_header_fmt", Code(variant), Label(variant))) { IsEnabled = false });
        menu.Add(new NativeMenuItemSeparator());
        var remove = new NativeMenuItem(Localizer.Instance["tray.menu_remove"]);
        remove.Click += (_, _) =>
        {
            if (!Remove(variant.Id)) return;
            LastMessage = Localizer.Instance.Format("tray.status_removed_fmt", Code(variant), Label(variant), ActiveCount);
            Changed?.Invoke();
        };
        menu.Add(remove);
        return menu;
    }

    private bool Remove(string id)
    {
        if (!_active.Remove(id, out var tray)) return false;
        Drop(tray);
        return true;
    }

    private void Drop(TrayIcon tray)
    {
        try { tray.IsVisible = false; } catch { }
        try { _icons.Remove(tray); } catch { }
        try { tray.Dispose(); } catch { }
    }

    private static string Code(TrayVariant variant) => variant.Number.ToString("00");
    private static string Label(TrayVariant variant) => Localizer.Instance[$"tray.v{Code(variant)}"];

    public void Dispose()
    {
        foreach (var tray in _active.Values.ToArray()) Drop(tray);
        _active.Clear();
        Changed = null;
    }
}
