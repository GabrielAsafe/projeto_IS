namespace MoistureSensor;

using System.Net;
using System.Text;
using System.Text.Json;

public class SolidClient
{
    private readonly HttpClient _http;
    private readonly string _base;
    private readonly string _notificationEndpoint;
    private const string AppName = "moisture-app";
    private const string ChannelName = "moisture-channel";

    public SolidClient(string middlewareUrl, string notificationEndpoint)
    {
        _http = new HttpClient();
        _base = middlewareUrl.TrimEnd('/');
        _notificationEndpoint = notificationEndpoint;
    }

    public async Task EnsureResourcesExistAsync()
    {
        var applicationUrl = $"{_base}/api/solid/{AppName}";
        var channelUrl = $"{applicationUrl}/{ChannelName}";

        await EnsureResourceExistsAsync(
            applicationUrl,
            $"{_base}/api/solid",
            new { resType = "application", resourceName = AppName, resourceDesc = "Moisture sensor app" }
        );
        await EnsureResourceExistsAsync(
            channelUrl,
            applicationUrl,
            new { resType = "channel", resourceName = ChannelName, resourceDesc = "Humidity channel" }
        );

        await EnsureResourceExistsAsync(
            $"{channelUrl}/subs/water-valve-creation",
            channelUrl,
            new
            {
                resType = "subscription",
                resourceName = "water-valve-creation",
                evt = 1,
                endpoint = _notificationEndpoint,
                dtExpiration = ""
            });

        await EnsureResourceExistsAsync(
            $"{channelUrl}/subs/water-valve-deletion",
            channelUrl,
            new
            {
                resType = "subscription",
                resourceName = "water-valve-deletion",
                evt = 2,
                endpoint = _notificationEndpoint,
                dtExpiration = ""
            });
    }

    private async Task EnsureResourceExistsAsync(
        string resourceUrl,
        string collectionUrl,
        object body)
    {
        using var check = await _http.GetAsync(resourceUrl);
        if (check.IsSuccessStatusCode)
            return;

        if (check.StatusCode != HttpStatusCode.NotFound)
            check.EnsureSuccessStatusCode();

        var json = JsonSerializer.Serialize(body, new JsonSerializerOptions
        {
            PropertyNamingPolicy = new KebabCaseNamingPolicy()
        });
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        using var response = await _http.PostAsync(collectionUrl, content);
        response.EnsureSuccessStatusCode();
    }

    public async Task PublishHumidityAsync(int humidity)
    {
        var url = $"{_base}/api/solid/{AppName}/{ChannelName}";
        var body = new
        {
            resType = "data-record",
            contentType = "text/plain",
            content = humidity.ToString(),
            dtExpiration = ""
        };
        var json = JsonSerializer.Serialize(body, new JsonSerializerOptions
        {
            PropertyNamingPolicy = new KebabCaseNamingPolicy()
        });
        var response = await _http.PostAsync(url,
            new StringContent(json, Encoding.UTF8, "application/json"));
        Console.WriteLine($"Sent humidity={humidity}, status={response.StatusCode}");
    }
}

public class KebabCaseNamingPolicy : JsonNamingPolicy
{
    public override string ConvertName(string name)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < name.Length; i++)
        {
            if (char.IsUpper(name[i]) && i > 0)
                sb.Append('-');
            sb.Append(char.ToLower(name[i]));
        }
        return sb.ToString();
    }
}