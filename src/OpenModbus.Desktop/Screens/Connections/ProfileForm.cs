using OpenModbus.Desktop.Localization;
using OpenModbus.Domain;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Desktop.Screens.Connections;

/// <summary>What is typed about a profile, and the stored profile that it came from.</summary>
internal sealed class ProfileForm(Localizer localizer)
{
    public InputField Name { get; } = new(localizer, "");

    public InputField Host { get; } = new(localizer, "");

    public InputField Port { get; } = new(localizer, "");

    public InputField Unit { get; } = new(localizer, "");

    public InputField Timeout { get; } = new(localizer, "");

    /// <summary>The stored profile on the form, or null while it holds a new one.</summary>
    public ConnectionProfile? Profile { get; private set; }

    /// <summary>Whether something typed would be lost with the form.</summary>
    public bool IsChanged => InitialTexts(Profile).Any(initial => initial.Field.Text.Trim() != initial.Text);

    public void Load(ConnectionProfile? profile)
    {
        Profile = profile;
        foreach (var (field, text) in InitialTexts(profile))
        {
            field.Text = text;
            field.Accept();
        }
    }

    /// <summary>
    /// Follows the profile that was stored from what was typed before. A field that changed since then
    /// keeps its text, because the user did not save that.
    /// </summary>
    public void Accept(ConnectionProfile profile, IReadOnlyList<string> typed)
    {
        Profile = profile;
        foreach (var ((field, text), before) in InitialTexts(profile).Zip(typed))
        {
            if (field.Text == before)
            {
                field.Text = text;
            }
        }
    }

    /// <summary>The texts in the order of the fields.</summary>
    public IReadOnlyList<string> Typed() => [.. InitialTexts(Profile).Select(initial => initial.Field.Text)];

    public ProfileName? CreateName() => Check(Name, ProfileName.Create(Name.Text), texts => texts.NameLength(ProfileName.MaxLength));

    public TcpSettings? CreateSettings()
    {
        var host = Check(Host, ServerHost.Create(Host.Text), texts => texts.HostRequired);
        var port = Check(Port, TcpPort.Create(Port.Number), texts => texts.AcceptedRange(TcpPort.Min, TcpPort.Max));
        var unit = Check(Unit, UnitId.Create(Unit.Number), texts => texts.AcceptedRange(UnitId.Min, UnitId.Max));
        var timeout = Check(Timeout, ResponseTimeout.Create(Timeout.Number), texts => texts.AcceptedRange(ResponseTimeout.Min, ResponseTimeout.Max));
        return host is null || port is null || unit is null || timeout is null
            ? null
            : new TcpSettings(new TcpEndpoint(host, port), unit, timeout);
    }

    /// <summary>Marks the field when its value was refused, and gives the value or null.</summary>
    public static T? Check<T>(InputField field, Result<T> result, Func<Texts, string> error)
        where T : class
    {
        if (result.IsValid)
        {
            field.Accept();
        }
        else
        {
            field.Refuse(error);
        }

        return result.Value;
    }

    private IReadOnlyList<(InputField Field, string Text)> InitialTexts(ConnectionProfile? profile) =>
        profile is { Name: var name, Settings: var settings }
            ?
            [
                (Name, name.Value),
                (Host, settings.Endpoint.Host.Value),
                (Port, $"{settings.Endpoint.Port.Value}"),
                (Unit, $"{settings.Unit.Value}"),
                (Timeout, $"{settings.Timeout.Value}"),
            ]
            : [(Name, ""), (Host, ""), (Port, "502"), (Unit, "1"), (Timeout, "1000")];
}
