using OpenModbus.Domain.Connections;

namespace OpenModbus.Domain.Tests.Connections;

public sealed class ProfileNameTests
{
    [Fact(DisplayName = "PROF-01 a profile keeps the name as it was typed, without the spaces around it")]
    public void KeepsName() => Assert.Equal("Caldeira Nº 2", ProfileName.Create("  Caldeira Nº 2 ").Value!.Value);
}
