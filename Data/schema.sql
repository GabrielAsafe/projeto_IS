-- IDs are internal and are not exposed by the JSON REST API.
PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS Applications (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    ResType TEXT NOT NULL,
    ResourceName TEXT UNIQUE NOT NULL,
    ResourceDesc TEXT NOT NULL,
    DtCreation TEXT NOT NULL
);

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
