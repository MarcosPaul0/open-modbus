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
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Detail));
            OnPropertyChanged(nameof(Label));
        };
    }

    public RegisterOrder Order { get; }

    public string Name => Texts.OrderName(Order);

    /// <summary>The value that a test read, in this order. Null while there is none.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Detail), nameof(IsLong), nameof(Label))]
    public partial string? Result { get; set; }

    /// <summary>The value in this order, or what the order means while there is none.</summary>
    public string Detail => Result ?? _localizer.Texts.OrderDetail(Order);

    /// <summary>Whether the value needs smaller letters to show every digit of the largest integers.</summary>
    public bool IsLong => Result?.Length > 16;

    /// <summary>What a screen reader says.</summary>
    public string Label => $"{Name}: {Detail}";

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}
