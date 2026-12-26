namespace TCTOS.Abstractions.Incus;

public sealed class IncusClientException(string message, int? errorCode = null) : Exception(message)
{
    public int? ErrorCode => errorCode;
}
