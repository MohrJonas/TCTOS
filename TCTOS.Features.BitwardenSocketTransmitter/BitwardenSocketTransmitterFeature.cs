using TCTOS.Features.Abstractions;

namespace TCTOS.Features.BitwardenSocketTransmitter;

// ReSharper disable once UnusedType.Global
public sealed class BitwardenSocketTransmitterFeature : Feature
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
