/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using SiaBlank.Services;

namespace SiaBlank;

public partial class MainWindow : Window
{
    private const string ProgramId = "SiaBlank";

    private static readonly (string Button, string Id)[] ThemeButtons =
    {
        ("ThemeLumaButton", "luma-1"),
        ("ThemeVectraButton", "vectra-9"),
        ("ThemeKiberButton", "kiber-7"),
        ("ThemeQubitButton", "qubit-11"),
    };

    private static string AppVersion => Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.1.0";

    private int _iconSize = 48;
    private SettingsWindow? _settingsWindow;
    private double _widthAtScaleOne;
    private double _heightAtScaleOne;
    private const string MaxIconGeometry = "M5 5h14v14H5z";
    private const string RestoreIconGeometry = "M9 9h10v10H9z M5 15V5h10";

    private readonly DateTime _startedAt = DateTime.Now;
    private readonly PipeServer _pipe;
    private readonly DispatcherTimer _pipePulseTimer;
    private int _pipeCommandCount;
    private int _pipeConnections;
    private bool _pipeActive;
    private string _pipeLastCommand = "";
    private string? _headerUpdateKey;
    private string? _headerUpdateArgument;

    public Localizer Loc => Localizer.Instance;
    public string IpcPipeName => _pipe.PipeName;
    public int IpcCommandCount => _pipeCommandCount;
    public ObservableCollection<LocalizedOption> Select1Options { get; } = new()
    {
        new("select.1.a"), new("select.1.b"), new("select.1.c"),
    };
    public ObservableCollection<LocalizedOption> Select2Options { get; } = new()
    {
        new("select.2.a"), new("select.2.b"), new("select.2.c"),
    };
    public ObservableCollection<LocalizedOption> Select3Options { get; } = new()
    {
        new("select.3.a"), new("select.3.b"), new("select.3.c"),
    };

    public MainWindow()
    {
        AvaloniaXamlLoader.Load(this);
        _widthAtScaleOne = Width;
        _heightAtScaleOne = Height;
        DataContext = this;
        Txt("VersionText")!.Text = $"v{AppVersion} · {UpdaterLauncher.BuildMode}";
        ApplyIconSize();
        UpdateActive();
        UpdateValues();
        ApplyAppearance();
        RuntimeSettings.Changed += OnRuntimeSettingsChanged;
        Localizer.Instance.PropertyChanged += OnLocalizerChanged;

        _pipePulseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
        _pipePulseTimer.Tick += (_, _) =>
        {
            _pipePulseTimer.Stop();
            _pipeActive = false;
            UpdatePipeStatus();
        };
        _pipe = new PipeServer(RuntimeSettings.ReadPipeName());
        _pipe.Activity += OnPipeActivity;
        _pipe.ConnectionsChanged += OnPipeConnectionsChanged;
        _pipe.Start(HandlePipeAsync);
        UpdatePipeStatus();
    }

    private void UpdateActive()
    {
        string lang = Localizer.Instance.Language;
        Btn("LangRuButton")!.Classes.Set("active", lang == "ru");
        Btn("LangEnButton")!.Classes.Set("active", lang == "en");
        Btn("LangZhButton")!.Classes.Set("active", lang == "zh");
        UpdateThemeButtons();
    }

    private void UpdateThemeButtons()
    {
        string theme = ThemeManager.Current.Id;
        foreach (var (buttonName, id) in ThemeButtons)
        {
            if (Btn(buttonName) is not { } button) continue;
            var spec = ThemeManager.Find(id);
            button.Content = spec?.DisplayName ?? "";
            button.IsVisible = spec is not null;
            button.Classes.Set("active", theme.Equals(id, StringComparison.OrdinalIgnoreCase));
        }
    }

    private void OnLangClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string code }) SelectLanguage(code);
    }

    /// <summary>Общий вход смены языка для шапки и формы настроек.</summary>
    public void SelectLanguage(string code)
    {
        if (!Localizer.Instance.HasLanguage(code)) return;
        Localizer.Instance.SetLanguage(code);
        RefreshOptions();
        UpdateActive();
        UpdateTypeScaleLabels(RuntimeSettings.Current);
        SetStatus(Loc.Format("status.lang", code.ToUpperInvariant()));
        UpdatePipeStatus();
    }

    private void RefreshOptions()
    {
        foreach (var option in Select1Options) option.Refresh();
        foreach (var option in Select2Options) option.Refresh();
        foreach (var option in Select3Options) option.Refresh();
    }

    private void OnThemeClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string id }) SelectTheme(id);
    }

    /// <summary>Общий вход смены темы для шапки и формы настроек.</summary>
    public void SelectTheme(string id)
    {
        var spec = ThemeManager.Find(id);
        if (spec is null) return;
        ThemeManager.Apply(spec.Id);
        UpdateActive();
        SetStatus(Loc.Format("status.theme", ThemeManager.Current.DisplayName));
    }

    private void OnRuntimeSettingsChanged()
    {
        Dispatcher.UIThread.Post(ApplyAppearance);
    }

    /// <summary>
    /// SiaGlobe.UI.Standard: FontSize = BaseFontSize основного текста и растит
    /// только четыре роли шрифта. Zoom отдельно масштабирует геометрию и текст.
    /// </summary>
    public void ApplyAppearance()
    {
        var settings = RuntimeSettings.Current;
        if (Application.Current is { } application) UiFontScale.Apply(application, settings.FontSize);
        var host = this.FindControl<Border>("UiScaleHost");
        if (host is null) return;
        double scale = settings.ZoomScale;
        host.RenderTransform = Math.Abs(scale - 1.0) < 0.001 ? null : new ScaleTransform(scale, scale);
        if (this.FindControl<Border>("ZoomSurfaceFrame") is { } frame)
        {
            frame.Width = _widthAtScaleOne * scale;
            frame.Height = _heightAtScaleOne * scale;
        }
        ApplyWindowZoomSizing(scale);
        UpdateTypeScaleLabels(settings);
    }

    /// <summary>
    /// Окно растёт вместе с Zoom, но не выходит за рабочую область. Если 140 % больше экрана,
    /// RootZoomScroll открывает доступ к оставшейся части масштабированного интерфейса.
    /// </summary>
    private void ApplyWindowZoomSizing(double scale)
    {
        if (WindowState != WindowState.Normal) return;
        var screen = Screens.ScreenFromWindow(this) ?? Screens.Primary ?? Screens.All.FirstOrDefault();
        if (screen is null || screen.Scaling <= 0) return;
        double scaling = screen.Scaling;
        double workWidth = screen.WorkingArea.Width / scaling;
        double workHeight = screen.WorkingArea.Height / scaling;
        double maxWidth = Math.Floor(workWidth * 0.98);
        double maxHeight = Math.Floor(workHeight * 0.98);
        double targetWidth = Math.Clamp(_widthAtScaleOne * scale, Math.Max(1, MinWidth), Math.Max(Math.Max(1, MinWidth), maxWidth));
        double targetHeight = Math.Clamp(_heightAtScaleOne * scale, Math.Max(1, MinHeight), Math.Max(Math.Max(1, MinHeight), maxHeight));
        double oldWidth = Width;
        double oldHeight = Height;
        if (Math.Abs(targetWidth - oldWidth) <= 0.5 && Math.Abs(targetHeight - oldHeight) <= 0.5) return;

        double centerX = Position.X + oldWidth * scaling / 2.0;
        double centerY = Position.Y + oldHeight * scaling / 2.0;
        Width = targetWidth;
        Height = targetHeight;
        if (!IsVisible) return;
        var work = screen.WorkingArea;
        int x = (int)Math.Round(centerX - targetWidth * scaling / 2.0);
        int y = (int)Math.Round(centerY - targetHeight * scaling / 2.0);
        int maxX = work.X + Math.Max(0, (int)Math.Floor(work.Width - targetWidth * scaling));
        int maxY = work.Y + Math.Max(0, (int)Math.Floor(work.Height - targetHeight * scaling));
        Position = new PixelPoint(Math.Clamp(x, work.X, Math.Max(work.X, maxX)),
                                   Math.Clamp(y, work.Y, Math.Max(work.Y, maxY)));
    }

    private void UpdateTypeScaleLabels(RuntimeState settings)
    {
        static string Px(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
        if (Txt("TypeSampleSecondary") is { } secondary)
            secondary.Text = Loc.Format("typescale.sample_secondary_fmt", Px(settings.SecondaryFontSize));
        if (Txt("TypeSampleBody") is { } body)
            body.Text = Loc.Format("typescale.sample_body_fmt", Px(settings.BodyFontSize));
        if (Txt("TypeSampleCardTitle") is { } cardTitle)
            cardTitle.Text = Loc.Format("typescale.sample_card_fmt", Px(settings.CardTitleFontSize));
        if (Txt("TypeSampleMainTitle") is { } mainTitle)
            mainTitle.Text = Loc.Format("typescale.sample_main_fmt", Px(settings.MainTitleFontSize));
    }

    private void ApplyIconSize()
    {
        var previewBox = this.FindControl<Viewbox>("PreviewIconBox");
        if (previewBox is not null)
        {
            previewBox.Width = _iconSize;
            previewBox.Height = _iconSize;
        }
        Btn("Size16Button")!.Classes.Set("primary", _iconSize == 16);
        Btn("Size24Button")!.Classes.Set("primary", _iconSize == 24);
        Btn("Size32Button")!.Classes.Set("primary", _iconSize == 32);
        Btn("Size48Button")!.Classes.Set("primary", _iconSize == 48);
    }

    private void OnSizeClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string value } && int.TryParse(value, out int size))
        {
            _iconSize = size;
            ApplyIconSize();
            SetStatus(Loc.Format("status.click", $"{Loc["size.label"]}: {size} px"));
        }
    }

    private void UpdateValues()
    {
        if (Btn("Size48Button") is null) return;
        foreach (string n in new[] { "H1", "H2", "H3", "V1", "V2", "V3" })
        {
            var value = Sld(n + "Slider")?.Value;
            var label = Txt(n + "Value");
            if (value.HasValue && label is not null) label.Text = $"{Math.Round(value.Value):0}";
        }
    }

    private void OnSliderChanged(object? sender, Avalonia.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        UpdateValues();
    }

    private void OnButtonAction(object? sender, RoutedEventArgs e)
    {
        if (sender is Button button)
        {
            SetStatus(Loc.Format("status.click", button.Content?.ToString() ?? ""));
        }
    }

    /// <summary>Единственный UI-вход запуска SiaUpdater — ICON-008 в шапке главного окна.</summary>
    private void OnHeaderUpdateClick(object? sender, RoutedEventArgs e) => CheckForUpdatesFromHeader();

    /// <summary>Ручная проверка обновлений из шапки: реальный запуск штатного SiaUpdater с окном.</summary>
    public UpdaterLaunchResult CheckForUpdatesFromHeader()
    {
        var result = UpdaterLauncher.TryLaunch();
        if (result.Started)
            SetHeaderUpdateStatus("settings.update_started");
        else if (result.Missing)
            SetHeaderUpdateStatus("settings.updater_missing");
        else
            SetHeaderUpdateStatus("settings.updater_failed", result.Error ?? "");
        return result;
    }

    private void SetHeaderUpdateStatus(string key, string? argument = null)
    {
        _headerUpdateKey = key;
        _headerUpdateArgument = argument;
        RefreshHeaderUpdateStatus();
    }

    private void OnLocalizerChanged(object? sender, PropertyChangedEventArgs e) => Dispatcher.UIThread.Post(RefreshHeaderUpdateStatus);

    private void RefreshHeaderUpdateStatus()
    {
        if (_headerUpdateKey is not null) SetStatus(HeaderUpdateStatusText);
    }

    private string HeaderUpdateStatusText => _headerUpdateKey is null
        ? ""
        : _headerUpdateArgument is null
            ? Loc[_headerUpdateKey]
            : Loc.Format(_headerUpdateKey, _headerUpdateArgument);

    private void OnSettingsClick(object? sender, RoutedEventArgs e) => ShowSettings();

    /// <summary>Настройки — обычная немодальная форма: только Show(), без ShowDialog().</summary>
    public void ShowSettings()
    {
        if (_settingsWindow is { IsVisible: true })
        {
            _settingsWindow.Activate();
            return;
        }

        var window = new SettingsWindow(this);
        _settingsWindow = window;
        window.Closed += (_, _) =>
        {
            if (ReferenceEquals(_settingsWindow, window)) _settingsWindow = null;
        };
        window.Show();
        window.Activate();
        UpdatePipeStatus();
    }

    private void OnOpenSiteClick(object? sender, RoutedEventArgs e) => OpenUrl("https://siaplc.ru");
    private void OnOpenAuthorClick(object? sender, RoutedEventArgs e) => OpenUrl("https://vk.ru");

    private static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch { /* ссылка не критична для работы */ }
    }

    private void SetStatus(string text)
    {
        if (this.FindControl<TextBlock>("StatusText") is { } status) status.Text = text;
    }

    private Button? Btn(string name) => this.FindControl<Button>(name);
    private TextBlock? Txt(string name) => this.FindControl<TextBlock>(name);
    private Slider? Sld(string name) => this.FindControl<Slider>(name);
    private Path? Ico(string name) => this.FindControl<Path>(name);

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        UpdateMaxIcon();
        if (RuntimeSettings.Current.OpenMaximized) WindowState = WindowState.Maximized;
        else ApplyWindowZoomSizing(RuntimeSettings.Current.ZoomScale);
    }

    protected override void OnClosed(EventArgs e)
    {
        RuntimeSettings.Changed -= OnRuntimeSettingsChanged;
        Localizer.Instance.PropertyChanged -= OnLocalizerChanged;
        _pipePulseTimer.Stop();
        _pipe.Activity -= OnPipeActivity;
        _pipe.ConnectionsChanged -= OnPipeConnectionsChanged;
        _pipe.Dispose();
        base.OnClosed(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == WindowStateProperty)
        {
            UpdateMaxIcon();
            if (WindowState == WindowState.Normal)
                Dispatcher.UIThread.Post(() => ApplyWindowZoomSizing(RuntimeSettings.Current.ZoomScale));
        }
    }

    private void UpdateMaxIcon()
    {
        if (this.FindControl<Path>("MaxIcon") is { } maxIcon)
        {
            maxIcon.Data = StreamGeometry.Parse(WindowState == WindowState.Maximized ? RestoreIconGeometry : MaxIconGeometry);
        }
    }

    private void OnHeaderPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        if (e.ClickCount == 2)
        {
            ToggleMaximize();
            return;
        }
        BeginMoveDrag(e);
    }

    private void OnMinimizeClick(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void ToggleMaximize()
        => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void OnMaximizeClick(object? sender, RoutedEventArgs e) => ToggleMaximize();
    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();

    // ------------------------------------------------------------------ именованный канал \\.\pipe\sia.blank

    private void OnPipeActivity(string command)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => OnPipeActivity(command));
            return;
        }

        _pipeCommandCount++;
        _pipeLastCommand = command;
        _pipeActive = true;
        _pipePulseTimer.Stop();
        _pipePulseTimer.Start();
        UpdatePipeStatus();
    }

    private void OnPipeConnectionsChanged(int count)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => OnPipeConnectionsChanged(count));
            return;
        }

        _pipeConnections = count;
    }

    private void UpdatePipeStatus()
    {
        // Канон: IPC-статус показывается не в подвале, а в карточке «О программе» настроек.
        _settingsWindow?.UpdateIpcStatus(_pipe.PipeName, _pipeCommandCount);
    }

    private Task<JsonObject> HandlePipeAsync(JsonObject request, CancellationToken cancellationToken)
        => OnUiAsync(() => ExecutePipeCommand(request));

    private static Task<T> OnUiAsync<T>(Func<T> action)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            return Task.FromResult(action());
        }

        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        Dispatcher.UIThread.Post(() =>
        {
            try
            {
                tcs.TrySetResult(action());
            }
            catch (Exception error)
            {
                tcs.TrySetException(error);
            }
        });
        return tcs.Task;
    }

    private JsonObject ExecutePipeCommand(JsonObject request)
    {
        string cmd = TryString(request, "cmd").Trim().ToLowerInvariant();
        switch (cmd)
        {
            case "ping":
                return new JsonObject
                {
                    ["ok"] = true,
                    ["pong"] = true,
                    ["program"] = ProgramId,
                    ["version"] = AppVersion,
                    ["pid"] = Environment.ProcessId,
                    ["pipe"] = _pipe.FullName,
                };

            case "version":
                return new JsonObject
                {
                    ["ok"] = true,
                    ["program"] = ProgramId,
                    ["version"] = AppVersion,
                    ["pid"] = Environment.ProcessId,
                    ["pipe"] = _pipe.FullName,
                };

            case "state":
            case "info":
                return BuildPipeState();

            case "show":
            case "window":
            {
                var state = BuildPipeState();
                ShowFromPipe();
                state["shown"] = true;
                return state;
            }

            case "set_theme":
            case "theme":
            {
                string theme = Arg(request, "theme", "id", "value");
                if (!ThemeManager.Has(theme))
                {
                    return ErrorState(Loc.Format("msg.unknown_theme_fmt", theme));
                }
                SelectTheme(theme);
                return BuildPipeState();
            }

            case "set_language":
            case "set_lang":
            case "language":
            case "lang":
            {
                string language = Arg(request, "language", "lang", "code", "value").ToLowerInvariant();
                if (!Localizer.Instance.HasLanguage(language))
                {
                    return ErrorState(Loc.Format("msg.unknown_language_fmt", language));
                }
                SelectLanguage(language);
                return BuildPipeState();
            }

            case "set_display":
                return ApplyPipeDisplay(request);

            case "set_options":
                return ApplyPipeOptions(request);

            case "set_demo":
            case "demo":
                return ApplyPipeDemo(request);

            case "set_control":
            case "control":
            {
                string name = Arg(request, "name", "control", "id");
                if (name.Length == 0)
                {
                    return ErrorState(Loc.Format("msg.unknown_control_fmt", name));
                }
                if (!TrySetDemoControl(name, request["value"], out string error))
                {
                    return ErrorState(error);
                }
                return BuildPipeState();
            }

            case "action":
            case "press":
            case "click":
            {
                string action = Arg(request, "name", "action", "button", "value").ToLowerInvariant();
                if (!InvokePipeAction(action, out string error))
                {
                    return ErrorState(error);
                }
                return BuildPipeState();
            }

            // Диагностика без имитации мыши: поднимаем Click тех же кнопок формы настроек.
            case "zoom_step":
            case "zoom_click":
            {
                if (_settingsWindow is not { IsVisible: true })
                    return ErrorState(Loc["msg.unknown_control_fmt"].Replace("{0}", "settings window"));
                string direction = Arg(request, "direction", "dir", "value").ToLowerInvariant();
                string buttonName = direction is "out" or "minus" or "-" or "-1" or "down" or "decrease"
                    ? "ZoomMinusButton"
                    : "ZoomPlusButton";
                if (_settingsWindow.FindControl<Button>(buttonName) is not { } stepButton)
                    return ErrorState(Loc["msg.unknown_control_fmt"].Replace("{0}", buttonName));
                stepButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                return BuildPipeState();
            }

            case "check_update":
            case "check_for_updates":
            {
                // Дублирующей кнопки в настройках больше нет: проверка идёт через ICON-008 шапки,
                // доступный всегда, независимо от открытых вспомогательных окон.
                if (this.FindControl<Button>("HeaderUpdateButton") is not { } updateButton)
                    return ErrorState(Loc["msg.unknown_control_fmt"].Replace("{0}", "HeaderUpdateButton"));
                updateButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                return BuildPipeState();
            }

            case "open_settings":
            case "settings":
            case "settings_window":
            {
                ShowSettings();
                var state = BuildPipeState();
                state["settings_open"] = _settingsWindow is { IsVisible: true };
                return state;
            }

            case "close_settings":
            {
                _settingsWindow?.Close();
                var state = BuildPipeState();
                state["settings_open"] = _settingsWindow is { IsVisible: true };
                return state;
            }

            // Снимок окна самой Avalonia — для живой проверки темы, языка и типографики.
            case "screenshot":
            {
                string target = TryString(request, "window").Trim().ToLowerInvariant();
                Window window = target.StartsWith("settings") && _settingsWindow is { IsVisible: true }
                    ? _settingsWindow
                    : this;
                string output = TryString(request, "path").Trim();
                if (output.Length == 0)
                    output = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "sia-blank-shots", $"sia-blank-{target}-{DateTime.Now:yyyyMMdd-HHmmss-fff}.png");
                output = System.IO.Path.GetFullPath(output);
                int width = (int)Math.Round(window.Bounds.Width);
                int height = (int)Math.Round(window.Bounds.Height);
                if (width <= 0 || height <= 0)
                    return ErrorState("окно ещё не разложено");
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(output)!);
                var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
                bitmap.Render(window.Content as Control ?? window);
                bitmap.Save(output, new PngBitmapEncoderOptions());
                return new JsonObject
                {
                    ["ok"] = true,
                    ["path"] = output,
                    ["width"] = width,
                    ["height"] = height,
                    ["window"] = ReferenceEquals(window, this) ? "main" : "settings",
                    ["version"] = AppVersion,
                    ["font_size"] = RuntimeSettings.Current.FontSize,
                    ["zoom"] = RuntimeSettings.Current.Zoom,
                    ["zoom_scale"] = Math.Round(RuntimeSettings.Current.ZoomScale, 2),
                    ["ui_scale"] = Math.Round(RuntimeSettings.Current.ZoomScale, 2),
                    ["body_font_size"] = RuntimeSettings.Current.BodyFontSize,
                    ["secondary_font_size"] = RuntimeSettings.Current.SecondaryFontSize,
                    ["card_title_font_size"] = RuntimeSettings.Current.CardTitleFontSize,
                    ["main_title_font_size"] = RuntimeSettings.Current.MainTitleFontSize,
                };
            }

            case "scroll_main":
            {
                if (this.FindControl<ScrollViewer>("MainScroll") is not { } scrollViewer)
                    return ErrorState("область прокрутки не найдена");
                int.TryParse(TryString(request, "y"), out int scrollY);
                double max = Math.Max(0, scrollViewer.Extent.Height - scrollViewer.Viewport.Height);
                scrollViewer.Offset = new Vector(0, Math.Clamp(scrollY, 0, max));
                var state = BuildPipeState();
                state["scroll_y"] = Math.Round(scrollViewer.Offset.Y, 2);
                state["extent_height"] = Math.Round(scrollViewer.Extent.Height, 2);
                state["viewport_height"] = Math.Round(scrollViewer.Viewport.Height, 2);
                return state;
            }

            case "scroll_root":
            {
                if (this.FindControl<ScrollViewer>("RootZoomScroll") is not { } outer)
                    return ErrorState("область прокрутки масштабированного окна не найдена");
                double.TryParse(TryString(request, "x"), NumberStyles.Float, CultureInfo.InvariantCulture, out double scrollX);
                double.TryParse(TryString(request, "y"), NumberStyles.Float, CultureInfo.InvariantCulture, out double scrollY);
                double maxX = Math.Max(0, outer.Extent.Width - outer.Viewport.Width);
                double maxY = Math.Max(0, outer.Extent.Height - outer.Viewport.Height);
                outer.Offset = new Vector(Math.Clamp(scrollX, 0, maxX), Math.Clamp(scrollY, 0, maxY));
                var state = BuildPipeState();
                state["root_scroll_x"] = Math.Round(outer.Offset.X, 2);
                state["root_scroll_y"] = Math.Round(outer.Offset.Y, 2);
                state["root_extent_width"] = Math.Round(outer.Extent.Width, 2);
                state["root_extent_height"] = Math.Round(outer.Extent.Height, 2);
                state["root_viewport_width"] = Math.Round(outer.Viewport.Width, 2);
                state["root_viewport_height"] = Math.Round(outer.Viewport.Height, 2);
                return state;
            }

            case "scroll_settings":
            {
                if (_settingsWindow is not { IsVisible: true }) return ErrorState("окно настроек не открыто");
                if (_settingsWindow.FindControl<ScrollViewer>("SettingsScroll") is not { } inner)
                    return ErrorState("область прокрутки настроек не найдена");
                double.TryParse(TryString(request, "y"), NumberStyles.Float, CultureInfo.InvariantCulture, out double scrollY);
                double maxY = Math.Max(0, inner.Extent.Height - inner.Viewport.Height);
                inner.Offset = new Vector(0, Math.Clamp(scrollY, 0, maxY));
                var state = BuildPipeState();
                state["settings_scroll_y"] = Math.Round(inner.Offset.Y, 2);
                state["settings_extent_height"] = Math.Round(inner.Extent.Height, 2);
                state["settings_viewport_height"] = Math.Round(inner.Viewport.Height, 2);
                return state;
            }

            default:
                return new JsonObject
                {
                    ["ok"] = false,
                    ["error"] = Loc.Format("msg.unknown_command_fmt", cmd),
                    ["known"] = new JsonArray(
                        "ping", "version", "state", "info", "show", "window",
                        "set_theme", "set_language", "set_display", "set_options",
                        "set_demo", "set_control", "action", "open_settings", "close_settings", "screenshot", "scroll_main"),
                };
        }
    }

    private void ShowFromPipe()
    {
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }
        if (!IsVisible)
        {
            Show();
        }
        Topmost = true;
        Topmost = false;
        Activate();
        Focus();
    }

    private JsonObject ErrorState(string error)
    {
        var state = BuildPipeState();
        state["ok"] = false;
        state["error"] = error;
        return state;
    }

    private JsonObject ApplyPipeDisplay(JsonObject request)
    {
        JsonNode? fontNode = request["fontSize"] ?? request["font_size"];
        JsonNode? zoomNode = request["zoom"];
        int? font = null;
        double? zoom = null;

        if (fontNode is not null)
        {
            if (!TryNodeInt(fontNode, out int parsedFont))
            {
                return ErrorState(Loc.Format("msg.invalid_value_fmt", "font_size"));
            }
            font = Math.Clamp(parsedFont, 14, 32);
        }
        if (zoomNode is not null)
        {
            if (!TryNodeDouble(zoomNode, out double parsedZoom))
            {
                return ErrorState(Loc.Format("msg.invalid_value_fmt", "zoom"));
            }
            zoom = Math.Clamp(Math.Round(parsedZoom / 0.05) * 0.05, 0.8, 1.4);
        }
        if (font.HasValue || zoom.HasValue)
        {
            RuntimeSettings.Update(state =>
            {
                if (font.HasValue) state.FontSize = font.Value;
                if (zoom.HasValue) state.Zoom = zoom.Value;
            });
        }
        return BuildPipeState();
    }

    private JsonObject ApplyPipeOptions(JsonObject request)
    {
        JsonNode? startNode = request["start_in_tray"] ?? request["startInTray"];
        JsonNode? maxNode = request["open_maximized"] ?? request["openMaximized"];
        bool? start = null;
        bool? max = null;

        if (startNode is not null)
        {
            if (!TryNodeBool(startNode, out bool parsedStart))
            {
                return ErrorState(Loc.Format("msg.invalid_value_fmt", "start_in_tray"));
            }
            start = parsedStart;
        }
        if (maxNode is not null)
        {
            if (!TryNodeBool(maxNode, out bool parsedMax))
            {
                return ErrorState(Loc.Format("msg.invalid_value_fmt", "open_maximized"));
            }
            max = parsedMax;
        }
        if (start.HasValue || max.HasValue)
        {
            RuntimeSettings.Update(state =>
            {
                if (start.HasValue) state.StartInTray = start.Value;
                if (max.HasValue) state.OpenMaximized = max.Value;
            });
        }
        return BuildPipeState();
    }

    private JsonObject ApplyPipeDemo(JsonObject request)
    {
        foreach (var property in request)
        {
            if (property.Key.Equals("cmd", StringComparison.OrdinalIgnoreCase)) continue;
            if (property.Value is JsonObject group && IsDemoGroup(property.Key))
            {
                foreach (var child in group)
                {
                    if (!TrySetDemoControl(child.Key, child.Value, out string childError))
                    {
                        return ErrorState(childError);
                    }
                }
                continue;
            }
            if (!TrySetDemoControl(property.Key, property.Value, out string error))
            {
                return ErrorState(error);
            }
        }
        return BuildPipeState();
    }

    private static bool IsDemoGroup(string name)
    {
        string key = name.Trim().ToLowerInvariant();
        return key is "inputs" or "selects" or "sliders" or "toggles" or "checks" or "demo";
    }

    private bool TrySetDemoControl(string rawName, JsonNode? node, out string error)
    {
        error = "";
        string name = rawName.Trim().ToLowerInvariant();
        switch (name)
        {
            case "icon_size":
            case "iconsize":
            case "size":
                if (!TryNodeInt(node, out int size) || (size != 16 && size != 24 && size != 32 && size != 48))
                {
                    error = Loc.Format("msg.invalid_value_fmt", rawName.Trim());
                    return false;
                }
                _iconSize = size;
                ApplyIconSize();
                SetStatus(Loc.Format("status.click", $"{Loc["size.label"]}: {size} px"));
                return true;

            case "input1":
            case "small_input":
                return SetInputText("SmallInput", node, rawName, out error);
            case "input2":
            case "normal_input":
                return SetInputText("NormalInput", node, rawName, out error);
            case "input3":
            case "large_input":
                return SetInputText("LargeInput", node, rawName, out error);

            case "select1":
            case "select_1":
                return SetSelect("Select1", Select1Options, node, rawName, out error);
            case "select2":
            case "select_2":
                return SetSelect("Select2", Select2Options, node, rawName, out error);
            case "select3":
            case "select_3":
                return SetSelect("Select3", Select3Options, node, rawName, out error);

            case "h1": return SetSlider("H1Slider", node, rawName, out error);
            case "h2": return SetSlider("H2Slider", node, rawName, out error);
            case "h3": return SetSlider("H3Slider", node, rawName, out error);
            case "v1": return SetSlider("V1Slider", node, rawName, out error);
            case "v2": return SetSlider("V2Slider", node, rawName, out error);
            case "v3": return SetSlider("V3Slider", node, rawName, out error);

            case "toggle1": return SetToggle("Toggle1", node, rawName, out error);
            case "toggle2": return SetToggle("Toggle2", node, rawName, out error);
            case "toggle3": return SetToggle("Toggle3", node, rawName, out error);

            case "check1": return SetCheck("Check1", node, rawName, out error);
            case "check2": return SetCheck("Check2", node, rawName, out error);
            case "check3": return SetCheck("Check3", node, rawName, out error);

            case "radio":
                return SetRadio(node, rawName, out error);
            case "radio1":
                return SetRadioExplicit(1, node, out error);
            case "radio2":
                return SetRadioExplicit(2, node, out error);
            case "radio3":
                return SetRadioExplicit(3, node, out error);

            default:
                error = Loc.Format("msg.unknown_control_fmt", rawName.Trim());
                return false;
        }
    }

    private bool SetInputText(string controlName, JsonNode? node, string rawName, out string error)
    {
        error = "";
        if (!TryNodeString(node, out string text))
        {
            error = Loc.Format("msg.invalid_value_fmt", rawName.Trim());
            return false;
        }
        if (this.FindControl<TextBox>(controlName) is { } box)
        {
            box.SetCurrentValue(TextBox.TextProperty, text);
        }
        return true;
    }

    private bool SetSelect(string controlName, ObservableCollection<LocalizedOption> options, JsonNode? node, string rawName, out string error)
    {
        error = "";
        var box = this.FindControl<ComboBox>(controlName);
        if (box is null || options.Count == 0)
        {
            error = Loc.Format("msg.invalid_value_fmt", rawName.Trim());
            return false;
        }

        int index = -1;
        if (TryNodeInt(node, out int numeric))
        {
            if (numeric >= 0 && numeric < options.Count) index = numeric;
        }
        else if (TryNodeString(node, out string key))
        {
            string trimmed = key.Trim();
            for (int i = 0; i < options.Count; i++)
            {
                if (options[i].Key.Equals(trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    index = i;
                    break;
                }
            }
        }

        if (index < 0)
        {
            error = Loc.Format("msg.invalid_value_fmt", rawName.Trim());
            return false;
        }
        box.SelectedIndex = index;
        return true;
    }

    private bool SetSlider(string controlName, JsonNode? node, string rawName, out string error)
    {
        error = "";
        var slider = this.FindControl<Slider>(controlName);
        if (slider is null || !TryNodeDouble(node, out double value))
        {
            error = Loc.Format("msg.invalid_value_fmt", rawName.Trim());
            return false;
        }
        slider.Value = Math.Clamp(value, slider.Minimum, slider.Maximum);
        UpdateValues();
        return true;
    }

    private bool SetToggle(string controlName, JsonNode? node, string rawName, out string error)
    {
        error = "";
        var toggle = this.FindControl<ToggleSwitch>(controlName);
        if (toggle is null || !TryNodeBool(node, out bool value))
        {
            error = Loc.Format("msg.invalid_value_fmt", rawName.Trim());
            return false;
        }
        toggle.IsChecked = value;
        return true;
    }

    private bool SetCheck(string controlName, JsonNode? node, string rawName, out string error)
    {
        error = "";
        var check = this.FindControl<CheckBox>(controlName);
        if (check is null || !TryNodeBool(node, out bool value))
        {
            error = Loc.Format("msg.invalid_value_fmt", rawName.Trim());
            return false;
        }
        check.IsChecked = value;
        return true;
    }

    private bool SetRadio(JsonNode? node, string rawName, out string error)
    {
        error = "";
        int index = -1;
        if (TryNodeInt(node, out int numeric))
        {
            if (numeric >= 0 && numeric <= 2) index = numeric;
        }
        else if (TryNodeString(node, out string id))
        {
            string key = id.Trim().ToLowerInvariant();
            if (key == "radio1") index = 0;
            else if (key == "radio2") index = 1;
            else if (key == "radio3") index = 2;
        }

        if (index < 0)
        {
            error = Loc.Format("msg.invalid_value_fmt", rawName.Trim());
            return false;
        }
        SelectRadioIndex(index);
        return true;
    }

    private bool SetRadioExplicit(int number, JsonNode? node, out string error)
    {
        error = "";
        if (!TryNodeBool(node, out bool value))
        {
            error = Loc.Format("msg.invalid_value_fmt", "radio" + number);
            return false;
        }
        if (value) SelectRadioIndex(number - 1);
        return true;
    }

    private void SelectRadioIndex(int index)
    {
        RadioButton?[] buttons =
        {
            this.FindControl<RadioButton>("Radio1"),
            this.FindControl<RadioButton>("Radio2"),
            this.FindControl<RadioButton>("Radio3"),
        };
        if (index >= 0 && index < buttons.Length && buttons[index] is { } target)
        {
            target.IsChecked = true;
        }
    }

    private bool InvokePipeAction(string action, out string error)
    {
        error = "";
        string? key = action switch
        {
            "apply" => "btn.apply",
            "cancel" => "btn.cancel",
            "small" => "btn.small",
            "normal" => "btn.normal",
            "large" => "btn.large",
            "update" => "header.update_tip",
            _ => null,
        };
        if (key is null)
        {
            error = Loc.Format("msg.unknown_action_fmt", action);
            return false;
        }
        SetStatus(Loc.Format("status.click", Loc[key]));
        return true;
    }

    private JsonObject BuildPipeState()
    {
        string theme = ThemeManager.Current.Id;
        string language = Localizer.Instance.Language;
        var themeIds = new JsonArray();
        foreach (var item in ThemeManager.Themes) themeIds.Add(item.Id);
        var languageIds = new JsonArray();
        foreach (string code in Localizer.Instance.Languages) languageIds.Add(code);
        var updateCandidates = new JsonArray();
        foreach (string candidate in UpdaterLauncher.CandidatePaths()) updateCandidates.Add(candidate);
        var openSettings = _settingsWindow is { IsVisible: true } ? _settingsWindow : null;

        return new JsonObject
        {
            ["ok"] = true,
            ["program"] = ProgramId,
            ["version"] = AppVersion,
            ["pid"] = Environment.ProcessId,
            ["uptime_s"] = Math.Round((DateTime.Now - _startedAt).TotalSeconds, 1),
            ["theme"] = theme,
            ["theme_name"] = ThemeManager.Current.DisplayName,
            ["themes"] = themeIds,
            ["language"] = language,
            ["language_name"] = Loc["lang." + language + "_tip"],
            ["languages"] = languageIds,
            ["font_size"] = RuntimeSettings.Current.FontSize,
            ["zoom"] = RuntimeSettings.Current.Zoom,
            ["zoom_scale"] = Math.Round(RuntimeSettings.Current.ZoomScale, 2),
            ["ui_scale"] = Math.Round(RuntimeSettings.Current.ZoomScale, 2),
            ["body_font_size"] = RuntimeSettings.Current.BodyFontSize,
            ["secondary_font_size"] = RuntimeSettings.Current.SecondaryFontSize,
            ["card_title_font_size"] = RuntimeSettings.Current.CardTitleFontSize,
            ["main_title_font_size"] = RuntimeSettings.Current.MainTitleFontSize,
            ["start_in_tray"] = RuntimeSettings.Current.StartInTray,
            ["open_maximized"] = RuntimeSettings.Current.OpenMaximized,
            ["settings_open"] = _settingsWindow is { IsVisible: true },
            ["settings_zoom_percent"] = (int)Math.Round(RuntimeSettings.Current.ZoomScale * 100),
            ["main_window_x"] = Position.X,
            ["main_window_y"] = Position.Y,
            ["main_window_width"] = Math.Round(Bounds.Width, 2),
            ["main_window_height"] = Math.Round(Bounds.Height, 2),
            ["settings_window_x"] = openSettings?.Position.X ?? 0,
            ["settings_window_y"] = openSettings?.Position.Y ?? 0,
            ["settings_window_width"] = openSettings is null ? 0 : Math.Round(openSettings.Bounds.Width, 2),
            ["settings_window_height"] = openSettings is null ? 0 : Math.Round(openSettings.Bounds.Height, 2),
            ["zoom_minus_enabled"] = openSettings?.FindControl<Button>("ZoomMinusButton")?.IsEnabled ?? false,
            ["zoom_plus_enabled"] = openSettings?.FindControl<Button>("ZoomPlusButton")?.IsEnabled ?? false,
            ["update_status"] = HeaderUpdateStatusText,
            ["update_entry"] = "header:HeaderUpdateButton",
            ["header_update_button_present"] = this.FindControl<Button>("HeaderUpdateButton") is not null,
            ["settings_update_button_present"] = openSettings?.FindControl<Button>("UpdateButton") is not null,
            ["update_candidates"] = updateCandidates,
            ["update_registry_dir"] = UpdaterLauncher.TryReadRegistryPublishDir() ?? "",
            ["update_arguments"] = UpdaterLauncher.BuildArguments(),
            ["status"] = this.FindControl<TextBlock>("StatusText")?.Text ?? "",
            ["demo"] = BuildDemoState(),
            ["actions"] = new JsonArray("apply", "cancel", "small", "normal", "large", "update"),
            ["icon_sizes"] = new JsonArray(16, 24, 32, 48),
            ["pipe"] = new JsonObject
            {
                ["name"] = _pipe.FullName,
                ["listening"] = _pipe.IsListening,
                ["active"] = _pipeActive,
                ["requests"] = _pipeCommandCount,
                ["connections"] = _pipeConnections,
                ["last_command"] = _pipeLastCommand,
            },
        };
    }

    private JsonObject BuildDemoState()
    {
        return new JsonObject
        {
            ["icon_size"] = _iconSize,
            ["inputs"] = new JsonObject
            {
                ["input1"] = this.FindControl<TextBox>("SmallInput")?.Text ?? "",
                ["input2"] = this.FindControl<TextBox>("NormalInput")?.Text ?? "",
                ["input3"] = this.FindControl<TextBox>("LargeInput")?.Text ?? "",
            },
            ["selects"] = new JsonObject
            {
                ["select1"] = SelectState("Select1", Select1Options),
                ["select2"] = SelectState("Select2", Select2Options),
                ["select3"] = SelectState("Select3", Select3Options),
            },
            ["sliders"] = new JsonObject
            {
                ["h1"] = SliderValue("H1Slider"),
                ["h2"] = SliderValue("H2Slider"),
                ["h3"] = SliderValue("H3Slider"),
                ["v1"] = SliderValue("V1Slider"),
                ["v2"] = SliderValue("V2Slider"),
                ["v3"] = SliderValue("V3Slider"),
            },
            ["toggles"] = new JsonObject
            {
                ["toggle1"] = this.FindControl<ToggleSwitch>("Toggle1")?.IsChecked == true,
                ["toggle2"] = this.FindControl<ToggleSwitch>("Toggle2")?.IsChecked == true,
                ["toggle3"] = this.FindControl<ToggleSwitch>("Toggle3")?.IsChecked == true,
            },
            ["checks"] = new JsonObject
            {
                ["check1"] = this.FindControl<CheckBox>("Check1")?.IsChecked == true,
                ["check2"] = this.FindControl<CheckBox>("Check2")?.IsChecked == true,
                ["check3"] = this.FindControl<CheckBox>("Check3")?.IsChecked == true,
            },
            ["radio"] = this.FindControl<RadioButton>("Radio1")?.IsChecked == true ? "radio1"
                : this.FindControl<RadioButton>("Radio2")?.IsChecked == true ? "radio2"
                : this.FindControl<RadioButton>("Radio3")?.IsChecked == true ? "radio3" : "",
        };
    }

    private JsonObject SelectState(string controlName, ObservableCollection<LocalizedOption> options)
    {
        int index = this.FindControl<ComboBox>(controlName)?.SelectedIndex ?? -1;
        bool valid = index >= 0 && index < options.Count;
        return new JsonObject
        {
            ["index"] = index,
            ["key"] = valid ? options[index].Key : "",
            ["text"] = valid ? options[index].Text : "",
        };
    }

    private double SliderValue(string controlName)
    {
        var slider = this.FindControl<Slider>(controlName);
        return slider is null ? 0 : Math.Round(slider.Value, 2);
    }

    private static string Arg(JsonObject request, params string[] keys)
    {
        foreach (string key in keys)
        {
            if (request[key] is JsonValue value && value.TryGetValue<string>(out string? text) && !string.IsNullOrWhiteSpace(text))
            {
                return text.Trim();
            }
        }
        return "";
    }

    private static string TryString(JsonObject request, string key)
    {
        if (request[key] is JsonValue value && value.TryGetValue<string>(out string? text))
        {
            return text;
        }
        if (request[key] is JsonNode node)
        {
            return node.ToString();
        }
        return "";
    }

    private static bool TryNodeInt(JsonNode? node, out int value)
    {
        value = 0;
        if (node is not JsonValue jsonValue) return false;
        if (jsonValue.TryGetValue<int>(out value)) return true;
        if (jsonValue.TryGetValue<double>(out double d) && d == Math.Floor(d) && d >= int.MinValue && d <= int.MaxValue)
        {
            value = (int)d;
            return true;
        }
        if (jsonValue.TryGetValue<string>(out string? text)
            && int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
        {
            return true;
        }
        return false;
    }

    private static bool TryNodeDouble(JsonNode? node, out double value)
    {
        value = 0;
        if (node is not JsonValue jsonValue) return false;
        if (jsonValue.TryGetValue<double>(out value)) return true;
        if (jsonValue.TryGetValue<int>(out int i)) { value = i; return true; }
        if (jsonValue.TryGetValue<string>(out string? text)
            && double.TryParse(text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
        {
            return true;
        }
        return false;
    }

    private static bool TryNodeBool(JsonNode? node, out bool value)
    {
        value = false;
        if (node is not JsonValue jsonValue) return false;
        if (jsonValue.TryGetValue<bool>(out value)) return true;
        if (jsonValue.TryGetValue<int>(out int i) && (i == 0 || i == 1))
        {
            value = i == 1;
            return true;
        }
        if (jsonValue.TryGetValue<string>(out string? text))
        {
            string key = text.Trim().ToLowerInvariant();
            if (key is "true" or "1" or "on") { value = true; return true; }
            if (key is "false" or "0" or "off") { value = false; return true; }
        }
        return false;
    }

    private static bool TryNodeString(JsonNode? node, out string value)
    {
        value = "";
        if (node is not JsonValue jsonValue) return false;
        if (jsonValue.TryGetValue<string>(out string? text)) { value = text; return true; }
        if (jsonValue.TryGetValue<int>(out int i)) { value = i.ToString(CultureInfo.InvariantCulture); return true; }
        if (jsonValue.TryGetValue<double>(out double d)) { value = d.ToString(CultureInfo.InvariantCulture); return true; }
        if (jsonValue.TryGetValue<bool>(out bool b)) { value = b ? "true" : "false"; return true; }
        return false;
    }
}
