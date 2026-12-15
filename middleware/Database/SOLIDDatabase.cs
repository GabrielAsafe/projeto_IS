using Microsoft.Data.Sqlite;
using ApplicationSOLID;
using ChannelSOLID;

namespace DatabaseSOLID;

public class SOLIDDatabase
{

    private string connectionString = "Data Source=SOLID.db";
    public SOLIDDatabase()
    {
        CreateDatabase();
    }

    private void CreateDatabase()
    {
        using SqliteConnection connection = new SqliteConnection(connectionString);
        connection.Open();

        SqliteCommand command = connection.CreateCommand();

        command.CommandText =
        @"
        CREATE TABLE IF NOT EXISTS Applications
        (
        Id INTEGER PRIMARY KEY AUTOINCREMENT, 
        ResType TEXT NOT NULL,
        ResourceName TEXT UNIQUE NOT NULL,
        ResourceDesc TEXT NOT NULL,
        DtCreation TEXT NOT NULL
        );
        ";

        command.CommandText +=
        @"
        CREATE TABLE IF NOT EXISTS Channels
        (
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

    public List<Application> GetAllApplications()
    {

        List<Application> applications = new();
        using SqliteConnection connection = new SqliteConnection(connectionString);
        connection.Open();

        SqliteCommand command = connection.CreateCommand();

        command.CommandText =
        @"
        SELECT * FROM Applications;
        ";


        var reader = command.ExecuteReader();

        while (reader.Read())
        {
            applications.Add(new Application
            {
                ResType = reader.GetString(1),
                ResourceName = reader.GetString(2),
                ResourceDesc = reader.GetString(3),
                DtCreation = reader.GetString(4)
            });
        }

        return applications;

    }

    public Application? GetApplicationsByName(string resourceName)
    {
        using SqliteConnection connection = new SqliteConnection(connectionString);
        connection.Open();

        using SqliteCommand command = connection.CreateCommand();

        command.CommandText = @"
        SELECT Id, ResType, ResourceName, ResourceDesc, DtCreation
        FROM Applications
        WHERE ResourceName = @resourceName;
    ";

        command.Parameters.AddWithValue("@resourceName", resourceName);

        using SqliteDataReader reader = command.ExecuteReader();

        if (!reader.Read())
        {
            return null;
        }

        return new Application
        {   
            id = reader.GetInt32(0),
            ResType = reader.GetString(1),
            ResourceName = reader.GetString(2),
            ResourceDesc = reader.GetString(3),
            DtCreation = reader.GetString(4)
        };
    }


    public async Task<String> CreateApplication(Application application)
    {

        using SqliteConnection connection = new SqliteConnection(connectionString);
        connection.Open();

        string sql =
        $@"
        INSERT INTO Applications ( ResType, ResourceName, ResourceDesc, DtCreation) 
        VALUES  (  @resType, @resourceName, @resourceDes, @dtCreation);
        ";

        var command = new SqliteCommand(sql, connection);

        command.Parameters.AddWithValue("@resType", application.ResType);
        command.Parameters.AddWithValue("@resourceName", application.ResourceName);
        command.Parameters.AddWithValue("@resourceDes", application.ResourceDesc);
        command.Parameters.AddWithValue("@dtCreation", application.DtCreation);

        await command.ExecuteNonQueryAsync();

        return application.ResourceName;
    }

    public int UpdateApplication(string resourceName, Application application)
    {

        using SqliteConnection connection = new SqliteConnection(connectionString);
        connection.Open();

        string sql =
        $@"
        UPDATE Applications 
        SET ResType=@resType, ResourceName=@resourceName, ResourceDesc=@resourceDes, DtCreation=@dtCreation 
        WHERE ResourceName = @resourceName;
        ";

        var command = new SqliteCommand(sql, connection);

        command.Parameters.AddWithValue("@resType", application.ResType);
        command.Parameters.AddWithValue("@resourceName", resourceName);
        command.Parameters.AddWithValue("@resourceDes", application.ResourceDesc);
        command.Parameters.AddWithValue("@dtCreation", application.DtCreation);

        int linhasAfetadas = command.ExecuteNonQuery();


        return (linhasAfetadas > 0) ? 1 : 0;
    }

    public int DeleteApplication(string resourceName)
    {

        using SqliteConnection connection = new SqliteConnection(connectionString);
        connection.Open();

        string sql =
        $@"
        DELETE FROM Applications
        WHERE ResourceName = @resourceName;
        ";

        var command = new SqliteCommand(sql, connection);

        command.Parameters.AddWithValue("@resourceName", resourceName);

        int linhasAfetadas = command.ExecuteNonQuery();


        return (linhasAfetadas > 0) ? 1 : 0;
    }

    public List<Channel> GetAllChannels(string appName)
    {

        List<Channel> Channels = new();
        using SqliteConnection connection = new SqliteConnection(connectionString);
        connection.Open();

        SqliteCommand command = connection.CreateCommand();

        command.CommandText =
        @"
        SELECT * FROM Channels
        WHERE appID = $appID;
        ";

        Application? application = GetApplicationsByName(appName);

        command.Parameters.AddWithValue("$appID", application!.id);

        var reader = command.ExecuteReader();

        while (reader.Read())
        {
            Channels.Add(
                new Channel
                {
                    ResType = reader.GetString(1),
                    ResourceName = reader.GetString(2),
                    ResourceDesc = reader.GetString(3),
                    DtCreation = reader.GetString(4)
                }
            );
        }

        return Channels;

    }

    public Channel? GetChannelByName(string appName, string resourceName)
    {
        using SqliteConnection connection = new SqliteConnection(connectionString);
        connection.Open();

        using SqliteCommand command = connection.CreateCommand();

        command.CommandText = @"
        SELECT ResType, ResourceName, ResourceDesc, DtCreation
        FROM Channels
        WHERE appID = $appID AND ResourceName = $resourceName;
    ";

        Application? application = GetApplicationsByName(appName);

        command.Parameters.AddWithValue("$appID", application!.id);
        command.Parameters.AddWithValue("$resourceName", resourceName);

        using SqliteDataReader reader = command.ExecuteReader();

        if (!reader.Read())
        {
            return null;
        }

        return new Channel
        {
            ResType = reader.GetString(0),
            ResourceName = reader.GetString(1),
            ResourceDesc = reader.GetString(2),
            DtCreation = reader.GetString(3)
        };
    }


    public async Task<string> CreateChannel(string appName, Channel channel)
    {

        using SqliteConnection connection = new SqliteConnection(connectionString);
        connection.Open();

        string sql =
        $@"
        INSERT INTO Channels ( ResourceName, ResType, ResourceDesc, DtCreation, AppID) 
        VALUES  ( @resourceName, @resType, @resourceDes, @dtCreation, @appID);
        ";

        var command = new SqliteCommand(sql, connection);

        command.Parameters.AddWithValue("@resType", channel.ResType);
        command.Parameters.AddWithValue("@resourceName", channel.ResourceName);
        command.Parameters.AddWithValue("@resourceDes", channel.ResourceDesc);
        command.Parameters.AddWithValue("@dtCreation", channel.DtCreation);

        Application? application = GetApplicationsByName(appName);

        command.Parameters.AddWithValue("$appID", application!.id);

        await command.ExecuteNonQueryAsync();

        return channel.ResourceName;
    }

    public int UpdateChannel(string appName, string resourceName, Channel Channel)
    {

        using SqliteConnection connection = new SqliteConnection(connectionString);
        connection.Open();

        string sql =
        $@"
        UPDATE Channels 
        SET ResType=@resType, ResourceName=@resourceName, ResourceDesc=@resourceDes, DtCreation=@dtCreation 
        WHERE appID = $appID AND ResourceName = @resourceName;
        ";

        var command = new SqliteCommand(sql, connection);

        Application? application = GetApplicationsByName(appName);

        command.Parameters.AddWithValue("$appID", application!.id);
        command.Parameters.AddWithValue("@resourceName", resourceName);
        command.Parameters.AddWithValue("@resType", Channel.ResType);
        command.Parameters.AddWithValue("@resourceDes", Channel.ResourceDesc);
        command.Parameters.AddWithValue("@dtCreation", Channel.DtCreation);

        int linhasAfetadas = command.ExecuteNonQuery();


        return (linhasAfetadas > 0) ? 1 : 0;
    }

    public int DeleteChannel(string appName, string resourceName)
    {

        using SqliteConnection connection = new SqliteConnection(connectionString);
        connection.Open();

        string sql =
        $@"
        DELETE FROM Channels
        WHERE appID = $appID AND ResourceName = @resourceName;
        ";

        var command = new SqliteCommand(sql, connection);

        Application? application = GetApplicationsByName(appName);

        command.Parameters.AddWithValue("$appID", application!.id);
        command.Parameters.AddWithValue("@resourceName", resourceName);

        int linhasAfetadas = command.ExecuteNonQuery();

        return (linhasAfetadas > 0) ? 1 : 0;
    }
}
