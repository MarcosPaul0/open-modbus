using System.Runtime.Versioning;
using System.Security;
using Microsoft.Win32;
using OpenModbus.Application.Background;

namespace OpenModbus.Infrastructure.Platform;

/// <summary>Windows starts what is in a key of the user, unless the user turned it off in the list of the system.</summary>
[SupportedOSPlatform("windows")]
internal sealed class WindowsSystemStart(string program) : ISystemStart
{
    private const string Programs = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Approvals = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const string Name = "OpenModbus";

    private readonly string _command = $"\"{program}\" {StartArguments.BySystem}";

    public bool IsEnabled()
    {
        try
        {
            using var programs = Registry.CurrentUser.OpenSubKey(Programs);
            using var approvals = Registry.CurrentUser.OpenSubKey(Approvals);
            return programs?.GetValue(Name) as string == _command && !IsTurnedOff(approvals?.GetValue(Name) as byte[]);
        }
        catch (Exception error) when (IsExpected(error))
        {
            return false;
        }
    }

    public bool Set(bool isEnabled)
    {
        try
        {
            using var programs = Registry.CurrentUser.CreateSubKey(Programs);
            if (isEnabled)
            {
                programs.SetValue(Name, _command);
            }
            else
            {
                programs.DeleteValue(Name, throwOnMissingValue: false);
            }

            // What the list of the system says about a previous registration.
            using var approvals = Registry.CurrentUser.OpenSubKey(Approvals, writable: true);
            approvals?.DeleteValue(Name, throwOnMissingValue: false);
            return true;
        }
        catch (Exception error) when (IsExpected(error))
        {
            return false;
        }
    }

    // The first byte is odd when the user turned it off.
    private static bool IsTurnedOff(byte[]? approval) => approval is [var state, ..] && state % 2 == 1;

    private static bool IsExpected(Exception error) => error is IOException or UnauthorizedAccessException or SecurityException;
}
