using System.Globalization;

namespace OpenModbus.PlatformPrototype;

internal sealed record Texts
{
    public static readonly Texts EnUs = new()
    {
        SendNotification = "Send notification",
        Open = "Open",
        Exit = "Exit",
        TrayAvailable = "Tray: available",
        TrayUnavailable = "Tray: unavailable",
        NotificationsUnavailable = "Notifications: unavailable",
        AlertName = "High pressure",
        AlertBodyFormat = "Pressure = {0:0.0} bar at {1:HH\\:mm\\:ss}",
        Culture = CultureInfo.GetCultureInfo("en-US"),
    };

    public static readonly Texts PtBr = new()
    {
        SendNotification = "Enviar notificação",
        Open = "Abrir",
        Exit = "Sair",
        TrayAvailable = "Bandeja: disponível",
        TrayUnavailable = "Bandeja: indisponível",
        NotificationsUnavailable = "Notificações: indisponíveis",
        AlertName = "Pressão alta",
        AlertBodyFormat = "Pressão = {0:0.0} bar às {1:HH\\:mm\\:ss}",
        Culture = CultureInfo.GetCultureInfo("pt-BR"),
    };

    public required string SendNotification { get; init; }
    public required string Open { get; init; }
    public required string Exit { get; init; }
    public required string TrayAvailable { get; init; }
    public required string TrayUnavailable { get; init; }
    public required string NotificationsUnavailable { get; init; }
    public required string AlertName { get; init; }
    public required string AlertBodyFormat { get; init; }
    public required CultureInfo Culture { get; init; }

    public static Texts For(CultureInfo systemLanguage) =>
        systemLanguage.TwoLetterISOLanguageName == "pt" ? PtBr : EnUs;

    public string AlertBody(double value, DateTimeOffset time) =>
        string.Format(Culture, AlertBodyFormat, value, time);
}
