using System.Text.RegularExpressions;

namespace OpenModbus.Architecture.Tests;

public sealed partial class ReadOnlyModbusTests
{
    [Fact(DisplayName = "FOUND-08 no source file calls a Modbus write method")]
    public void SourceNeverWrites()
    {
        var files = Repository.SourceFiles("src", "*.cs").ToList();

        Assert.NotEmpty(files);
        Violations.AssertNone(FilesThatWrite(files.Select(path => (Path.GetRelativePath(Repository.Root, path), File.ReadAllText(path)))));
    }

    [Theory(DisplayName = "FOUND-08 a file that calls a Modbus write method is named")]
    [InlineData("client.WriteSingleCoil(1, 0, true);")]
    [InlineData("client.WriteSingleRegister(1, 0, 5);")]
    [InlineData("await client.WriteMultipleCoilsAsync(1, 0, values);")]
    [InlineData("client.WriteMultipleRegisters<short>(1, 0, values);")]
    [InlineData("client.MaskWriteRegister(1, 0, 1, 2);")]
    [InlineData("client.ReadWriteMultipleRegistersAsync(1, 0, 1, 0, values);")]
    public void WriteIsNamed(string call) => Assert.Equal(["Writer.cs"], FilesThatWrite([("Writer.cs", call)]));

    [Fact(DisplayName = "FOUND-08 a file that only reads is accepted")]
    public void ReadIsAccepted() => Assert.Empty(FilesThatWrite([("Reader.cs", "client.ReadHoldingRegisters(1, 0, 5);")]));

    private static IEnumerable<string> FilesThatWrite(IEnumerable<(string Name, string Code)> files) =>
        files.Where(file => WriteMethod().IsMatch(file.Code)).Select(file => file.Name);

    // The write methods of FluentModbus 5.3.2, for FC05, FC06, FC15, FC16, FC22 and FC23.
    [GeneratedRegex(@"\b(WriteSingleCoil|WriteSingleRegister|WriteMultipleCoils|WriteMultipleRegisters|MaskWriteRegister|ReadWriteMultipleRegisters)(Async)?\b")]
    private static partial Regex WriteMethod();
}
