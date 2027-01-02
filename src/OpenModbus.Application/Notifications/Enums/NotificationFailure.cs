namespace OpenModbus.Application.Notifications;

/// <summary>Why a notification did not reach the user.</summary>
public enum NotificationFailure
{
    /// <summary>The operating system has no service for it now.</summary>
    Unavailable,

    /// <summary>The service did not accept it.</summary>
    Refused,

    /// <summary>The service did not answer in time.</summary>
    NoAnswer,
}
