/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System;
using SiaGlobe.UI.Kit;
using SiaGlobe.UI.Kit.Controls;
using SiaGlobe.UI.Kit.Contracts;
using SiaGlobe.UI.Kit.Windows;

namespace SiaBlank;

/// <summary>Тонкий host SiaBlank: вся оболочка, шапка и подвал созданы SiaGlobe.UI.Kit из ui.manifest.json.</summary>
public sealed class MainWindow : SiaShellWindow
{
    private readonly DemoView _demo;
    private readonly SiaPrivacyToggle _privacyToggle;

    public MainWindow(SiaUiRuntime runtime, BlankProgramHost host) : base(runtime)
    {
        // Глазик приватности по умолчанию — справа в верхней панели, как в SiaTaskRun.
        _privacyToggle = new SiaPrivacyToggle(runtime);
        _demo = new DemoView(this);
        Body = _demo;
        SetHeaderRight(_privacyToggle);
        host.CommandCountProvider = () => _demo.CommandCount;
        StatusChanged += text => _demo.ShowStatus(text);
        Opened += (_, _) =>
        {
            if (Runtime.State.OpenMaximized) WindowState = Avalonia.Controls.WindowState.Maximized;
        };
    }

    public bool PrivacyHidden => _privacyToggle.IsHidden;
    public SiaPrivacyToggle PrivacyToggle => _privacyToggle;
    internal void ShowUpdateWarning(string title, string message)
        => _ = UpdateWarningDialog.ShowAsync(this, Runtime, title, message, Services.Localizer.Instance["settings.update_ok"]);
    public void CheckUpdatesFromHeader() => InvokeCommand(SiaBuiltInCommands.UpdatesCheck);
}
