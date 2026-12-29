using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using OpenModbus.Application.Configuration;

namespace OpenModbus.Desktop.Localization;

/// <summary>The language in use. Views and messages follow it while the application runs.</summary>
internal sealed partial class Localizer(Language language) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Texts))]
    public partial Language Language { get; set; } = language;

    public Texts Texts => Language == Language.BrazilianPortuguese ? _portuguese : _english;

    private static readonly Texts _portuguese = new PortugueseTexts();
    private static readonly Texts _english = new EnglishTexts();

    /// <summary>Portuguese where the system uses it, English anywhere else.</summary>
    public static Language LanguageOf(CultureInfo culture) =>
        culture.TwoLetterISOLanguageName == "pt" ? Language.BrazilianPortuguese : Language.English;
}
