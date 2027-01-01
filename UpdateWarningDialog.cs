/* MIT License · Copyright (c) 2026 Elena Me · SiaGlobe (SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using SiaGlobe.UI.Kit;
using SiaGlobe.UI.Kit.Theming;
using SiaGlobe.UI.Kit.Windows;

namespace SiaBlank;

public sealed class UpdateWarningDialog : SiaFrameWindow
{
    private readonly SiaThemeSpec _theme;

    private UpdateWarningDialog(SiaUiRuntime runtime, string title, string message, string acceptText) : base(runtime, false)
    {
        _theme = SiaThemeRuntime.Resolve(runtime.State.ThemeId);
        Title = title;
        AutomationProperties.SetAutomationId(this, "SiaBlankUpdateWarningDialog");
        Width = 680; Height = 330; MinWidth = 600; MinHeight = 270;
        CanResize = false; ShowInTaskbar = false; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetHeaderLiteral(title, "");
        var stack = new StackPanel { Spacing = 12 };
        stack.Children.Add(new TextBlock
        {
            Text = title, FontSize = 19, FontWeight = FontWeight.Bold,
            Foreground = Brush(_theme.Text), TextWrapping = TextWrapping.Wrap
        });
        stack.Children.Add(new TextBlock
        {
            Text = message, FontSize = 14, Foreground = Brush(_theme.Muted),
            TextWrapping = TextWrapping.Wrap, LineHeight = 21
        });
        var accept = new Button
        {
            Content = acceptText, MinWidth = 120, Padding = new Thickness(14, 8),
            FontSize = 14, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 16, 0, 0), IsDefault = true
        };
        AutomationProperties.SetAutomationId(accept, "UpdateWarningAcceptButton");
        AutomationProperties.SetName(accept, acceptText);
        accept.Click += (_, _) => Close();
        stack.Children.Add(accept);
        Body = new Border { Background = Brush(_theme.Panel), Padding = new Thickness(24, 18, 24, 22), Child = stack };
        Opened += (_, _) => accept.Focus();
    }

    private static IBrush Brush(string hex) => new SolidColorBrush(Color.Parse(hex));

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { e.Handled = true; Close(); return; }
        base.OnKeyDown(e);
    }

    public static Task ShowAsync(Window owner, SiaUiRuntime runtime, string title, string message, string acceptText)
        => new UpdateWarningDialog(runtime, title, message, acceptText).ShowDialog(owner);
}
