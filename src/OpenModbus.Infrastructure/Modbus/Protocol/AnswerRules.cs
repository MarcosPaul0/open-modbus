namespace OpenModbus.Infrastructure.Modbus;

/// <summary>What an answer must be in every kind of connection.</summary>
internal static class AnswerRules
{
    public const byte ExceptionFlag = 0x80;

    /// <param name="answer">From the function code on, without what the kind of connection adds.</param>
    public static void Check(ReadOnlySpan<byte> answer, byte function)
    {
        if (answer[0] == (function | ExceptionFlag) && answer.Length == 2)
        {
            throw new DeviceRefusedException(answer[1]);
        }

        // The second byte counts the ones after it.
        if (answer[0] != function || answer[1] != answer.Length - 2)
        {
            throw new MalformedResponseException();
        }
    }
}
