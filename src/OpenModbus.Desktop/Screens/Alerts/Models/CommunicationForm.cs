using CommunityToolkit.Mvvm.ComponentModel;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Alerts;

namespace OpenModbus.Desktop.Screens.Alerts;

/// <summary>What is chosen about the communication alert.</summary>
internal sealed partial class CommunicationForm : ObservableObject
{
    private readonly Localizer _localizer;
    private readonly CommunicationAlert _stored;
    private readonly string _initial;

    public CommunicationForm(Localizer localizer, CommunicationAlert stored)
    {
        (_localizer, _stored) = (localizer, stored);
        News = [.. Enum.GetValues<CommunicationNews>().Select(news => new LocalizedOption<CommunicationNews>(news, localizer, texts => texts.NewsName(news)))];
        SelectedNews = News.Single(option => option.Value == stored.News);
        Times = new(localizer, stored.Timing, isCommunication: true);
        _initial = Typed;
        localizer.PropertyChanged += (_, _) => OnPropertyChanged(nameof(Texts));
    }

    public Texts Texts => _localizer.Texts;

    public IReadOnlyList<LocalizedOption<CommunicationNews>> News { get; }

    [ObservableProperty]
    public partial LocalizedOption<CommunicationNews> SelectedNews { get; set; }

    public TimesForm Times { get; }

    /// <summary>Whether something typed would be lost with the form.</summary>
    public bool IsChanged => Typed != _initial;

    private string Typed => $"{SelectedNews.Value}|{Times.Typed}";

    /// <summary>The alert as it is chosen, or null after marking every wrong field.</summary>
    public CommunicationAlert? Create() => Times.Create() is { } timing ? _stored with { News = SelectedNews.Value, Timing = timing } : null;
}
