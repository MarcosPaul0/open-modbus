using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Application.Reading;
using OpenModbus.Desktop.Localization;

namespace OpenModbus.Desktop.Screens.Variables;

/// <summary>The search, the state and the order that the user chose for the list of variables.</summary>
internal sealed partial class VariableListFilter : ObservableObject
{
    private readonly Localizer _localizer;
    private VariableOrder _order;
    private bool _isDescending;
    private bool _isResetting;

    public VariableListFilter(Localizer localizer)
    {
        _localizer = localizer;
        States = [.. Enum.GetValues<VariableState>().Select(state => new LocalizedOption<VariableState>(state, localizer, texts => texts.StateFilter(state)))];
        SelectedState = States[0];
        localizer.PropertyChanged += (_, _) => ShowOrder();
    }

    /// <summary>The user asked for other variables, or for another order.</summary>
    public event EventHandler? Changed;

    public IReadOnlyList<LocalizedOption<VariableState>> States { get; }

    [ObservableProperty]
    public partial string? Search { get; set; }

    [ObservableProperty]
    public partial LocalizedOption<VariableState> SelectedState { get; set; }

    public VariableFilter Value => new(Search ?? "", SelectedState.Value, _order, _isDescending);

    /// <summary>Whether what is shown depends on what the device answers.</summary>
    public bool FollowsState => SelectedState.Value != VariableState.All;

    public string NameHeader => Header(_localizer.Texts.ConnectionName, VariableOrder.Name);

    public string AddressHeader => Header(_localizer.Texts.Address, VariableOrder.Address);

    /// <summary>The header in words, for a screen reader, which may not read an arrow.</summary>
    public string NameHeaderLabel => HeaderLabel(_localizer.Texts.ConnectionName, VariableOrder.Name);

    public string AddressHeaderLabel => HeaderLabel(_localizer.Texts.Address, VariableOrder.Address);

    /// <summary>Shows every variable again, in the order in use.</summary>
    public void Clear() => Change(() => (Search, SelectedState) = ("", States[0]));

    /// <summary>Starts over, as for a connection that was just opened.</summary>
    public void Reset() => Change(() =>
    {
        (Search, SelectedState, _order, _isDescending) = ("", States[0], VariableOrder.Name, false);
        ShowOrder();
    });

    [RelayCommand]
    private void Sort(VariableOrder order)
    {
        (_order, _isDescending) = (order, order == _order && !_isDescending);
        ShowOrder();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    partial void OnSearchChanged(string? value) => Tell();

    partial void OnSelectedStateChanged(LocalizedOption<VariableState> value) => Tell();

    private void Tell()
    {
        if (!_isResetting)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Changes several things and tells it once.</summary>
    private void Change(Action change)
    {
        _isResetting = true;
        change();
        _isResetting = false;
        Tell();
    }

    private void ShowOrder()
    {
        OnPropertyChanged(nameof(NameHeader));
        OnPropertyChanged(nameof(NameHeaderLabel));
        OnPropertyChanged(nameof(AddressHeader));
        OnPropertyChanged(nameof(AddressHeaderLabel));
    }

    private string Header(string name, VariableOrder order) => order != _order ? name : $"{name} {(_isDescending ? "↓" : "↑")}";

    private string HeaderLabel(string name, VariableOrder order) => order != _order ? name : _localizer.Texts.SortedHeader(name, _isDescending);
}
