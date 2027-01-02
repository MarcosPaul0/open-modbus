using OpenModbus.Domain.Variables;

namespace OpenModbus.Domain.Tests.Variables;

public sealed class ModbusAddressTests
{
    [Theory(DisplayName = "TCP-11 the sent address is the typed number in base 0 and one less in base 1")]
    [InlineData(100, AddressBase.Zero, 100)]
    [InlineData(100, AddressBase.One, 99)]
    [InlineData(0, AddressBase.Zero, 0)]
    [InlineData(1, AddressBase.One, 0)]
    [InlineData(65535, AddressBase.Zero, 65535)]
    [InlineData(65536, AddressBase.One, 65535)]
    public void ConvertsBase(int entered, AddressBase addressBase, int sent)
    {
        var address = ModbusAddress.Create(entered, addressBase).Value!;

        Assert.Equal(sent, address.Value);
        Assert.Equal(entered, address.ToEntered(addressBase));
    }

    [Theory(DisplayName = "TCP-15 an address outside 0 to 65535 after the base is applied is refused")]
    [InlineData(-1, AddressBase.Zero)]
    [InlineData(65536, AddressBase.Zero)]
    [InlineData(0, AddressBase.One)]
    [InlineData(65537, AddressBase.One)]
    public void RefusesOutside(int entered, AddressBase addressBase) =>
        Assert.Equal(InputError.AddressOutOfRange, ModbusAddress.Create(entered, addressBase).Error);
}
