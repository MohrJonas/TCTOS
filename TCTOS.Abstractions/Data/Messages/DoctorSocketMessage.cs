namespace TCTOS.Abstractions.Data.Messages;

public sealed record DoctorSocketMessage() : SocketMessage(SocketMessageTypes.Doctor);