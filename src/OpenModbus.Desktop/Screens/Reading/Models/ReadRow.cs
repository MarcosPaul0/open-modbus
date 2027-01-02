using CommunityToolkit.Mvvm.ComponentModel;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Screens.Reading;

/// <summary>One address of a reading, with the address in the base of that read.</summary>
internal abstract class ReadRow(int address, int sentAddress, ReadingViewModel table) : ObservableObject
{
    public ReadingViewModel Table => table;

    public int Address => address;

    public int SentAddress => sentAddress;

    /// <summary>The observed variables that take this address, which has nothing more to offer then.</summary>
    public IReadOnlyList<Variable> ObservedBy { get; private set; } = [];

    public bool IsObserved => ObservedBy.Count > 0;

    /// <summary>What a click on the button of the row does.</summary>
    public string ObserveHint => IsObserved ? table.Texts.ObservedAs(ObservedBy.Select(variable => variable.Name.Value)) : table.Texts.Observe;

    /// <summary>Shows what a later request gave, in the same row.</summary>
    public abstract void Receive(ushort value);

    public void Show(IReadOnlyList<Variable> observedBy)
    {
        ObservedBy = observedBy;
        Refresh();
    }

    /// <summary>Shows everything again, as after a change of language.</summary>
    public void Refresh() => OnPropertyChanged(string.Empty);
}
