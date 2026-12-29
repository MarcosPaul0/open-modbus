using CommunityToolkit.Mvvm.ComponentModel;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Screens.Variables;

/// <summary>One of the four orders in which a device may send a number of several registers.</summary>
internal sealed partial class OrderOption : ObservableObject
{
    private readonly Localizer _localizer;

    public OrderOption(RegisterOrder order, bool isSelected, Localizer localizer)
    {
        (Order, IsSelected, _localizer) = (order, isSelected, localizer);
        localizer.PropertyChanged += (_, _) => OnPropertyChanged(nameof(Detail));
    }

    public RegisterOrder Order { get; }

    public string Name => Texts.OrderName(Order);

    public string Detail => _localizer.Texts.OrderDetail(Order);

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}
