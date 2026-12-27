/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System;
using SiaGlobe.UI.Kit;
using SiaGlobe.UI.Kit.Contracts;
using SiaGlobe.UI.Kit.Windows;

namespace SiaBlank;

/// <summary>Тонкий host SiaBlank: вся оболочка, шапка и подвал созданы SiaGlobe.UI.Kit из ui.manifest.json.</summary>
public sealed class MainWindow : SiaShellWindow
{
    private readonly DemoView _demo;

    public MainWindow(SiaUiRuntime runtime, BlankProgramHost host) : base(runtime)
    {
        _demo = new DemoView(this);
        Body = _demo;
        host.CommandCountProvider = () => _demo.CommandCount;
        StatusChanged += text => _demo.ShowStatus(text);
        Opened += (_, _) =>
        {
            if (Runtime.State.OpenMaximized) WindowState = Avalonia.Controls.WindowState.Maximized;
        };
    }

    public void CheckUpdatesFromHeader() => InvokeCommand(SiaBuiltInCommands.UpdatesCheck);
}
