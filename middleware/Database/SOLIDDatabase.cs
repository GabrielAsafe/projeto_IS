using Microsoft.Data.Sqlite;
using ApplicationSOLID;
using ChannelSOLID;

namespace DatabaseSOLID;

public class SOLIDDatabase
{

    private readonly string _connectionString;

    public SOLIDDatabase(IConfiguration configuration)
    {
        var configured = configuration.GetConnectionString("DefaultConnection") ?? "Data Source=SOLID.db";
        _connectionString = ResolveConnectionString(configured);
    }
    private static string ResolveConnectionString(string cs)
    {
        var builder = new SqliteConnectionStringBuilder(cs);
        if (!Path.IsPathRooted(builder.DataSource))
        {
            builder.DataSource = Path.Combine(AppContext.BaseDirectory, builder.DataSource);
        }
        return builder.ToString();
    }

    private async Task<SqliteConnection> OpenConnectionAsync()
    {
        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var pragma = connection.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys = ON;";
        await pragma.ExecuteNonQueryAsync();

        return connection;
    }

    public void Initialize()
    {
        using SqliteConnection connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var pragma = connection.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys = ON;";
        pragma.ExecuteNonQuery();

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText =
            @"
                CREATE TABLE IF NOT EXISTS Applications (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT, 
                    ResType TEXT NOT NULL,
                    ResourceName TEXT UNIQUE NOT NULL,
                    ResourceDesc TEXT NOT NULL,
                    DtCreation TEXT NOT NULL
                );
            ";

        command.CommandText +=
            @"
                CREATE TABLE IF NOT EXISTS Channels (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT, 
                    ResType TEXT NOT NULL,
                    ResourceName TEXT NOT NULL,
                    ResourceDesc TEXT NOT NULL,
                    DtCreation TEXT NOT NULL,
                    AppID INTEGER NOT NULL,
                    FOREIGN KEY (AppID) REFERENCES Applications(Id)
                        ON DELETE CASCADE
                        ON UPDATE NO ACTION,
                    UNIQUE (AppID, ResourceName)
                );
            ";

        command.ExecuteNonQuery();
    }

    private static string NowIso() => DateTime.Now.ToString("yyyy-MM-dd'T'HH:mm:ss");

    private static async Task<string> GenerateUniqueNameAsync(
        string prefix,
        Func<string, Task<bool>> existsAsync)
    {
        var counter = 1;
        while (await existsAsync($"{prefix}-{counter}"))
        {
            counter++;
        }
        return $"{prefix}-{counter}";
    }

#region Applications

    public async Task<bool> ApplicationExistsAsync(string resourceName)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1 FROM Applications WHERE ResourceName = @resourceName LIMIT 1;";
        command.Parameters.AddWithValue("@resourceName", resourceName);
        return await command.ExecuteScalarAsync() is not null;
    }
    public async Task<List<Application>> GetAllApplicationsAsync()
    {
        var applications = new List<Application>();
        await using var connection = await OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id, ResType, ResourceName, ResourceDesc, DtCreation
            FROM Applications
            ORDER BY Id;
            """;

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            applications.Add(MapApplication(reader));
        }
        return applications;
    }

    public async Task<Application?> GetApplicationByNameAsync(string resourceName)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id, ResType, ResourceName, ResourceDesc, DtCreation
            FROM Applications
            WHERE ResourceName = @resourceName;
            """;
        command.Parameters.AddWithValue("@resourceName", resourceName);

        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? MapApplication(reader) : null;
    }

    public async Task<Application> CreateApplicationAsync(string? requestedName, string resourceDesc)
    {
        var name = string.IsNullOrWhiteSpace(requestedName) || await ApplicationExistsAsync(requestedName)
            ? await GenerateUniqueNameAsync("app", ApplicationExistsAsync)
            : requestedName;

        var app = new Application
        {
            ResType = "application",
            ResourceName = name,
            ResourceDesc = resourceDesc,
            DtCreation = NowIso()
        };

        await using var connection = await OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Applications (ResType, ResourceName, ResourceDesc, DtCreation)
            VALUES (@resType, @resourceName, @resourceDesc, @dtCreation);
            """;
        command.Parameters.AddWithValue("@resType", app.ResType);
        command.Parameters.AddWithValue("@resourceName", app.ResourceName);
        command.Parameters.AddWithValue("@resourceDesc", app.ResourceDesc);
        command.Parameters.AddWithValue("@dtCreation", app.DtCreation);

        await command.ExecuteNonQueryAsync();
        return app;
    }

    public async Task<Application?> UpdateApplicationAsync(string resourceName, string resourceDesc)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE Applications
            SET ResourceDesc = @resourceDesc
            WHERE ResourceName = @resourceName;
            """;
        command.Parameters.AddWithValue("@resourceDesc", resourceDesc);
        command.Parameters.AddWithValue("@resourceName", resourceName);

        var rows = await command.ExecuteNonQueryAsync();
        if (rows == 0) return null;

        return await GetApplicationByNameAsync(resourceName);
    }

    public async Task<bool> DeleteApplicationAsync(string resourceName)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Applications WHERE ResourceName = @resourceName;";
        command.Parameters.AddWithValue("@resourceName", resourceName);

        return await command.ExecuteNonQueryAsync() > 0;
    }

#endregion

#region  Channel
    public async Task<bool> ChannelExistsAsync(string appName, string channelName)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT 1
            FROM Channels c
            INNER JOIN Applications a ON c.AppID = a.Id
            WHERE a.ResourceName = @appName AND c.ResourceName = @channelName
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("@appName", appName);
        command.Parameters.AddWithValue("@channelName", channelName);
        return await command.ExecuteScalarAsync() is not null;
    }

    public async Task<List<Channel>?> GetAllChannelsAsync(string appName)
    {
        var app = await GetApplicationByNameAsync(appName);
        if (app is null) return null;

        var channels = new List<Channel>();
        await using var connection = await OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id, ResType, ResourceName, ResourceDesc, DtCreation, AppID
            FROM Channels
            WHERE AppID = @appId
            ORDER BY Id;
            """;
        command.Parameters.AddWithValue("@appId", app.Id);

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            channels.Add(MapChannel(reader));
        }
        return channels;
    }

    public async Task<Channel?> GetChannelByNameAsync(string appName, string channelName)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT c.Id, c.ResType, c.ResourceName, c.ResourceDesc, c.DtCreation, c.AppID
            FROM Channels c
            INNER JOIN Applications a ON c.AppID = a.Id
            WHERE a.ResourceName = @appName AND c.ResourceName = @channelName;
            """;
        command.Parameters.AddWithValue("@appName", appName);
        command.Parameters.AddWithValue("@channelName", channelName);

        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? MapChannel(reader) : null;
    }

    public async Task<Channel?> CreateChannelAsync(string appName, string? requestedName, string resourceDesc)
    {
        var app = await GetApplicationByNameAsync(appName);
        if (app is null) return null;

        var name = string.IsNullOrWhiteSpace(requestedName) || await ChannelExistsAsync(appName, requestedName)
            ? await GenerateUniqueNameAsync("channel", candidate => ChannelExistsAsync(appName, candidate))
            : requestedName;

        var channel = new Channel
        {
            ResType = "channel",
            ResourceName = name,
            ResourceDesc = resourceDesc,
            DtCreation = NowIso(),
            AppId = app.Id
        };

        await using var connection = await OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Channels (ResType, ResourceName, ResourceDesc, DtCreation, AppID)
            VALUES (@resType, @resourceName, @resourceDesc, @dtCreation, @appId);
            """;
        command.Parameters.AddWithValue("@resType", channel.ResType);
        command.Parameters.AddWithValue("@resourceName", channel.ResourceName);
        command.Parameters.AddWithValue("@resourceDesc", channel.ResourceDesc);
        command.Parameters.AddWithValue("@dtCreation", channel.DtCreation);
        command.Parameters.AddWithValue("@appId", channel.AppId);

        await command.ExecuteNonQueryAsync();
        return channel;
    }

    public async Task<Channel?> UpdateChannelAsync(string appName, string channelName, string resourceDesc)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE Channels
            SET ResourceDesc = @resourceDesc
            WHERE ResourceName = @channelName
              AND AppID = (SELECT Id FROM Applications WHERE ResourceName = @appName);
            """;
        command.Parameters.AddWithValue("@resourceDesc", resourceDesc);
        command.Parameters.AddWithValue("@channelName", channelName);
        command.Parameters.AddWithValue("@appName", appName);

        var rows = await command.ExecuteNonQueryAsync();
        if (rows == 0) return null;

        return await GetChannelByNameAsync(appName, channelName);
    }

    public async Task<bool> DeleteChannelAsync(string appName, string channelName)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            DELETE FROM Channels
            WHERE ResourceName = @channelName
              AND AppID = (SELECT Id FROM Applications WHERE ResourceName = @appName);
            """;
        command.Parameters.AddWithValue("@channelName", channelName);
        command.Parameters.AddWithValue("@appName", appName);

        return await command.ExecuteNonQueryAsync() > 0;
    }

#endregion

#region Maps
    private static Application MapApplication(SqliteDataReader r) => new()
    {
        Id = r.GetInt32(0),
        ResType = r.GetString(1),
        ResourceName = r.GetString(2),
        ResourceDesc = r.GetString(3),
        DtCreation = r.GetString(4)
    };

    private static Channel MapChannel(SqliteDataReader r) => new()
    {
        Id = r.GetInt32(0),
        ResType = r.GetString(1),
        ResourceName = r.GetString(2),
        ResourceDesc = r.GetString(3),
        DtCreation = r.GetString(4),
        AppId = r.GetInt32(5)
    };
#endregion
}