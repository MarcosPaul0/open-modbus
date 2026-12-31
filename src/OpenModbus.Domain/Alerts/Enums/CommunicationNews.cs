namespace OpenModbus.Domain.Alerts;

/// <summary>What the user wants to be told about the communication with a device.</summary>
public enum CommunicationNews
{
    Both,
    Loss,
    Return,
}
