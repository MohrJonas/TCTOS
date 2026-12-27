using System.Net.Http.Json;
using System.Text.Json.Serialization;
using TCTOS.Abstractions;
using TCTOS.Common;

namespace TCTOS.Impls.Local;

internal sealed record SimplestreamsIndexFile
{
    [JsonPropertyName("index")]
    public required SimplestreasIndexFileIndex Index { init; get;}
}

internal sealed record SimplestreasIndexFileIndex
{
    [JsonPropertyName("images")]
    public required SimplestreamsIndexFileImages Images { init; get;}
}

internal sealed record SimplestreamsIndexFileImages
{
    [JsonPropertyName("products")]
    public required string[] Products { init; get; }
}

public sealed class SimplestreamImagesFetcher(string indexUrl) : IImageFetcher
{
    private readonly HttpClient _httpClient = new();

    public Task<Result<IEnumerable<string>>> GetAllImagesAsync() => RunCatchingAsync<IEnumerable<string>>(async () =>
    {
        var response = await _httpClient.GetAsync(indexUrl);
        response.EnsureSuccessStatusCode();

        var indexFile = (await response.Content.ReadFromJsonAsync<SimplestreamsIndexFile>())!;

        return indexFile.Index.Images.Products.Where(static product =>
        {
            var parts = product.Split(":");
            if(parts.Length != 4)
                return false;
            if(parts[3] != "default")
                return false;
            return parts[2] == "amd64";
        })
        .Select(static product =>
        {
            var parts = product.Split(":");
            return string.Join('/', [parts[0], parts[1], parts[3]]);
        });
    });
}