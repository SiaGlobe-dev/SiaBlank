/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System;
using Avalonia;

namespace SiaBlank.Services;

/// <summary>
/// SiaGlobe.UI.Standard: ползунок «Размер шрифта» задаёт BaseFontSize основного
/// рабочего текста. Остальные роли считаются прямыми множителями от него, а не
/// от старых проектных 16/18/24 px. Zoom к геометрии применяется отдельно.
/// </summary>
public static class UiFontScale
{
    public const double MinBase = 14;
    public const double MaxBase = 32;
    public const double SecondaryFactor = 0.85;
    public const double CardTitleFactor = 1.15;
    public const double MainTitleFactor = 1.30;
    public const double MinSecondary = 14;

    public static double ClampBase(double baseFontSize) => Math.Clamp(baseFontSize, MinBase, MaxBase);
    public static double Body(double baseFontSize) => Math.Round(ClampBase(baseFontSize), 2);
    public static double Secondary(double baseFontSize) => Math.Round(Math.Max(MinSecondary, ClampBase(baseFontSize) * SecondaryFactor), 2);
    public static double CardTitle(double baseFontSize) => Math.Round(ClampBase(baseFontSize) * CardTitleFactor, 2);
    public static double MainTitle(double baseFontSize) => Math.Round(ClampBase(baseFontSize) * MainTitleFactor, 2);

    /// <summary>Обновляет глобальные ресурсы шрифтов. Геометрия от них не зависит.</summary>
    public static void Apply(Application application, double baseFontSize)
    {
        application.Resources["FlFontBody"] = Body(baseFontSize);
        application.Resources["FlFontSecondary"] = Secondary(baseFontSize);
        application.Resources["FlFontCardTitle"] = CardTitle(baseFontSize);
        application.Resources["FlFontMainTitle"] = MainTitle(baseFontSize);
    }
}
