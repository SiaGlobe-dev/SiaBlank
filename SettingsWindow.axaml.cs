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
/// «Отображение» → «Ярлык и трей» → «О программе». Язык, тема и запуск SiaUpdater (ICON-008) —
/// только в шапке главного окна, в настройках дублей нет.
/// </summary>
public partial class SettingsWindow : Window
{
    private readonly MainWindow _owner;
    private bool _loading = true;
    private const double SettingsWidthRatio = 0.85;
    private const double SettingsHeightRatio = 0.85;
    private const double MaxWidthOfOwner = 0.90;
    private const double MaxHeightOfOwner = 0.88;
    private const double MinimumWidth = 880;
    private const double MinimumHeight = 560;

    public Localizer Loc => Localizer.Instance;
    public SettingsWindow(MainWindow owner)
    {
        // Avalonia 12 NameGenerator сам создаёт поля x:Name и заполняет их здесь.
        // Ручные свойства с теми же именами давали CS0102 при пересборке из RELEASE-STORE.
        InitializeComponent();
        DataContext = this;
        _owner = owner;
        Owner = owner;
        var titleBar = this.FindControl<Border>("TitleBar");
        if (titleBar is not null) WindowChrome.AttachDrag(this, titleBar);

        var cfg = RuntimeSettings.Current;
        string version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.1.0";
        this.FindControl<TextBlock>("AboutVersionText")!.Text = $"v{version} · {UpdaterLauncher.BuildMode}";
        UpdateIpcStatus(_owner.IpcPipeName, _owner.IpcCommandCount);
        FontSlider.Value = cfg.FontSize;
        StartInTrayCheck.IsChecked = cfg.StartInTray;
        OpenMaximizedCheck.IsChecked = cfg.OpenMaximized;
        UpdateLabels();

        FontSlider.ValueChanged += (_, _) => OnFontSizeChanged();
        StartInTrayCheck.PropertyChanged += (_, e) => { if (e.Property == ToggleButton.IsCheckedProperty && !_loading) OnOptionChanged(); };
        OpenMaximizedCheck.PropertyChanged += (_, e) => { if (e.Property == ToggleButton.IsCheckedProperty && !_loading) OnOptionChanged(); };
        PropertyChanged += (_, e) =>
        {
            if (e.Property != WindowStateProperty) return;
            if (this.FindControl<TextBlock>("SettingsMaximizeGlyph") is not null)
                SettingsMaximizeGlyph.Text = WindowState == WindowState.Maximized ? "❐" : "□";
            if (WindowState == WindowState.Normal) Dispatcher.UIThread.Post(ApplyScale);
        };
        RuntimeSettings.Changed += OnRuntimeSettingsChanged;
        Localizer.Instance.PropertyChanged += OnLocalizerChanged;
        Closed += (_, _) =>
        {
            RuntimeSettings.Changed -= OnRuntimeSettingsChanged;
            Localizer.Instance.PropertyChanged -= OnLocalizerChanged;
        };
        Opened += (_, _) => ApplyScale();
        _loading = false;
        ApplyScale();
    }

    private void OnRuntimeSettingsChanged() => Dispatcher.UIThread.Post(() =>
    {
        SyncControlsFromRuntime();
        UpdateLabels();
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
        UpdateIpcStatus(_owner.IpcPipeName, _owner.IpcCommandCount);
        UpdateLabels();
    });

    /// <summary>Строка именованного канала в карточке «О программе»; счётчик живёт вместе с PipeServer.</summary>
    public void UpdateIpcStatus(string pipeName, int commandCount)
    {
        if (this.FindControl<TextBlock>("SettingsIpcStatusText") is { } status)
            status.Text = Loc.Format("settings.ipc_status_fmt", pipeName, commandCount);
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
        // Zoom отдельно масштабирует содержимое формы; внешний размер окна задаёт пропорция к Owner.
        if (Application.Current is { } application) UiFontScale.Apply(application, RuntimeSettings.Current.FontSize);
        double scale = RuntimeSettings.Current.ZoomScale;
        var host = this.FindControl<LayoutTransformControl>("SettingsScaleHost");
        if (host is not null)
            host.LayoutTransform = Math.Abs(scale - 1.0) < 0.001 ? null : new ScaleTransform(scale, scale);
        if (WindowState != WindowState.Normal || _loading) return;

        var (targetWidth, targetHeight) = GetProportionalSize();
        if (targetWidth <= 0 || targetHeight <= 0) return;
        if (Math.Abs(targetWidth - Width) > 0.5) Width = targetWidth;
        if (Math.Abs(targetHeight - Height) > 0.5) Height = targetHeight;
        if (IsVisible) CenterOnOwner(targetWidth, targetHeight);
    }

    /// <summary>
    /// SiaGlobe.UI.Standard: широкое немодальное окно настроек повторяет пропорции
    /// главного окна — ~85 % по ширине и высоте, не менее 880 px по ширине и не более 90 %/88 %.
    /// Размер не привязан к старой фиксированной форме 940×860 и не растягивается на весь экран.
    /// </summary>
    private (double TargetWidth, double TargetHeight) GetProportionalSize()
    {
        double parentWidth = _owner.WindowState == WindowState.Normal && _owner.Width > 0
            ? _owner.Width
            : _owner.Bounds.Width;
        double parentHeight = _owner.WindowState == WindowState.Normal && _owner.Height > 0
            ? _owner.Height
            : _owner.Bounds.Height;
        if (parentWidth <= 0 || parentHeight <= 0) return (Width, Height);
        double targetWidth = Math.Min(Math.Max(parentWidth * SettingsWidthRatio, Math.Max(MinWidth, MinimumWidth)),
                                      parentWidth * MaxWidthOfOwner);
        double targetHeight = Math.Min(Math.Max(parentHeight * SettingsHeightRatio, Math.Max(MinHeight, MinimumHeight)),
                                       parentHeight * MaxHeightOfOwner);
        return (targetWidth, targetHeight);
    }

    private void CenterOnOwner(double targetWidth, double targetHeight)
    {
        var screen = Screens.ScreenFromWindow(_owner) ?? Screens.ScreenFromWindow(this) ?? Screens.Primary ?? Screens.All.FirstOrDefault();
        double scaling = screen?.Scaling is > 0 ? screen.Scaling : 1.0;
        // Внешние границы обеих форм берём в физических пикселях через PointToScreen:
        // у SettingWindow WindowDecorations=None, поэтому её размер совпадает с клиентским.
        PixelPoint parentTopLeft = _owner.PointToScreen(new Point(0, 0));
        PixelPoint parentBottomRight = _owner.PointToScreen(new Point(_owner.Bounds.Width, _owner.Bounds.Height));
        int ownerLeft = Math.Min(parentTopLeft.X, parentBottomRight.X);
        int ownerRight = Math.Max(parentTopLeft.X, parentBottomRight.X);
        int ownerTop = Math.Min(parentTopLeft.Y, parentBottomRight.Y);
        int ownerBottom = Math.Max(parentTopLeft.Y, parentBottomRight.Y);
        if (ownerRight <= ownerLeft || ownerBottom <= ownerTop) return;

        // Жёсткое правило: форма обязана целиком лежать и в родителе, и в рабочей области экрана.
        int allowedLeft = ownerLeft, allowedRight = ownerRight, allowedTop = ownerTop, allowedBottom = ownerBottom;
        if (screen is not null)
        {
            PixelRect work = screen.WorkingArea;
            allowedLeft = Math.Max(allowedLeft, work.X);
            allowedTop = Math.Max(allowedTop, work.Y);
            allowedRight = Math.Min(allowedRight, work.X + work.Width);
            allowedBottom = Math.Min(allowedBottom, work.Y + work.Height);
        }
        if (allowedRight <= allowedLeft || allowedBottom <= allowedTop) return;

        int targetW = (int)Math.Round(targetWidth * scaling);
        int targetH = (int)Math.Round(targetHeight * scaling);
        int availableW = allowedRight - allowedLeft;
        int availableH = allowedBottom - allowedTop;
        if (targetW > availableW || targetH > availableH)
        {
            // На маленьком экране/окне Owner ужимаем содержимое ровно на дефицит места.
            double fittedWidth = Math.Floor(availableW / scaling * 100.0) / 100.0;
            double fittedHeight = Math.Floor(availableH / scaling * 100.0) / 100.0;
            if (fittedWidth >= 320 && fittedWidth < targetWidth - 0.01)
            {
                MinWidth = Math.Min(MinWidth, fittedWidth);
                Width = targetWidth = fittedWidth;
                targetW = (int)Math.Round(targetWidth * scaling);
            }
            if (fittedHeight >= 240 && fittedHeight < targetHeight - 0.01)
            {
                MinHeight = Math.Min(MinHeight, fittedHeight);
                Height = targetHeight = fittedHeight;
                targetH = (int)Math.Round(targetHeight * scaling);
            }
        }

        int centerX = ownerLeft + (ownerRight - ownerLeft) / 2;
        int centerY = ownerTop + (ownerBottom - ownerTop) / 2;
        int left = Math.Clamp((int)Math.Round(centerX - targetW / 2.0), allowedLeft, Math.Max(allowedLeft, allowedRight - targetW));
        int top = Math.Clamp((int)Math.Round(centerY - targetH / 2.0), allowedTop, Math.Max(allowedTop, allowedBottom - targetH));
        Position = new PixelPoint(left, top);
    }

    private void OnMinimizeClick(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void OnMaximizeClick(object? sender, RoutedEventArgs e) => WindowChrome.ToggleMaximize(this);
    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
    private void OnOpenSiteClick(object? sender, RoutedEventArgs e) => OpenUrl("https://siaplc.ru");
    private void OnOpenAuthorClick(object? sender, RoutedEventArgs e) => OpenUrl("https://vk.ru");

    private static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch { /* ссылка не критична для работы */ }
    }
}
