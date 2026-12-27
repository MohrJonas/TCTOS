namespace TCTOS.Operations;

public static class ProcessEnvironment
{
    public static Dictionary<string, string> CaptureCurrent()
    {
        Dictionary<string, string> vars = [];
        var rawVars = Environment.GetEnvironmentVariables();
        foreach (string key in rawVars.Keys)
            vars[key] = (string)rawVars[key]!;
        return vars;
    }
}
