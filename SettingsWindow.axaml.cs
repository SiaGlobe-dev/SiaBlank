/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Threading;
using SiaBlank.Controls;
using SiaBlank.Services;

namespace SiaBlank;

/// <summary>
/// Эталонная немодальная форма настроек демо-болванки SiaBlank: без вкладок, широкие карточки
/// «Общие параметры» → «Отображение» → «Ярлык и трей» → «О программе», как в SiaVolumeControl.
/// </summary>
public partial class SettingsWindow : Window
{
    private readonly MainWindow _owner;
    private readonly double _widthAtScaleOne;
    private readonly double _heightAtScaleOne;
    private bool _loading = true;
    private string _updateStatusKey = "settings.update_note";
    private string? _updateStatusArgument;

    public Localizer Loc => Localizer.Instance;
    public SettingsWindow(MainWindow owner)
    {
        // Avalonia 12 NameGenerator сам создаёт поля x:Name и заполняет их здесь.
        // Ручные свойства с теми же именами давали CS0102 при пересборке из RELEASE-STORE.
        InitializeComponent();
        DataContext = this;
        // 940 — ширина эталона; 712 — естественная высота содержимого этой компактной демо-формы,
        // чтобы внизу не оставалось пустого «хвоста». При смене масштаба высота следует за содержимым.
        WindowChrome.ApplyWorkAreaFit(this, 940, 860, 760, 600);
        _widthAtScaleOne = Width;
        _heightAtScaleOne = Height;
        _owner = owner;
        var titleBar = this.FindControl<Border>("TitleBar");
        if (titleBar is not null) WindowChrome.AttachDrag(this, titleBar);

        var cfg = RuntimeSettings.Current;
        string version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.1.0";
        this.FindControl<TextBlock>("AboutVersionText")!.Text = $"v{version} · {UpdaterLauncher.BuildMode}";
        UpdateUpdateStatusText();
        UpdateIpcStatus(_owner.IpcPipeName, _owner.IpcCommandCount);
        FontSlider.Value = cfg.FontSize;
        StartInTrayCheck.IsChecked = cfg.StartInTray;
        OpenMaximizedCheck.IsChecked = cfg.OpenMaximized;
        UpdateLabels();
        UpdateActive();

        FontSlider.ValueChanged += (_, _) => OnFontSizeChanged();
        StartInTrayCheck.PropertyChanged += (_, e) => { if (e.Property == ToggleButton.IsCheckedProperty && !_loading) OnOptionChanged(); };
        OpenMaximizedCheck.PropertyChanged += (_, e) => { if (e.Property == ToggleButton.IsCheckedProperty && !_loading) OnOptionChanged(); };
        PropertyChanged += (_, e) =>
        {
            if (e.Property == WindowStateProperty && this.FindControl<TextBlock>("SettingsMaximizeGlyph") is not null)
                SettingsMaximizeGlyph.Text = WindowState == WindowState.Maximized ? "❐" : "□";
        };
        ThemeManager.Changed += OnAppearanceChanged;
        RuntimeSettings.Changed += OnRuntimeSettingsChanged;
        Localizer.Instance.PropertyChanged += OnLocalizerChanged;
        Closed += (_, _) =>
        {
            ThemeManager.Changed -= OnAppearanceChanged;
            RuntimeSettings.Changed -= OnRuntimeSettingsChanged;
            Localizer.Instance.PropertyChanged -= OnLocalizerChanged;
        };
        Opened += (_, _) => ApplyScale();
        _loading = false;
        ApplyScale();
    }

    private void OnAppearanceChanged() => Dispatcher.UIThread.Post(UpdateActive);

    private void OnRuntimeSettingsChanged() => Dispatcher.UIThread.Post(() =>
    {
        SyncControlsFromRuntime();
        UpdateLabels();
        UpdateActive();
        ApplyScale();
    });

    private void SyncControlsFromRuntime()
    {
        var cfg = RuntimeSettings.Current;
        bool previousLoading = _loading;
        _loading = true;
        try
        {
            if (Math.Abs(FontSlider.Value - cfg.FontSize) > 0.01) FontSlider.Value = cfg.FontSize;
            if (StartInTrayCheck.IsChecked != cfg.StartInTray) StartInTrayCheck.IsChecked = cfg.StartInTray;
            if (OpenMaximizedCheck.IsChecked != cfg.OpenMaximized) OpenMaximizedCheck.IsChecked = cfg.OpenMaximized;
        }
        finally
        {
            _loading = previousLoading;
        }
    }

    private void OnLocalizerChanged(object? sender, PropertyChangedEventArgs e) => Dispatcher.UIThread.Post(() =>
    {
        UpdateUpdateStatusText();
        UpdateIpcStatus(_owner.IpcPipeName, _owner.IpcCommandCount);
        UpdateLabels();
    });

    /// <summary>Строка именованного канала в карточке «О программе»; счётчик живёт вместе с PipeServer.</summary>
    public void UpdateIpcStatus(string pipeName, int commandCount)
    {
        if (this.FindControl<TextBlock>("SettingsIpcStatusText") is { } status)
            status.Text = Loc.Format("settings.ipc_status_fmt", pipeName, commandCount);
    }

    private void UpdateActive()
    {
        string lang = Localizer.Instance.Language;
        SettingsLangRuButton.Classes.Set("active", lang == "ru");
        SettingsLangEnButton.Classes.Set("active", lang == "en");
        SettingsLangZhButton.Classes.Set("active", lang == "zh");
        string theme = ThemeManager.Current.Id;
        var themeButtons = new (Button Button, string Id)[]
        {
            (SettingsThemeLumaButton, "luma-1"),
            (SettingsThemeVectraButton, "vectra-9"),
            (SettingsThemeKiberButton, "kiber-7"),
            (SettingsThemeQubitButton, "qubit-11"),
        };
        foreach (var (button, id) in themeButtons)
        {
            var spec = ThemeManager.Find(id);
            button.Content = spec?.DisplayName ?? "";
            button.IsVisible = spec is not null;
            button.Classes.Set("active", theme.Equals(id, StringComparison.OrdinalIgnoreCase));
        }
    }

    private void UpdateLabels()
    {
        var cfg = RuntimeSettings.Current;
        FontValueText.Text = Loc.Format("settings.px_fmt", cfg.FontSize);
        ZoomValueText.Text = Loc.Format("settings.percent_fmt", Math.Round(cfg.Zoom * 100));
        ZoomMinusButton.IsEnabled = cfg.ZoomScale > 0.8 + 0.0001;
        ZoomPlusButton.IsEnabled = cfg.ZoomScale < 1.4 - 0.0001;
    }

    /// <summary>FontSize меняет только роли шрифта; физическая геометрия окна от него не скачет.</summary>
    private void OnFontSizeChanged()
    {
        if (_loading) return;
        int font = Math.Clamp((int)Math.Round(FontSlider.Value), 14, 32);
        if (font == RuntimeSettings.Current.FontSize) return;
        RuntimeSettings.Update(state => state.FontSize = font);
    }

    private void OnZoomOutClick(object? sender, RoutedEventArgs e) => StepZoom(-1);
    private void OnZoomInClick(object? sender, RoutedEventArgs e) => StepZoom(1);

    /// <summary>
    /// Единственный путь изменения Zoom: один щелчок — ровно один дискретный шаг 5 %.
    /// Перетаскивания и обновления из PointerMoved нет; окно перестраивается после щелчка.
    /// </summary>
    public void StepZoom(int direction)
    {
        if (_loading || direction == 0) return;
        double current = Math.Round(RuntimeSettings.Current.ZoomScale * 20.0) / 20.0;
        double next = Math.Round((current + Math.Sign(direction) * 0.05) * 100.0) / 100.0;
        next = Math.Clamp(next, 0.8, 1.4);
        if (Math.Abs(next - RuntimeSettings.Current.ZoomScale) > 0.0001)
            RuntimeSettings.Update(state => state.Zoom = next);
        UpdateLabels();
    }

    private void OnOptionChanged()
    {
        RuntimeSettings.Update(state =>
        {
            state.StartInTray = StartInTrayCheck.IsChecked == true;
            state.OpenMaximized = OpenMaximizedCheck.IsChecked == true;
        });
    }

    private void ApplyScale()
    {
        // FontSize растит только роли шрифта (глобальные ресурсы FlFont*).
        // Zoom отдельно масштабирует всю геометрию, включая заголовок настроек.
        if (Application.Current is { } application) UiFontScale.Apply(application, RuntimeSettings.Current.FontSize);
        double scale = RuntimeSettings.Current.ZoomScale;
        var host = this.FindControl<LayoutTransformControl>("SettingsScaleHost");
        if (host is not null)
            host.LayoutTransform = Math.Abs(scale - 1.0) < 0.001 ? null : new ScaleTransform(scale, scale);
        if (WindowState != WindowState.Normal || _loading) return;

        var screen = Screens.ScreenFromWindow(this) ?? Screens.Primary ?? Screens.All.FirstOrDefault();
        double workWidth = screen is { Scaling: > 0 } ? screen.WorkingArea.Width / screen.Scaling : 1920;
        double maxWidth = Math.Floor(workWidth * 0.94);
        double maxHeight = Math.Max(1, WindowChrome.WorkAreaHeightLimit(this));
        double targetWidth = Math.Clamp(_widthAtScaleOne * scale, Math.Max(1, MinWidth), Math.Max(Math.Max(1, MinWidth), maxWidth));
        double targetHeight = Math.Clamp(_heightAtScaleOne * scale, Math.Max(1, MinHeight), Math.Max(Math.Max(1, MinHeight), maxHeight));
        double oldWidth = Width;
        double oldHeight = Height;
        if (Math.Abs(targetWidth - oldWidth) <= 0.5 && Math.Abs(targetHeight - oldHeight) <= 0.5) return;
        double scaling = screen?.Scaling is > 0 ? screen.Scaling : 1.0;
        double centerX = Position.X + oldWidth * scaling / 2.0;
        double centerY = Position.Y + oldHeight * scaling / 2.0;
        Width = targetWidth;
        Height = targetHeight;
        if (IsVisible)
        {
            int x = (int)Math.Round(centerX - targetWidth * scaling / 2.0);
            int y = (int)Math.Round(centerY - targetHeight * scaling / 2.0);
            if (screen is not null)
            {
                var work = screen.WorkingArea;
                int maxX = work.X + Math.Max(0, (int)Math.Floor(work.Width - targetWidth * scaling));
                int maxY = work.Y + Math.Max(0, (int)Math.Floor(work.Height - targetHeight * scaling));
                x = Math.Clamp(x, work.X, Math.Max(work.X, maxX));
                y = Math.Clamp(y, work.Y, Math.Max(work.Y, maxY));
            }
            Position = new PixelPoint(x, y);
        }
    }

    private void OnLanguageClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string code }) _owner.SelectLanguage(code);
    }

    private void OnThemeClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string id }) _owner.SelectTheme(id);
    }

    private void OnUpdateClick(object? sender, RoutedEventArgs e) => CheckForUpdates();

    /// <summary>Обработчик кнопки «Проверить обновление»: реальный поиск и запуск штатного SiaUpdater.</summary>
    public UpdaterLaunchResult CheckForUpdates()
    {
        var result = UpdaterLauncher.TryLaunch();
        if (result.Started)
            SetUpdateStatus("settings.update_started");
        else if (result.Missing)
            SetUpdateStatus("settings.updater_missing");
        else
            SetUpdateStatus("settings.updater_failed", result.Error ?? "");
        return result;
    }

    private void SetUpdateStatus(string key, string? argument = null)
    {
        _updateStatusKey = key;
        _updateStatusArgument = argument;
        UpdateUpdateStatusText();
    }

    private void UpdateUpdateStatusText()
    {
        if (this.FindControl<TextBlock>("UpdateStatusText") is not { } status) return;
        status.Text = _updateStatusArgument is null
            ? Loc[_updateStatusKey]
            : Loc.Format(_updateStatusKey, _updateStatusArgument);
    }

    private void OnMinimizeClick(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void OnMaximizeClick(object? sender, RoutedEventArgs e) => WindowChrome.ToggleMaximize(this);
    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
    private void OnOpenSiteClick(object? sender, RoutedEventArgs e) => OpenUrl("https://siaplc.ru");
    private void OnOpenAuthorClick(object? sender, RoutedEventArgs e) => OpenUrl("https://vk.ru/siaplc");

    private static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch { /* ссылка не критична для работы */ }
    }
}
