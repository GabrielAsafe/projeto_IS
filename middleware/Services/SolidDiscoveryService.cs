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
        string? appName,
        string? channelName = null)
    {
        var baseUrl = "/api/solid";

        if (appName is null)
        {
            var apps = await _database.GetAllApplicationsAsync();

            if (type == "application")
                return apps.Select(a => $"{baseUrl}/{Escape(a.ResourceName)}").ToList();

            var results = new List<string>();
            foreach (var app in apps)
            {
                var scoped = (List<string>)await GetDiscoveryAsync(type, app.ResourceName);
                results.AddRange(scoped);
            }
            return results;
        }

        var channels = await GetChannelsAsync(appName, channelName);
        var appUrlChannels = $"{baseUrl}/{Escape(appName)}";

        switch (type)
        {
            case "channel":
                return channels
                    .Select(channel => $"{appUrlChannels}/{Escape(channel.ResourceName)}")
                    .ToList();

            case "data-record":
                {
                    var urls = new List<string>();
                    foreach (var channel in channels)
                    {
                        var records = await _database.GetAllDataRecordsAsync(appName, channel.ResourceName);
                        if (records is null)
                            continue;

                        var channelUrl = $"{appUrlChannels}/{Escape(channel.ResourceName)}";
                        urls.AddRange(records.Select(record =>
                            $"{channelUrl}/{Escape(record.ResourceName)}"));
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

                        var channelUrl = $"{appUrlChannels}/{Escape(channel.ResourceName)}/subs";
                        urls.AddRange(subscriptions.Select(subscription =>
                            $"{channelUrl}/{Escape(subscription.ResourceName)}"));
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
