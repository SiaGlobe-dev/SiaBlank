/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using SiaBlank.Services;

namespace SiaBlank;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            RuntimeSettings.Load();
            UiFontScale.Apply(this, RuntimeSettings.Current.FontSize);
            Localizer.Instance.Initialize(System.IO.Path.Combine(System.AppContext.BaseDirectory, "lang"));
            Localizer.Instance.SetLanguage(RuntimeSettings.Current.Language, persist: false);
            ThemeManager.Initialize(System.IO.Path.Combine(System.AppContext.BaseDirectory, "themes"));
            ThemeManager.Apply(RuntimeSettings.Current.Theme, persist: false);
            var main = new MainWindow();
            desktop.MainWindow = main;
            if (Array.Exists(Environment.GetCommandLineArgs(), argument => argument.Equals("--settings", StringComparison.OrdinalIgnoreCase)))
            {
                main.Opened += (_, _) => Dispatcher.UIThread.Post(main.ShowSettings, DispatcherPriority.Background);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }
}
