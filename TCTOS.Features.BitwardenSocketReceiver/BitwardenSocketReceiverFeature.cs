using TCTOS.Features.Abstractions;

namespace TCTOS.Features.BitwardenSocketReceiver;

// ReSharper disable once UnusedType.Global
public sealed class BitwardenSocketReceiverFeature : Feature
{
    public override bool CanApply()
    {
        throw new NotImplementedException();
    }

    public override void ApplyPostContainerStart()
    {
        base.ApplyPostContainerStart();
    }
}
