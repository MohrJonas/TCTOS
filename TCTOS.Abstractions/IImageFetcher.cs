using TCTOS.Common;

namespace TCTOS.Abstractions;

public interface IImageFetcher
{
    public Task<Result<IEnumerable<string>>> GetAllImagesAsync();
}