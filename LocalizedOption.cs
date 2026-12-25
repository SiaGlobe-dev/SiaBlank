/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System.ComponentModel;
using SiaBlank.Services;

namespace SiaBlank;

/// <summary>
/// Стабильный элемент списка: ключ словаря не меняется, меняется только подпись.
/// Так живое переключение языка не сбрасывает SelectedIndex у ComboBox.
/// </summary>
public sealed class LocalizedOption : INotifyPropertyChanged
{
    public LocalizedOption(string key)
    {
        Key = key;
        _text = Localizer.Instance[key];
    }

    public string Key { get; }
    private string _text;
    public string Text => _text;

    public event PropertyChangedEventHandler? PropertyChanged;

    public void Refresh()
    {
        string next = Localizer.Instance[Key];
        if (next == _text)
        {
            return;
        }
        _text = next;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Text)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }

    public override string ToString() => _text;
}
