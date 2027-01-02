using OpenModbus.Application.Connections;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Desktop.Screens.Tests.Localization;

public sealed class TextsTests
{
    private static readonly ResponseTimeout _timeout = ResponseTimeout.Create(250).Value!;
    private static readonly UnitId _unit = UnitId.Create(1).Value!;
    private static readonly TcpSettings _server = new(new(ServerHost.Create("plc").Value!, TcpPort.Create(502).Value!), _unit, _timeout);
    private static readonly RtuSettings _serial = RtuSettings.Create(new(SerialPortName.Create("COM7").Value!, BaudRate.Create(9600).Value!, SerialParity.Even, StopBits.One), _unit, _timeout).Value!;

    public static TheoryData<string> Languages => ["en", "pt"];

    [Theory(DisplayName = "TCP-25 RTU-12 RTU-38 every cause of a failure has its own message in each language")]
    [MemberData(nameof(Languages))]
    public void FailuresDiffer(string language)
    {
        var texts = TextsOf(language);

        var messages = Enum.GetValues<ConnectionFailure>().Select(failure => texts.Failure(failure, _serial)).ToList();

        Assert.Equal(messages.Count, messages.Distinct().Count());
        Assert.Equal(4, messages.Count(message => message.Contains("COM7", StringComparison.Ordinal)));
    }

    [Theory(DisplayName = "TCP-24 a connection that does not open and a device that does not answer have different messages with the timeout")]
    [InlineData("en", "The connection did not open within 250 ms", "The device did not answer within 250 ms")]
    [InlineData("pt", "A conexão não abriu em 250 ms", "O dispositivo não respondeu em 250 ms")]
    public void TimeoutsDiffer(string language, string connect, string response)
    {
        var texts = TextsOf(language);

        Assert.Equal(connect, texts.Failure(ConnectionFailure.ConnectTimeout, _server));
        Assert.Equal(response, texts.Failure(ConnectionFailure.ResponseTimeout, _server));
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

    [Theory(DisplayName = "RTU-39 on Linux a missing permission also tells about the group that owns the port")]
    [InlineData("en", "There is no permission to use the serial port COM7. On Linux, your user must belong to the group that owns the port")]
    [InlineData("pt", "Sem permissão para usar a porta serial COM7. No Linux, seu usuário precisa pertencer ao grupo dono da porta")]
    public void TellsGroup(string language, string message) =>
        Assert.Equal(OperatingSystem.IsLinux() ? message : message[..message.IndexOf('.')], TextsOf(language).Failure(ConnectionFailure.PortDenied, _serial));

    private static Texts TextsOf(string language) => language == "pt" ? new PortugueseTexts() : new EnglishTexts();
}
