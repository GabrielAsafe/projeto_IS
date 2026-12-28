namespace ApplicationSOLID.Services;

public interface ISolidDiscoveryService
{
    Task<object> GetDiscoveryAsync(
        string type,
        string appName,
        string? channelName = null);
}
