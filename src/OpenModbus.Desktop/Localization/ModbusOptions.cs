using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Localization;

/// <summary>The choices about an address, which every screen offers in the same way.</summary>
internal static class ModbusOptions
{
    public static IReadOnlyList<LocalizedOption<ModbusArea>> Areas(Localizer localizer) =>
        [.. Enum.GetValues<ModbusArea>().Select(area => new LocalizedOption<ModbusArea>(area, localizer, texts => texts.AreaName(area)))];

    public static IReadOnlyList<LocalizedOption<AddressBase>> Bases(Localizer localizer) =>
    [
        new(AddressBase.Zero, localizer, texts => texts.BaseZero),
        new(AddressBase.One, localizer, texts => texts.BaseOne),
    ];
}
