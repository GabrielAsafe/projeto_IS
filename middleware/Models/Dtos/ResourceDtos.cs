using System.Text.Json.Serialization;

namespace Middleware.Models.Dtos;

public class CreateApplicationRequest
{
    [JsonPropertyName("res-type")]
    public string ResType { get; set; } = string.Empty;

    [JsonPropertyName("resource-name")]
    public string? ResourceName { get; set; }

    [JsonPropertyName("resource-desc")]
    public string ResourceDesc { get; set; } = string.Empty;
}

public class UpdateApplicationRequest
{
    [JsonPropertyName("res-type")]
    public string ResType { get; set; } = string.Empty;

    [JsonPropertyName("resource-name")]
    public string? ResourceName { get; set; }

    [JsonPropertyName("resource-desc")]
    public string ResourceDesc { get; set; } = string.Empty;
}

public class CreateChannelRequest
{
    [JsonPropertyName("res-type")]
    public string ResType { get; set; } = string.Empty;

    [JsonPropertyName("resource-name")]
    public string? ResourceName { get; set; }

    [JsonPropertyName("resource-desc")]
    public string ResourceDesc { get; set; } = string.Empty;
}

public class UpdateChannelRequest
{
    [JsonPropertyName("res-type")]
    public string ResType { get; set; } = string.Empty;

    [JsonPropertyName("resource-name")]
    public string? ResourceName { get; set; }

    [JsonPropertyName("resource-desc")]
    public string ResourceDesc { get; set; } = string.Empty;
}