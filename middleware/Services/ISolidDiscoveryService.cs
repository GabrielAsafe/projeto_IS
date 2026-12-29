namespace ApplicationSOLID.Services;

public interface ISolidDiscoveryService
{
    Task<object> GetDiscoveryAsync(
        string type,
        string? appName = null,
        string? channelName = null);
}
