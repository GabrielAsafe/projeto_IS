using System.Text.Json.Serialization;
using DataRecordSOLID;
using SubscriptionSOLID;

namespace ChannelSOLID;

public class Channel
{    

    [JsonIgnore]
    public int Id { get; set; }

    [JsonPropertyName("res-type")]
    public string ResType { get; set; } = string.Empty;
    
    [JsonPropertyName("resource-name")]
    public string ResourceName { get; set; } = string.Empty;

    [JsonPropertyName("resource-desc")]
    public string ResourceDesc { get; set; } = string.Empty;
  
    [JsonIgnore]
    [JsonPropertyName("dt-creation")]
    public string DtCreation { get; set; } = string.Empty;

    [JsonIgnore]
    public int AppId {get; set; }
}
