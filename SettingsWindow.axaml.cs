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
        this.FindControl<TextBlock>("AboutVersionText")!.Text = $"v{version} · debug";
        this.FindControl<TextBlock>("UpdateStatusText")!.Text = Loc["settings.update_note"];
        FontSlider.Value = cfg.FontSize;
        ZoomSlider.Value = cfg.Zoom;
        StartInTrayCheck.IsChecked = cfg.StartInTray;
        OpenMaximizedCheck.IsChecked = cfg.OpenMaximized;
        UpdateLabels();
        UpdateActive();

        FontSlider.ValueChanged += (_, _) => OnScaleChanged();
        ZoomSlider.ValueChanged += (_, _) => OnScaleChanged();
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
            if (Math.Abs(ZoomSlider.Value - cfg.Zoom) > 0.001) ZoomSlider.Value = cfg.Zoom;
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
        this.FindControl<TextBlock>("UpdateStatusText")!.Text = Loc["settings.update_note"];
    });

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
    }

    private void OnScaleChanged()
    {
        if (_loading) return;
        int font = Math.Clamp((int)Math.Round(FontSlider.Value), 14, 32);
        double zoom = Math.Clamp(Math.Round(ZoomSlider.Value / 0.05) * 0.05, 0.8, 1.4);
        RuntimeSettings.Update(state =>
        {
            state.FontSize = font;
            state.Zoom = zoom;
        });
        UpdateLabels();
        _owner.ApplyAppearance();
        ApplyScale();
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
        double oldHeight = Height;
        if (Math.Abs(targetWidth - Width) <= 0.5 && Math.Abs(targetHeight - oldHeight) <= 0.5) return;
        Width = targetWidth;
        Height = targetHeight;
        if (IsVisible)
        {
            double scaling = screen?.Scaling is > 0 ? screen.Scaling : 1.0;
            int shift = (int)Math.Round((targetHeight - oldHeight) * scaling / 2.0);
            Position = new PixelPoint(Position.X, Position.Y - shift);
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

    private void OnUpdateClick(object? sender, RoutedEventArgs e)
    {
        this.FindControl<TextBlock>("UpdateStatusText")!.Text = Loc["settings.update_started"];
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
