using CommunityToolkit.Mvvm.ComponentModel;

namespace OpenModbus.Desktop.Localization;

/// <summary>The language in use. Views and messages follow it while the application runs.</summary>
internal sealed class Localizer : ObservableObject
{
    public Texts Texts { get; } = new EnglishTexts();
}
