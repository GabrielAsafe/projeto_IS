using DataRecordSOLID;

namespace middleware.Services;
public interface IDataRecordService
{
    Task<DataRecord> CreateDRAsync(DataRecord record);

    Task<DataRecord?> DeleteDRAsync(
        int channelId,
        string resourceName
    );
}