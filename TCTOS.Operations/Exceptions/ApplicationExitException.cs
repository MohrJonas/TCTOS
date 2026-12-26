namespace TCTOS.Operations.Exceptions;

public sealed class ApplicationExitException(int exitCode)
    : Exception($"Application exited with code {exitCode}")
{
    public int ExitCode => exitCode;
}
