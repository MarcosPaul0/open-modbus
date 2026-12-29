using OpenModbus.Domain.Variables;

namespace OpenModbus.Domain.Tests.Variables;

public sealed class VariableNameTests
{
    [Fact(DisplayName = "VAR-12 a name has from 1 to 60 characters without the spaces around it")]
    public void LimitsName()
    {
        Assert.Equal("Level 1", VariableName.Create("  Level 1 ").Value?.Value);
        Assert.Equal(new string('a', 60), VariableName.Create($" {new string('a', 60)} ").Value?.Value);
        Assert.All(["", "   ", null, new string('a', 61)], name => Assert.Null(VariableName.Create(name).Value));
    }

    [Fact(DisplayName = "VAR-13 a description may be empty and has up to 200 characters")]
    public void LimitsDescription()
    {
        Assert.Equal("", VariableDescription.Create("  ").Value?.Value);
        Assert.Equal(new string('a', 200), VariableDescription.Create(new string('a', 200)).Value?.Value);
        Assert.Null(VariableDescription.Create(new string('a', 201)).Value);
    }
}
