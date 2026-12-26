using System.CommandLine;

namespace TCTOS.Console.Commands.Acl;

public static class AclArguments
{
    public static readonly Argument<string> AclNameArgument = new("acl_name")
    {
        Description = "Name of the network ACL"
    };

    public static readonly Argument<string[]> AclNamesArgument = new("acl_names")
    {
        Description = "Names of the network ACLs",
        Arity = ArgumentArity.OneOrMore
    };
}
