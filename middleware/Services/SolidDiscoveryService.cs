using ApplicationSOLID;
using ChannelSOLID;
using DatabaseSOLID;
using DataRecordSOLID;
using Microsoft.AspNetCore.Http.HttpResults;
using SubscriptionSOLID;

namespace ApplicationSOLID.Services;

public sealed class SolidDiscoveryService : ISolidDiscoveryService
{
    private readonly SOLIDDatabase _database;

    public SolidDiscoveryService(SOLIDDatabase database)
    {
        _database = database;
    }

    public async Task<object> GetDiscoveryAsync(
        string type,
        string appName,
        string? channelName = null)
    {
        if (type == "application")
            return await _database.GetAllApplicationsAsync();

        var channels = await GetChannelsAsync(appName, channelName);
        var appUrl = $"/api/solid/{appName}";

        switch (type)
        {
            case "channel":
                return channels
                    .Select(channel => $"{appUrl}/{channel.ResourceName}")
                    .ToList();

            case "data-record":
                {
                    var urls = new List<string>();
                    foreach (var channel in channels)
                    {
                        var records = await _database.GetAllDataRecordsAsync(appName, channel.ResourceName);
                        if (records is null)
                            continue;

                        var channelUrl = $"{appUrl}/{channel.ResourceName}";
                        urls.AddRange(records.Select(record =>
                            $"{channelUrl}/{record.ResourceName}"));
                    }

                    return urls;
                }

            case "subscription":
                {
                    var urls = new List<string>();
                    foreach (var channel in channels)
                    {
                        var subscriptions = await _database.GetAllSubscriptionsAsync(appName, channel.ResourceName);
                        if (subscriptions is null)
                            continue;

                        var channelUrl = $"{appUrl}/{channel.ResourceName}/subs";
                        urls.AddRange(subscriptions.Select(subscription =>
                            $"{channelUrl}/{subscription.ResourceName}"));
                    }

                    return urls;
                }

            default:
                return new List<string>();
        }
    }

    private async Task<IReadOnlyList<Channel>> GetChannelsAsync(string appName, string? channelName)
    {
        if (channelName is null)
            return await _database.GetAllChannelsAsync(appName) ?? [];

        var channel = await _database.GetChannelByNameAsync(appName, channelName);
        return channel is null ? [] : [channel];
    }

    private static string Escape(string value) => Uri.EscapeDataString(value);
}
