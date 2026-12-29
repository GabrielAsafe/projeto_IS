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

CREATE INDEX IF NOT EXISTS ix_data_records_expiration ON data_records(expires_at);
CREATE INDEX IF NOT EXISTS ix_subscriptions_expiration ON subscriptions(expires_at);
CREATE INDEX IF NOT EXISTS ix_subscriptions_channel_event ON subscriptions(channel_id, evt);

-- [PROPOSTA Q-03] No mesmo channel nomes de records e subscriptions não se repetem.
-- Validação ao nível da BD, além da geração de nome única no serviço público.
CREATE TRIGGER IF NOT EXISTS tr_data_records_cross_name_insert
BEFORE INSERT ON data_records
WHEN EXISTS (
    SELECT 1 FROM subscriptions s
    WHERE s.channel_id = NEW.channel_id AND s.resource_name = NEW.resource_name
)
BEGIN
    SELECT RAISE(ABORT, 'resource-name already used in channel');
END;

CREATE TRIGGER IF NOT EXISTS tr_subscriptions_cross_name_insert
BEFORE INSERT ON subscriptions
WHEN EXISTS (
    SELECT 1 FROM data_records r
    WHERE r.channel_id = NEW.channel_id AND r.resource_name = NEW.resource_name
)
BEGIN
    SELECT RAISE(ABORT, 'resource-name already used in channel');
END;

CREATE TRIGGER IF NOT EXISTS tr_data_records_cross_name_update
BEFORE UPDATE OF resource_name, channel_id ON data_records
WHEN EXISTS (
    SELECT 1 FROM subscriptions s
    WHERE s.channel_id = NEW.channel_id AND s.resource_name = NEW.resource_name
)
BEGIN
    SELECT RAISE(ABORT, 'resource-name already used in channel');
END;

CREATE TRIGGER IF NOT EXISTS tr_subscriptions_cross_name_update
BEFORE UPDATE OF resource_name, channel_id ON subscriptions
WHEN EXISTS (
    SELECT 1 FROM data_records r
    WHERE r.channel_id = NEW.channel_id AND r.resource_name = NEW.resource_name
)
BEGIN
    SELECT RAISE(ABORT, 'resource-name already used in channel');
END;
