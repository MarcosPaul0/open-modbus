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

    [Theory(DisplayName = "TCP-33 no text is empty in any language")]
    [MemberData(nameof(Languages))]
    public void NoTextIsEmpty(string language)
    {
        var texts = TextsOf(language);
        var properties = typeof(Texts).GetProperties().Where(property => property.PropertyType == typeof(string)).ToList();

        Assert.NotEmpty(properties);
        Assert.All(properties, property => Assert.False(string.IsNullOrWhiteSpace((string?)property.GetValue(texts)), property.Name));
    }

    [Theory(DisplayName = "PROF-45 no text calls a connection a profile")]
    [MemberData(nameof(Languages))]
    public void SaysConnection(string language)
    {
        var texts = TextsOf(language);
        var shown = typeof(Texts).GetMethods()
            .Where(method => method.DeclaringType != typeof(object) && method.ReturnType == typeof(string))
            .Where(method => method.GetParameters().All(parameter => parameter.ParameterType == typeof(string) || parameter.ParameterType.IsPrimitive))
            .Select(method => (string)method.Invoke(texts, [.. method.GetParameters().Select(Sample)])!)
            .ToList();

        Assert.Contains(language == "pt" ? "Nova conexão" : "New connection", shown);
        Assert.Contains(shown, text => text.Contains("\"sample\""));
        Assert.DoesNotContain(shown, text => text.Contains("profile", StringComparison.OrdinalIgnoreCase) || text.Contains("perfi", StringComparison.OrdinalIgnoreCase));
    }

    private static object Sample(System.Reflection.ParameterInfo parameter) =>
        parameter.ParameterType == typeof(string) ? "sample" : Convert.ChangeType(1, parameter.ParameterType, System.Globalization.CultureInfo.InvariantCulture);

    [Theory(DisplayName = "TCP-19 the exceptions of the Modbus specification have their own description in Portuguese, and any other is unknown")]
    [InlineData(0x01, "Exceção 01: Função inválida")]
    [InlineData(0x02, "Exceção 02: Endereço de dados inválido")]
    [InlineData(0x0B, "Exceção 0B: O dispositivo atrás do gateway não respondeu")]
    [InlineData(0x07, "Exceção 07: Exceção desconhecida")]
    public void DescribesInPortuguese(byte code, string message) => Assert.Equal(message, new PortugueseTexts().DeviceException(code));

    private static Texts TextsOf(string language) => language == "pt" ? new PortugueseTexts() : new EnglishTexts();
}
