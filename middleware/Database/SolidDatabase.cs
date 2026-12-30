using ApplicationSOLID;
using ChannelSOLID;
using DataRecordSOLID;
using Microsoft.Data.Sqlite;
using SubscriptionSOLID;

namespace DatabaseSOLID;

public class SOLIDDatabase
{

    private readonly string _connectionString;

    public SOLIDDatabase(
    IConfiguration configuration,
    IHostEnvironment environment)
    {
        var configured =
            configuration.GetConnectionString("DefaultConnection")
            ?? "Data Source=SOLID.db";

        _connectionString = ResolveConnectionString(
            configured,
            environment.ContentRootPath);
    }
   private static string ResolveConnectionString(
    string cs,
    string contentRoot)
    {
        var builder = new SqliteConnectionStringBuilder(cs);

        if (!Path.IsPathRooted(builder.DataSource))
        {
            builder.DataSource = Path.GetFullPath(
                builder.DataSource,
                contentRoot);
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

    public async Task InitializeAsync()
    {
        await using var connection = await OpenConnectionAsync();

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

        command.CommandText +=
            @"
                CREATE TABLE IF NOT EXISTS DataRecords (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    ResType TEXT NOT NULL,
                    ResourceName TEXT NOT NULL,
                    ContentType TEXT NOT NULL,
                    Content TEXT NOT NULL,
                    DtCreation TEXT NOT NULL,
                    DtExpiration TEXT NOT NULL,
                    ChannelID INTEGER NOT NULL,
                    FOREIGN KEY (ChannelID) REFERENCES Channels(Id)
                        ON DELETE CASCADE
                        ON UPDATE NO ACTION,
                    UNIQUE (ChannelID, ResourceName)
                );
            ";

        command.CommandText +=
            @"
                CREATE TABLE IF NOT EXISTS Subscriptions (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    ResType TEXT NOT NULL,
                    ResourceName TEXT NOT NULL,
                    EVT INTEGER NOT NULL,
                    Endpoint TEXT NOT NULL,
                    DtCreation TEXT NOT NULL,
                    DtExpiration TEXT NOT NULL,
                    ChannelID INTEGER NOT NULL,
                    FOREIGN KEY (ChannelID) REFERENCES Channels(Id)
                        ON DELETE CASCADE
                        ON UPDATE NO ACTION,
                    UNIQUE (ChannelID, ResourceName)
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

    #region  Channels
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

    #region Data Records

    public async Task<bool> DataRecordExistsAsync(string appName, string channelName, string resourceName)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT 1
            FROM DataRecords dr
            INNER JOIN Channels c ON dr.ChannelID = c.Id
            INNER JOIN Applications a ON c.AppID = a.Id
            WHERE a.ResourceName = @appName
              AND c.ResourceName = @channelName
              AND dr.ResourceName = @resourceName
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("@appName", appName);
        command.Parameters.AddWithValue("@channelName", channelName);
        command.Parameters.AddWithValue("@resourceName", resourceName);
        return await command.ExecuteScalarAsync() is not null;
    }

    public async Task<List<DataRecord>?> GetAllDataRecordsAsync(string appName, string channelName)
    {
        var channel = await GetChannelByNameAsync(appName, channelName);
        if (channel is null) return null;

        var records = new List<DataRecord>();
        await using var connection = await OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id, ResType, ResourceName, ContentType, Content, DtCreation, DtExpiration, ChannelID
            FROM DataRecords
            WHERE ChannelID = @channelId
            ORDER BY Id;
            """;
        command.Parameters.AddWithValue("@channelId", channel.Id);

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            records.Add(MapDataRecord(reader));
        }
        return records;
    }

    public async Task<DataRecord?> GetDataRecordByNameAsync(string appName, string channelName, string resourceName)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT dr.Id, dr.ResType, dr.ResourceName, dr.ContentType, dr.Content,
                   dr.DtCreation, dr.DtExpiration, dr.ChannelID
            FROM DataRecords dr
            INNER JOIN Channels c ON dr.ChannelID = c.Id
            INNER JOIN Applications a ON c.AppID = a.Id
            WHERE a.ResourceName = @appName
              AND c.ResourceName = @channelName
              AND dr.ResourceName = @resourceName;
            """;
        command.Parameters.AddWithValue("@appName", appName);
        command.Parameters.AddWithValue("@channelName", channelName);
        command.Parameters.AddWithValue("@resourceName", resourceName);

        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? MapDataRecord(reader) : null;
    }

    public async Task<DataRecord?> CreateDataRecordAsync(
        string appName,
        string channelName,
        string requestedName,
        string contentType,
        string content,
        string dtExpiration)
    {
        var channel = await GetChannelByNameAsync(appName, channelName);
        if (channel is null) return null;

        var name = string.IsNullOrWhiteSpace(requestedName) || await DataRecordExistsAsync(appName, channelName, requestedName)
            ? await GenerateUniqueNameAsync("dr", candidate => DataRecordExistsAsync(appName, channelName, candidate))
            : requestedName;

        var record = new DataRecord
        {
            ResourceName = name,
            ContentType = contentType,
            Content = content,
            DtCreation = NowIso(),
            DtExpiration = dtExpiration ?? string.Empty,
            ChannelId = channel.Id
        };

        await using var connection = await OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO DataRecords
                (ResType, ResourceName, ContentType, Content, DtCreation, DtExpiration, ChannelID)
            VALUES
                (@resType, @resourceName, @contentType, @content, @dtCreation, @dtExpiration, @channelId);
            """;
        command.Parameters.AddWithValue("@resType", record.ResType);
        command.Parameters.AddWithValue("@resourceName", record.ResourceName);
        command.Parameters.AddWithValue("@contentType", record.ContentType);
        command.Parameters.AddWithValue("@content", record.Content);
        command.Parameters.AddWithValue("@dtCreation", record.DtCreation);
        command.Parameters.AddWithValue("@dtExpiration", record.DtExpiration);
        command.Parameters.AddWithValue("@channelId", record.ChannelId);

        await command.ExecuteNonQueryAsync();
        return record;
    }

    public async Task<DataRecord?> DeleteDataRecordAsync(string appName, string channelName, string resourceName)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            DELETE FROM DataRecords
            WHERE ResourceName = @resourceName
              AND ChannelID = (
                  SELECT c.Id
                  FROM Channels c
                  INNER JOIN Applications a ON c.AppID = a.Id
                  WHERE a.ResourceName = @appName
                    AND c.ResourceName = @channelName
              )
            RETURNING Id, ResType, ResourceName, ContentType, Content,
                      DtCreation, DtExpiration, ChannelID;
            """;
        command.Parameters.AddWithValue("@appName", appName);
        command.Parameters.AddWithValue("@channelName", channelName);
        command.Parameters.AddWithValue("@resourceName", resourceName);

        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? MapDataRecord(reader) : null;
    }

    public List<(DataRecord record, string path)> GetExpiredDataRecords()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT dr.Id, dr.ResType, dr.ResourceName, dr.ContentType, dr.Content,
                   dr.DtCreation, dr.DtExpiration, dr.ChannelID,
                   a.ResourceName, c.ResourceName
            FROM DataRecords dr
            INNER JOIN Channels c ON dr.ChannelID = c.Id
            INNER JOIN Applications a ON c.AppID = a.Id
            WHERE dr.DtExpiration != ''
            AND julianday(dr.DtExpiration) <= julianday('now');
            """;
        
        //julianday fix the time zome problem that happens during conversion
    

        var records = new List<(DataRecord record, string path)>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var record = new DataRecord
            {
                Id = reader.GetInt32(0),
                ResType = reader.GetString(1),
                ResourceName = reader.GetString(2),
                ContentType = reader.GetString(3),
                Content = reader.GetString(4),
                DtCreation = reader.GetString(5),
                DtExpiration = reader.GetString(6),
                ChannelId = reader.GetInt32(7)
            };
            var path = middleware.Services.DataRecordService.GetResourcePath(
                reader.GetString(8), reader.GetString(9), record.ResourceName);
            records.Add((record, path));
        }
        return records;
    }

    public bool DeleteExpiredDataRecord(int id)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM DataRecords WHERE Id = @id;";
        command.Parameters.AddWithValue("@id", id);
        return command.ExecuteNonQuery() > 0;
    }

    #endregion

    #region Subscriptions

    public async Task<bool> SubscriptionExistsAsync(string appName, string channelName, string resourceName)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT 1
            FROM Subscriptions s
            INNER JOIN Channels c ON s.ChannelID = c.Id
            INNER JOIN Applications a ON c.AppID = a.Id
            WHERE a.ResourceName = @appName
              AND c.ResourceName = @channelName
              AND s.ResourceName = @resourceName
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("@appName", appName);
        command.Parameters.AddWithValue("@channelName", channelName);
        command.Parameters.AddWithValue("@resourceName", resourceName);
        return await command.ExecuteScalarAsync() is not null;
    }

    public async Task<List<Subscription>?> GetAllSubscriptionsAsync(string appName, string channelName)
    {
        var channel = await GetChannelByNameAsync(appName, channelName);
        if (channel is null) return null;

        var subscriptions = new List<Subscription>();
        await using var connection = await OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id, ResType, ResourceName, EVT, Endpoint, DtCreation, DtExpiration, ChannelID
            FROM Subscriptions
            WHERE ChannelID = @channelId
            ORDER BY Id;
            """;
        command.Parameters.AddWithValue("@channelId", channel.Id);

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            subscriptions.Add(MapSubscription(reader));
        }
        return subscriptions;
    }

    public async Task<Subscription?> GetSubscriptionByNameAsync(
        string appName,
        string channelName,
        string resourceName)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT s.Id, s.ResType, s.ResourceName, s.EVT, s.Endpoint,
                   s.DtCreation, s.DtExpiration, s.ChannelID
            FROM Subscriptions s
            INNER JOIN Channels c ON s.ChannelID = c.Id
            INNER JOIN Applications a ON c.AppID = a.Id
            WHERE a.ResourceName = @appName
              AND c.ResourceName = @channelName
              AND s.ResourceName = @resourceName;
            """;
        command.Parameters.AddWithValue("@appName", appName);
        command.Parameters.AddWithValue("@channelName", channelName);
        command.Parameters.AddWithValue("@resourceName", resourceName);

        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? MapSubscription(reader) : null;
    }

    public async Task<Subscription?> CreateSubscriptionAsync(
        string appName,
        string channelName,
        string requestedName,
        int evt,
        string endpoint,
        string dtExpiration)
    {
        var channel = await GetChannelByNameAsync(appName, channelName);
        if (channel is null) return null;

        var name = string.IsNullOrWhiteSpace(requestedName) || await SubscriptionExistsAsync(appName, channelName, requestedName)
            ? await GenerateUniqueNameAsync("sub", candidate => SubscriptionExistsAsync(appName, channelName, candidate))
            : requestedName;

        var subscription = new Subscription
        {
            ResType = "subscription",
            ResourceName = name,
            EVT = evt,
            Endpoint = endpoint,
            DtCreation = NowIso(),
            DtExpiration = dtExpiration ?? string.Empty,
            ChannelId = channel.Id
        };

        await using var connection = await OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Subscriptions
                (ResType, ResourceName, EVT, Endpoint, DtCreation, DtExpiration, ChannelID)
            VALUES
                (@resType, @resourceName, @evt, @endpoint, @dtCreation, @dtExpiration, @channelId);
            """;
        command.Parameters.AddWithValue("@resType", subscription.ResType);
        command.Parameters.AddWithValue("@resourceName", subscription.ResourceName);
        command.Parameters.AddWithValue("@evt", subscription.EVT);
        command.Parameters.AddWithValue("@endpoint", subscription.Endpoint);
        command.Parameters.AddWithValue("@dtCreation", subscription.DtCreation);
        command.Parameters.AddWithValue("@dtExpiration", subscription.DtExpiration);
        command.Parameters.AddWithValue("@channelId", subscription.ChannelId);

        await command.ExecuteNonQueryAsync();
        return subscription;
    }

    public async Task<bool> DeleteSubscriptionAsync(
        string appName,
        string channelName,
        string resourceName)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            DELETE FROM Subscriptions
            WHERE ResourceName = @resourceName
              AND ChannelID = (
                  SELECT c.Id
                  FROM Channels c
                  INNER JOIN Applications a ON c.AppID = a.Id
                  WHERE a.ResourceName = @appName
                    AND c.ResourceName = @channelName
              );
            """;
        command.Parameters.AddWithValue("@appName", appName);
        command.Parameters.AddWithValue("@channelName", channelName);
        command.Parameters.AddWithValue("@resourceName", resourceName);

        return await command.ExecuteNonQueryAsync() > 0;
    }

    public List<Dictionary<string, object?>> GetInterestedSubscriptions(
        int channelId,
        int eventType)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Endpoint
            FROM Subscriptions
            WHERE ChannelID = @channelId
            AND EVT = @eventType
            AND (
                DtExpiration = ''
                OR julianday(DtExpiration) > julianday('now')
            );
            """;
        command.Parameters.AddWithValue("@channelId", channelId);
        command.Parameters.AddWithValue("@eventType", eventType);


        var subscriptions = new List<Dictionary<string, object?>>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            subscriptions.Add(new Dictionary<string, object?>
            {
                ["endpoint"] = reader.GetString(0)
            });
        }
        return subscriptions;
    }

    public int DeleteExpiredSubscriptions()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            DELETE FROM Subscriptions
            WHERE DtExpiration != ''
            AND julianday(DtExpiration) <= julianday('now');
            """;
        
        return command.ExecuteNonQuery();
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

    private static DataRecord MapDataRecord(SqliteDataReader r) => new()
    {
        Id = r.GetInt32(0),
        ResType = r.GetString(1),
        ResourceName = r.GetString(2),
        ContentType = r.GetString(3),
        Content = r.GetString(4),
        DtCreation = r.GetString(5),
        DtExpiration = r.GetString(6),
        ChannelId = r.GetInt32(7)
    };

    private static Subscription MapSubscription(SqliteDataReader r) => new()
    {
        Id = r.GetInt32(0),
        ResType = r.GetString(1),
        ResourceName = r.GetString(2),
        EVT = r.GetInt32(3),
        Endpoint = r.GetString(4),
        DtCreation = r.GetString(5),
        DtExpiration = r.GetString(6),
        ChannelId = r.GetInt32(7)
    };
    #endregion
}