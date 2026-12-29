using DataRecordSOLID;

namespace middleware.Services;
public interface IDataRecordService
{
    Task<DataRecord?> CreateDRAsync(
        string appName,
        string channelName,
        DataRecord record);

    Task<DataRecord?> DeleteDRAsync(
        string appName,
        string channelName,
        string resourceName);
}