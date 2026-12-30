namespace middleware.Services;

using DatabaseSOLID;
using DataRecordSOLID;

public sealed class DataRecordService(
    SOLIDDatabase database,
    NotificationService notifications) : IDataRecordService
{
    public async Task<DataRecord?> CreateDRAsync(
        string appName,
        string channelName,
        DataRecord record)
    {
        var created = await database.CreateDataRecordAsync(
            appName,
            channelName,
            record.ResourceName?.Trim() ?? "",
            record.ContentType,
            record.Content,
            record.DtExpiration);

        if (created is null)
            return null;

        await notifications.NotifyAsync(
            created.ChannelId,
            1,
            created,
            GetResourcePath(appName, channelName, created.ResourceName));

        return created;
    }

    public async Task<DataRecord?> DeleteDRAsync(
        string appName,
        string channelName,
        string resourceName)
    {
        var record = await database.DeleteDataRecordAsync(
            appName,
            channelName,
            resourceName);
        if (record is null)
            return null;

        await notifications.NotifyAsync(
            record.ChannelId,
            2,
            record,
            GetResourcePath(appName, channelName, record.ResourceName));

        return record;
    }

    internal static string GetResourcePath(
        string appName,
        string channelName,
        string resourceName) =>
        $"/api/solid/{Uri.EscapeDataString(appName)}/" +
        $"{Uri.EscapeDataString(channelName)}/{Uri.EscapeDataString(resourceName)}";
}
