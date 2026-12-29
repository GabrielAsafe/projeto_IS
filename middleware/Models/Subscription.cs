using System.Text.Json.Serialization;

namespace SubscriptionSOLID;

public class Subscription {
    [JsonIgnore]
    public int Id { get; set; }

    [JsonPropertyName("res-type")]
    public string ResType { get; set; } = "subscription";

    [JsonPropertyName("resource-name")]
    public string ResourceName { get; set; } = "";

    [JsonPropertyName("evt")]
    public int EVT { get; set; } = 0;

    [JsonPropertyName("endpoint")]
    public string Endpoint { get; set; } = "";

    [JsonPropertyName("dt-creation")]
    public string DtCreation { get; set; } = "";

    [JsonPropertyName("dt-expiration")]
    public string DtExpiration { get; set; } = "";

    [JsonIgnore]
    public int ChannelId { get; set; }
}
