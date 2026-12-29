using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain;

namespace OpenModbus.Desktop.Interaction;

/// <summary>What the user typed in one field, and why it was refused.</summary>
internal sealed class InputField : ObservableObject
{
    private readonly Localizer _localizer;
    private readonly string _initial;
    private Func<Texts, string>? _error;

    public InputField(Localizer localizer, string text)
    {
        (_localizer, _initial, Text) = (localizer, text, text);
        localizer.PropertyChanged += (_, _) => OnPropertyChanged(nameof(Error));
    }

    public string Text
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                Accept();
            }
        }
    }

    /// <summary>Whether the text is not the one that the field started with, apart from the spaces around it.</summary>
    public bool IsChanged => Text.Trim() != _initial;

    /// <summary>The whole number typed. No field accepts a negative one, so -1 stands for anything else.</summary>
    public int Number =>
        int.TryParse(Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : -1;

    public string? Error => _error?.Invoke(_localizer.Texts);

    public void Accept() => SetError(null);

    public void Refuse(Func<Texts, string> error) => SetError(error);

    /// <summary>Marks the field when its value was refused, and gives the value or null.</summary>
    public T? Check<T>(Result<T> result, Func<Texts, string> error)
        where T : class
    {
        SetError(result.IsValid ? null : error);
        return result.Value;
    }

    private void SetError(Func<Texts, string>? error)
    {
        _error = error;
        OnPropertyChanged(nameof(Error));
    }
}
