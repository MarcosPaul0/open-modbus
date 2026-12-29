namespace OpenModbus.Desktop.Screens.Connections;

internal enum Answer
{
    /// <summary>Changes nothing. It is also what closing the question means.</summary>
    Cancel,

    Confirm,

    /// <summary>Goes on without the changes that were not saved.</summary>
    Discard,
}
