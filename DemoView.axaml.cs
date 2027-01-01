/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System;
using System.Collections.Generic;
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
using SiaGlobe.UI.Kit;
using SiaGlobe.UI.Kit.Settings;
using SiaGlobe.UI.Kit.Theming;
using SiaGlobe.UI.Kit.Windows;

namespace SiaBlank;

public partial class DemoView : UserControl
{
    private const string ProgramId = "SiaBlank";
    private const string DemoLocalPath = @"C:\Users\Demo\Videos\capture.webp";
    private const string DemoAddress = "192.0.2.10:48872";
    private const string DemoNetwork = "MyHomeWiFi";

    private readonly MainWindow _owner;
    private static string AppVersion => Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.1.0";
    private int _iconSize = 48;

    private readonly DateTime _startedAt = DateTime.Now;
    private readonly PipeServer _pipe;
    private readonly DispatcherTimer _pipePulseTimer;
    private int _pipeCommandCount;
    private int _pipeConnections;
    private bool _pipeActive;
    private string _pipeLastCommand = "";
    private readonly TrayLab _trayLab;
    private readonly Dictionary<string, Button> _trayButtons = new();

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

    public DemoView(MainWindow owner)
    {
        AvaloniaXamlLoader.Load(this);
        _owner = owner;
        DataContext = this;
        _trayLab = new TrayLab(Application.Current ?? throw new InvalidOperationException("SiaBlank application is not ready"));
        BuildTrayButtons();
        _trayLab.Changed += RefreshTrayLabUi;
        ApplyIconSize();
        UpdateValues();
        RefreshPrivacySample();
        RefreshLocalizedDemo();
        Localizer.Instance.PropertyChanged += OnLocalizerChanged;
        _owner.Runtime.Changed += OnRuntimeChanged;

        _pipePulseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
        _pipePulseTimer.Tick += (_, _) =>
        {
            _pipePulseTimer.Stop();
            _pipeActive = false;
            UpdatePipeStatus();
        };
        _pipe = new PipeServer(_owner.Runtime.Host.PipeName);
        _pipe.Activity += OnPipeActivity;
        _pipe.ConnectionsChanged += OnPipeConnectionsChanged;
        _pipe.Start(HandlePipeAsync);
        _owner.Closed += OnOwnerClosed;
        UpdatePipeStatus();
    }

    private void OnOwnerClosed(object? sender, EventArgs e)
    {
        Localizer.Instance.PropertyChanged -= OnLocalizerChanged;
        _owner.Runtime.Changed -= OnRuntimeChanged;
        _pipePulseTimer.Stop();
        _pipe.Activity -= OnPipeActivity;
        _pipe.ConnectionsChanged -= OnPipeConnectionsChanged;
        _trayLab.Changed -= RefreshTrayLabUi;
        _trayLab.Dispose();
        _pipe.Dispose();
    }

    private void OnRuntimeChanged() => Dispatcher.UIThread.Post(() =>
    {
        UpdateTypeScaleLabels(_owner.Runtime.State);
        RefreshPrivacySample();
        RefreshOptions();
        UpdatePipeStatus();
    });

    private void OnLocalizerChanged(object? sender, PropertyChangedEventArgs e) => Dispatcher.UIThread.Post(RefreshLocalizedDemo);

    private void RefreshLocalizedDemo()
    {
        UpdateTypeScaleLabels(_owner.Runtime.State);
        RefreshPrivacySample();
        RefreshOptions();
        UpdateValues();
        RefreshTrayLabLabels();
        if (Txt("TrayStatusText") is { } trayStatus)
            trayStatus.Text = _trayLab.ActiveCount == 0 ? Loc["tray.status_idle"] : Loc.Format("tray.status_active_fmt", _trayLab.ActiveCount);
    }

    private void BuildTrayButtons()
    {
        if (this.FindControl<WrapPanel>("TrayButtonsPanel") is not { } panel) return;
        foreach (var variant in TrayLab.Variants)
        {
            var button = new Button
            {
                Tag = variant.Id,
                Padding = new Thickness(12, 7),
                Margin = new Thickness(0, 0, 8, 8),
                MinHeight = 40,
            };
            button.Click += OnTrayVariantClick;
            _trayButtons[variant.Id] = button;
            panel.Children.Add(button);
        }
        RefreshTrayLabLabels();
    }

    private void RefreshTrayLabLabels()
    {
        foreach (var (id, button) in _trayButtons)
        {
            if (TrayLab.Find(id) is not { } variant) continue;
            button.Content = $"{variant.Number:00} · {Loc[$"tray.v{variant.Number:00}"]}";
            button.Classes.Set("primary", _trayLab.IsActive(id));
        }
        if (Btn("TrayClearButton") is { } clear) clear.Content = Loc["tray.clear"];
    }

    private void RefreshTrayLabUi()
    {
        RefreshTrayLabLabels();
        if (Btn("TrayClearButton") is { } clear) clear.IsEnabled = _trayLab.ActiveCount > 0;
        if (Txt("TrayStatusText") is { } status)
            status.Text = _trayLab.LastMessage.Length == 0 ? Loc["tray.status_idle"] : _trayLab.LastMessage;
    }

    private void OnTrayVariantClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string id }) _trayLab.Toggle(id);
    }

    private void OnTrayClearClick(object? sender, RoutedEventArgs e) => _trayLab.ClearAll();

    /// <summary>
    /// Живой пример приватности SiaGlobe.UI.Standard: закрытый глаз в правой части шапки
    /// скрывает локальный путь, адрес и имя сети; открытый временно показывает их.
    /// </summary>
    private void RefreshPrivacySample()
    {
        bool hidden = _owner.PrivacyHidden;
        if (Txt("PrivacyPathText") is { } path) path.Text = hidden ? Loc["privacy.path_hidden"] : DemoLocalPath;
        if (Txt("PrivacyAddressText") is { } address) address.Text = hidden ? Loc["privacy.address_hidden"] : DemoAddress;
        if (Txt("PrivacyNetworkText") is { } network) network.Text = hidden ? Loc["privacy.network_hidden"] : DemoNetwork;
    }

    private void RefreshOptions()
    {
        foreach (var option in Select1Options) option.Refresh();
        foreach (var option in Select2Options) option.Refresh();
        foreach (var option in Select3Options) option.Refresh();
    }

    private void UpdateTypeScaleLabels(SiaUiState settings)
    {
        static string Px(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
        if (Txt("TypeSampleSecondary") is { } secondary)
            secondary.Text = Loc.Format("typescale.sample_secondary_fmt", Px(SiaFontRoles.Secondary(settings.FontSize)));
        if (Txt("TypeSampleBody") is { } body)
            body.Text = Loc.Format("typescale.sample_body_fmt", Px(SiaFontRoles.Body(settings.FontSize)));
        if (Txt("TypeSampleCardTitle") is { } cardTitle)
            cardTitle.Text = Loc.Format("typescale.sample_card_fmt", Px(SiaFontRoles.CardTitle(settings.FontSize)));
        if (Txt("TypeSampleMainTitle") is { } mainTitle)
            mainTitle.Text = Loc.Format("typescale.sample_main_fmt", Px(SiaFontRoles.MainTitle(settings.FontSize)));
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
    private void SetStatus(string text)
    {
        ShowStatus(text);
        _owner.SetStatus(text);
    }

    public void ShowStatus(string text)
    {
        if (this.FindControl<TextBlock>("StatusText") is { } status) status.Text = text;
    }

    private Button? Btn(string name) => this.FindControl<Button>(name);
    private TextBlock? Txt(string name) => this.FindControl<TextBlock>(name);
    private Slider? Sld(string name) => this.FindControl<Slider>(name);
    private Path? Ico(string name) => this.FindControl<Path>(name);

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

    public int CommandCount => _pipeCommandCount;

    private void UpdatePipeStatus() { }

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
                var spec = SiaThemeRuntime.Find(theme);
                if (spec is null || !_owner.Runtime.Descriptor.Themes.Ordered.Contains(spec.Id, StringComparer.Ordinal))
                {
                    return ErrorState(Loc.Format("msg.unknown_theme_fmt", theme));
                }
                _owner.SelectTheme(spec.Id);
                return BuildPipeState();
            }

            case "set_language":
            case "set_lang":
            case "language":
            case "lang":
            {
                string language = Arg(request, "language", "lang", "code", "value").ToLowerInvariant();
                if (!_owner.Runtime.Descriptor.Languages.Ordered.Contains(language, StringComparer.Ordinal))
                {
                    return ErrorState(Loc.Format("msg.unknown_language_fmt", language));
                }
                _owner.SelectLanguage(language);
                return BuildPipeState();
            }

            case "set_display":
                return ApplyPipeDisplay(request);

            case "privacy_toggle":
            {
                _owner.PrivacyToggle.SetShown(!_owner.PrivacyToggle.IsShown);
                return BuildPipeState();
            }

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

            case "tray_toggle":
            case "tray_press":
            case "tray_add":
            {
                string id = Arg(request, "id", "name", "value").Trim();
                if (id.Length == 0 || TrayLab.Find(id) is null)
                    return ErrorState(Loc.Format("tray.unknown_fmt", id));
                _trayLab.Toggle(id);
                return BuildPipeState();
            }

            case "tray_clear":
            case "tray_clear_all":
                _trayLab.ClearAll();
                return BuildPipeState();

            // Диагностика без имитации мыши: поднимаем Click тех же кнопок формы настроек.
            case "zoom_step":
            case "zoom_click":
            {
                var openForZoom = _owner.CurrentSettingsWindow;
                if (openForZoom is not { IsVisible: true })
                    return ErrorState(Loc["msg.unknown_control_fmt"].Replace("{0}", "settings window"));
                string direction = Arg(request, "direction", "dir", "value").ToLowerInvariant();
                bool minus = direction is "out" or "minus" or "-" or "-1" or "down" or "decrease";
                Button? stepButton = minus ? openForZoom.ZoomMinusButton : openForZoom.ZoomPlusButton;
                if (stepButton is null)
                    return ErrorState(Loc["msg.unknown_control_fmt"].Replace("{0}", "zoom step"));
                stepButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                return BuildPipeState();
            }

            case "check_update":
            case "check_for_updates":
            {
                // Единственный вход — иконка действия updates.check в шапке SiaShellWindow (ядра).
                _owner.InvokeCommand(SiaGlobe.UI.Kit.Contracts.SiaBuiltInCommands.UpdatesCheck);
                return BuildPipeState();
            }

            case "open_settings":
            case "settings":
            case "settings_window":
            {
                _owner.ShowSettings();
                var state = BuildPipeState();
                state["settings_open"] = _owner.CurrentSettingsWindow is { IsVisible: true };
                return state;
            }

            case "close_settings":
            {
                _owner.CurrentSettingsWindow?.Close();
                var state = BuildPipeState();
                state["settings_open"] = _owner.CurrentSettingsWindow is { IsVisible: true };
                return state;
            }

            // Снимок окна самой Avalonia — для живой проверки темы, языка и типографики.
            case "screenshot":
            {
                string target = TryString(request, "window").Trim().ToLowerInvariant();
                Window window = target.StartsWith("settings") && _owner.CurrentSettingsWindow is { IsVisible: true } openShot
                    ? openShot
                    : _owner;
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
                    ["window"] = ReferenceEquals(window, _owner) ? "main" : "settings",
                    ["version"] = AppVersion,
                    ["font_size"] = _owner.Runtime.State.FontSize,
                    ["zoom"] = _owner.Runtime.State.Zoom,
                    ["zoom_scale"] = Math.Round(_owner.Runtime.State.ZoomScale, 2),
                    ["ui_scale"] = Math.Round(_owner.Runtime.State.ZoomScale, 2),
                    ["body_font_size"] = SiaFontRoles.Body(_owner.Runtime.State.FontSize),
                    ["secondary_font_size"] = SiaFontRoles.Secondary(_owner.Runtime.State.FontSize),
                    ["card_title_font_size"] = SiaFontRoles.CardTitle(_owner.Runtime.State.FontSize),
                    ["main_title_font_size"] = SiaFontRoles.MainTitle(_owner.Runtime.State.FontSize),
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
                if (_owner.RootScrollViewer is not { } outer)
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
                var openScroll = _owner.CurrentSettingsWindow;
                if (openScroll is not { IsVisible: true }) return ErrorState("окно настроек не открыто");
                if (openScroll.SettingsScrollViewer is not { } inner)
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
        if (_owner.WindowState == Avalonia.Controls.WindowState.Minimized)
        {
            _owner.WindowState = Avalonia.Controls.WindowState.Normal;
        }
        if (!_owner.IsVisible)
        {
            _owner.Show();
        }
        _owner.Topmost = true;
        _owner.Topmost = false;
        _owner.Activate();
        _owner.Focus();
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
        if (font.HasValue) _owner.Runtime.SetBaseFontSize(font.Value);
        if (zoom.HasValue)
        {
            double snapped = Math.Round(zoom.Value / 0.05) * 0.05;
            _owner.Runtime.SetZoom(snapped);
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
        if (start.HasValue) _owner.Runtime.SetStartInTray(start.Value);
        if (max.HasValue) _owner.Runtime.SetOpenMaximized(max.Value);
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
        var runtime = _owner.Runtime;
        var state = runtime.State;
        string theme = SiaThemeRuntime.Current.Id;
        string language = Localizer.Instance.Language;
        var themeIds = new JsonArray();
        foreach (string item in runtime.Descriptor.Themes.Ordered) themeIds.Add(item);
        var languageIds = new JsonArray();
        foreach (string code in runtime.Descriptor.Languages.Ordered) languageIds.Add(code);
        var updateCandidates = new JsonArray();
        foreach (string candidate in UpdaterLauncher.CandidatePaths()) updateCandidates.Add(candidate);
        var openSettings = _owner.CurrentSettingsWindow;
        bool settingsOpen = openSettings is { IsVisible: true };

        return new JsonObject
        {
            ["ok"] = true,
            ["program"] = ProgramId,
            ["version"] = AppVersion,
            ["pid"] = Environment.ProcessId,
            ["uptime_s"] = Math.Round((DateTime.Now - _startedAt).TotalSeconds, 1),
            ["ui_core"] = "SiaGlobe.UI.Kit",
            ["ui_manifest_sha256"] = runtime.Descriptor.NormalizedHash,
            ["theme"] = theme,
            ["theme_name"] = SiaThemeRuntime.Current.DisplayName,
            ["themes"] = themeIds,
            ["theme_picker"] = _owner.ThemePickerMode,
            ["theme_list_present"] = _owner.ThemeListControl is not null,
            ["language"] = language,
            ["language_name"] = Loc["lang." + language + "_tip"],
            ["languages"] = languageIds,
            ["language_picker"] = _owner.LanguagePickerMode,
            ["language_list_present"] = _owner.LanguageListControl is not null,
            ["font_size"] = state.FontSize,
            ["zoom"] = state.Zoom,
            ["zoom_scale"] = Math.Round(state.ZoomScale, 2),
            ["ui_scale"] = Math.Round(state.ZoomScale, 2),
            ["body_font_size"] = SiaFontRoles.Body(state.FontSize),
            ["secondary_font_size"] = SiaFontRoles.Secondary(state.FontSize),
            ["card_title_font_size"] = SiaFontRoles.CardTitle(state.FontSize),
            ["main_title_font_size"] = SiaFontRoles.MainTitle(state.FontSize),
            ["start_in_tray"] = state.StartInTray,
            ["open_maximized"] = state.OpenMaximized,
            ["settings_open"] = settingsOpen,
            ["settings_zoom_percent"] = (int)Math.Round(state.ZoomScale * 100),
            ["main_window_x"] = _owner.Position.X,
            ["main_window_y"] = _owner.Position.Y,
            ["main_window_width"] = Math.Round(_owner.Bounds.Width, 2),
            ["main_window_height"] = Math.Round(_owner.Bounds.Height, 2),
            ["settings_window_x"] = settingsOpen ? openSettings!.Position.X : 0,
            ["settings_window_y"] = settingsOpen ? openSettings!.Position.Y : 0,
            ["settings_window_width"] = settingsOpen ? Math.Round(openSettings!.Bounds.Width, 2) : 0,
            ["settings_window_height"] = settingsOpen ? Math.Round(openSettings!.Bounds.Height, 2) : 0,
            ["zoom_minus_enabled"] = openSettings?.ZoomMinusButton?.IsEnabled ?? false,
            ["zoom_plus_enabled"] = openSettings?.ZoomPlusButton?.IsEnabled ?? false,
            ["font_slider_present"] = openSettings?.FontSlider is not null,
            ["settings_general_visible"] = openSettings is not null && runtime.Descriptor.Settings.GeneralItems.Count > 0,
            ["show_sensitive"] = _owner.PrivacyToggle.IsShown,
            ["show_sensitive_default"] = false,
            ["privacy_option_id"] = "showSensitive",
            ["privacy_button_present"] = _owner.PrivacyToggle is not null,
            ["privacy_icon"] = _owner.PrivacyHidden ? "ICON-004-1" : "ICON-004-2",
            ["privacy_tooltip"] = Loc[_owner.PrivacyHidden ? "header.privacy_show_tip" : "header.privacy_hide_tip"],
            ["privacy_sample"] = new JsonObject
            {
                ["path"] = _owner.PrivacyHidden ? Loc["privacy.path_hidden"] : DemoLocalPath,
                ["address"] = _owner.PrivacyHidden ? Loc["privacy.address_hidden"] : DemoAddress,
                ["network"] = _owner.PrivacyHidden ? Loc["privacy.network_hidden"] : DemoNetwork,
            },
            ["update_status"] = _owner.StatusText,
            ["update_entry"] = "header:" + (_owner.UpdateActionButton?.Name ?? "UpdateAction"),
            ["header_update_button_present"] = _owner.UpdateActionButton is not null,
            ["settings_update_button_present"] = false,
            ["update_candidates"] = updateCandidates,
            ["update_registry_dir"] = UpdaterLauncher.TryReadRegistryPublishDir() ?? "",
            ["update_arguments"] = UpdaterLauncher.BuildArguments(),
            ["status"] = _owner.StatusText,
            ["demo"] = BuildDemoState(),
            ["actions"] = new JsonArray("apply", "cancel", "small", "normal", "large", "update"),
            ["icon_sizes"] = new JsonArray(16, 24, 32, 48),
            ["tray_lab"] = BuildTrayLabState(),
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

    private JsonObject BuildTrayLabState()
    {
        var ids = new JsonArray();
        foreach (string id in _trayLab.ActiveIds) ids.Add(id);
        return new JsonObject
        {
            ["active_count"] = _trayLab.ActiveCount,
            ["active_ids"] = ids,
            ["last_message"] = _trayLab.LastMessage,
            ["status_text"] = Txt("TrayStatusText")?.Text ?? "",
            ["variant_count"] = TrayLab.Variants.Count,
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
