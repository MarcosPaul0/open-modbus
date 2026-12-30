using OpenModbus.Domain.Reading;

namespace OpenModbus.Domain.Variables;

/// <summary>
/// A value of the device under a name. A change makes a new one with the same ID,
/// so a change that could not be stored leaves the old one as it was.
/// </summary>
public sealed record Variable
{
    private Variable(VariableId id, VariableName name, VariableDescription description, ReadRange range, AddressBase addressBase, Interpretation interpretation, ReadInterval? interval, bool isObserved) =>
        (Id, Name, Description, Range, Base, Interpretation, Interval, IsObserved) = (id, name, description, range, addressBase, interpretation, interval, isObserved);

    public VariableId Id { get; private init; }

    public VariableName Name { get; }

    public VariableDescription Description { get; }

    /// <summary>Every address of the value. They always go in one request, so that they belong to the same moment.</summary>
    public ReadRange Range { get; }

    /// <summary>How the user writes the address of this variable.</summary>
    public AddressBase Base { get; }

    public Interpretation Interpretation { get; }

    /// <summary>Its own interval, or null to follow the one of the connection.</summary>
    public ReadInterval? Interval { get; }

    public bool IsObserved { get; private init; }

    /// <param name="first">Where the value starts.</param>
    public static Result<Variable> Create(
        VariableId id,
        VariableName name,
        VariableDescription description,
        ModbusArea area,
        ModbusAddress first,
        AddressBase addressBase,
        Interpretation interpretation,
        ReadInterval? interval,
        bool isObserved) =>
        !interpretation.Suits(area) ? InputError.InterpretationMismatch
            : ReadRange.Create(area, first, interpretation.Quantity).Value is { } range
                ? new Variable(id, name, description, range, addressBase, interpretation, interval, isObserved)
                : InputError.AddressOutOfRange;

    /// <summary>An equal variable for another connection, where a change to one leaves the other as it was.</summary>
    public Variable Copy() => this with { Id = VariableId.New() };

    public Variable WithObserved(bool isObserved) => this with { IsObserved = isObserved };

    /// <summary>Whether a value read for the other one is also the value of this one.</summary>
    public bool ReadsTheSameAs(Variable other) => Range == other.Range && Interpretation.DecodesTheSameAs(other.Interpretation);
}
