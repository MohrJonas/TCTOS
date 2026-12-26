using TCTOS.Abstractions.Incus.DTOs;

namespace TCTOS.Abstractions.Incus.Response;

// The wait endpoint reports success at the top level even when the operation itself failed;
// the real outcome is in the operation metadata.
public sealed record OperationWaitResponse : ResponseBase<IncusOperation>
{
    public override string? ErrorMessage => base.ErrorMessage ?? (Metadata switch
    {
        { Status: "Failure" } operation => string.IsNullOrEmpty(operation.Err) ? "Operation failed" : operation.Err,
        _ => null
    });
}
