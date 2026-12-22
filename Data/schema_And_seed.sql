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

INSERT OR IGNORE INTO Applications (ResType, ResourceName, ResourceDesc, DtCreation)
VALUES ('application', 'app1', 'Default sample application', '2026-12-01T10:00:00');

INSERT OR IGNORE INTO Channels (ResType, ResourceName, ResourceDesc, DtCreation, AppID)
SELECT 'channel', 'channel1', 'Default sample channel', '2026-12-01T10:05:00', Id
FROM Applications WHERE ResourceName = 'app1';
