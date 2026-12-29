namespace TCTOS.Features.Abstractions;

public abstract class Feature
{
    public abstract bool CanApply();

    public virtual void ApplyPreContainerStart() {}
    public virtual void ApplyPostContainerStart() {}

    public virtual void UnapplyPreContainerStop() {}
    public virtual void UnapplyPostContainerStop() {}
} 