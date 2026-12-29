using OpenModbus.Application.Connections;
using OpenModbus.Desktop.Localization;

namespace OpenModbus.Desktop.Screens.Tests.Localization;

public sealed class TextsTests
{
    public static TheoryData<string> Languages => ["en", "pt"];

    [Theory(DisplayName = "TCP-25 every cause of a failure has its own message in each language")]
    [MemberData(nameof(Languages))]
    public void FailuresDiffer(string language)
    {
        var texts = TextsOf(language);

        var messages = Enum.GetValues<ConnectionFailure>().Select(failure => texts.Failure(failure, 1000)).ToList();

        Assert.Equal(9, messages.Distinct().Count());
    }

    [Theory(DisplayName = "TCP-24 a connection that does not open and a device that does not answer have different messages with the timeout")]
    [InlineData("en", "The connection did not open within 250 ms", "The device did not answer within 250 ms")]
    [InlineData("pt", "A conexão não abriu em 250 ms", "O dispositivo não respondeu em 250 ms")]
    public void TimeoutsDiffer(string language, string connect, string response)
    {
        var texts = TextsOf(language);

        Assert.Equal(connect, texts.Failure(ConnectionFailure.ConnectTimeout, 250));
        Assert.Equal(response, texts.Failure(ConnectionFailure.ResponseTimeout, 250));
    }

    private static Texts TextsOf(string language) => language == "pt" ? new PortugueseTexts() : new EnglishTexts();
}
