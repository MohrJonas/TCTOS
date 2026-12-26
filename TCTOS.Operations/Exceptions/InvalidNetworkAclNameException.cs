namespace TCTOS.Operations.Exceptions;

public sealed class InvalidNetworkAclNameException(string name)
    : Exception($"Invalid network ACL name \"{name}\". Use 1-50 letters, digits or hyphens, starting and ending with a letter or digit");
