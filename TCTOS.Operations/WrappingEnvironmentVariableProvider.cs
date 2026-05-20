using TCTOS.Abstractions;

namespace TCTOS.Operations;

public sealed class WrappingEnvironmentVariableProvider(IDictionary<string, string> environment)
    : IEnvironmentVariableProvider
{
    public bool HasVariable(string name) => environment.ContainsKey(name);

    public string GetVariableValue(string name) => environment[name];
}