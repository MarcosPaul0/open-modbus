using OpenModbus.Domain.Connections;

namespace OpenModbus.Domain.Tests.Connections;

public sealed class ProfileNameTests
{
    [Fact(DisplayName = "PROF-01 a profile keeps the name as it was typed, without the spaces around it")]
    public void KeepsName() => Assert.Equal("Caldeira Nº 2", ProfileName.Create("  Caldeira Nº 2 ").Value!.Value);

    [Theory(DisplayName = "PROF-03 a name that is empty, blank or longer than 60 characters is refused")]
    [InlineData(null, InputError.NameRequired)]
    [InlineData("", InputError.NameRequired)]
    [InlineData("   ", InputError.NameRequired)]
    [InlineData("1234567890123456789012345678901234567890123456789012345678901", InputError.NameTooLong)]
    public void RefusesName(string? entered, InputError error) => Assert.Equal(error, ProfileName.Create(entered).Error);

    [Theory(DisplayName = "PROF-03 a name of 1 or of 60 characters is accepted, not counting the spaces around it")]
    [InlineData("P")]
    [InlineData("  123456789012345678901234567890123456789012345678901234567890  ")]
    public void AcceptsName(string entered) => Assert.True(ProfileName.Create(entered).IsValid);

    [Theory(DisplayName = "PROF-04 names that differ only in case or in the way an accent is encoded are the same")]
    [InlineData("Caldeira", " CALDEIRA ", true)]
    [InlineData("Estação É", "estação é", true)]
    [InlineData("Caf\u00E9", "Cafe\u0301", true)]
    [InlineData("Caldeira", "Caldeira 2", false)]
    [InlineData("Estacao", "Estação", false)]
    public void ComparesNames(string one, string other, bool same) =>
        Assert.Equal(same, ProfileName.Create(one).Value!.Key == ProfileName.Create(other).Value!.Key);

    [Fact(DisplayName = "PROF-15 a copy gets the marker, and then the first number that is free, ignoring case")]
    public void NumbersCopies()
    {
        Assert.Equal("Boiler (copy)", FirstFree("Boiler", " (copy)", "BOILER"));
        Assert.Equal("Boiler (copy) (2)", FirstFree("Boiler", " (copy)", "Boiler", "boiler (COPY)"));
        Assert.Equal("Boiler (copy) (3)", FirstFree("Boiler", " (copy)", "Boiler (copy)", "Boiler (copy) (2)", "Boiler (copy) (4)"));
    }

    [Theory(DisplayName = "PROF-37 a name that receives a suffix is shortened before it, so that the result has at most 60 characters")]
    [InlineData("123456789012345678901234567890123456789012345678901234567890", "12345678901234567890123456789012345678901234567890123 (copy)")]
    [InlineData("12345678901234567890123456789012345678901234567890123", "12345678901234567890123456789012345678901234567890123 (copy)")]
    [InlineData("1234567890123456789012345678901234567890123456789012 4567890", "1234567890123456789012345678901234567890123456789012 (copy)")]
    [InlineData("1234567890123456789012345678901234567890123456789012\U0001F525567890", "1234567890123456789012345678901234567890123456789012 (copy)")]
    public void ShortensName(string name, string copy)
    {
        Assert.Equal(copy, FirstFree(name, " (copy)"));
        Assert.True(copy.Length <= 60);
    }

    [Fact(DisplayName = "PROF-37 a shortened name leaves room for its number too")]
    public void ShortensForNumber()
    {
        var first = FirstFree(new string('x', 60), " (copy)");

        Assert.Equal(new string('x', 49) + " (copy) (2)", FirstFree(new string('x', 60), " (copy)", first));
    }

    private static string FirstFree(string name, string marker, params string[] taken) =>
        ProfileName.Create(name).Value!.FirstFree(marker, taken.Select(other => ProfileName.Create(other).Value!.Key).ToHashSet()).Value;
}
