using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using OpenModbus.Desktop.Localization;

namespace OpenModbus.Desktop.Screens.Connections;

/// <summary>What the user typed in one field, and why it was refused.</summary>
internal sealed class InputField : ObservableObject
{
    private readonly Localizer _localizer;
    private Func<Texts, string>? _error;

    public InputField(Localizer localizer, string text)
    {
        (_localizer, Text) = (localizer, text);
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

    /// <summary>The whole number typed. No field accepts a negative one, so -1 stands for anything else.</summary>
    public int Number =>
        int.TryParse(Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : -1;

    public string? Error => _error?.Invoke(_localizer.Texts);

    public void Accept() => SetError(null);

    public void Refuse(Func<Texts, string> error) => SetError(error);

    private void SetError(Func<Texts, string>? error)
    {
        _error = error;
        OnPropertyChanged(nameof(Error));
    }
}
