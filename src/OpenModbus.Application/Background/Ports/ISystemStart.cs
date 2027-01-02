namespace OpenModbus.Application.Background;

/// <summary>
/// Whether the operating system starts this program with the session of this user. The registration in the system is
/// the only truth, because the user may change it there, too.
/// </summary>
public interface ISystemStart
{
    /// <summary>It never fails: what cannot be read is off.</summary>
    bool IsEnabled();

    /// <returns>Whether the system accepted it.</returns>
    bool Set(bool isEnabled);
}
