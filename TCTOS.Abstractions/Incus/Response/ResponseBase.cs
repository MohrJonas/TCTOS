using System.Text.Json.Serialization;
using TCTOS.Abstractions.Incus.Conversion;

namespace TCTOS.Abstractions.Incus.Response;

public record ResponseBase
{
    [JsonPropertyName("type")]
    [JsonConverter(typeof(StringToEnumConverter<ResponseType>))]
    public ResponseType Type { init; get; }

    [JsonPropertyName("status")]
    [JsonConverter(typeof(EmptyStringToNullConverter))]
    public string? Status { init; get; }

    [JsonPropertyName("status_code")]
    [JsonConverter(typeof(ZeroToNullConverter))]
    public int? StatusCode { init; get; }

    [JsonPropertyName("operation")]
    [JsonConverter(typeof(EmptyStringToNullConverter))]
    public string? Operation { init; get; }

    [JsonPropertyName("error_code")]
    [JsonConverter(typeof(ZeroToNullConverter))]
    public int? ErrorCode { init; get; }

    [JsonPropertyName("error")]
    [JsonConverter(typeof(EmptyStringToNullConverter))]
    public string? Error { init; get; }

    public virtual string? ErrorMessage => Error;

    public void ThrowOnError()
    {
        if (ErrorMessage is { } message)
            throw new IncusClientException(
                ErrorCode is { } code ? $"{message} (Error Code {code})" : message,
                ErrorCode
            );
    }

    public bool IsError()
    {
        return ErrorMessage != null;
    }
}

public record ResponseBase<TData> : ResponseBase
{
    [JsonPropertyName("metadata")] public required TData Metadata { init; get; }
}
