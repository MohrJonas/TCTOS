namespace TCTOS.Operations;

public static class ProcessEnvironment
{
    // TODO: Use IEnvironmentVariableProvider instead
    public static Dictionary<string, string> GetCurrentEnvironment()
    {
        Dictionary<string, string> vars = [];
        var rawVars = Environment.GetEnvironmentVariables();
        foreach (string key in rawVars.Keys)
            vars[key] = (string)rawVars[key]!;
        return vars;
    }
}
