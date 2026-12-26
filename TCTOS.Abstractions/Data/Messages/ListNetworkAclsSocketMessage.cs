namespace TCTOS.Abstractions.Data.Messages;

public sealed record ListNetworkAclsSocketMessage() : SocketMessage(SocketMessageTypes.ListNetworkAcls);
