-- Sample data required by the assignment (Spec §2.4).
PRAGMA foreign_keys = ON;

INSERT OR IGNORE INTO Applications (
    ResType, ResourceName, ResourceDesc, DtCreation
)
VALUES (
    'application',
    'app1',
    'Application required by assignment',
    strftime('%Y-%m-%dT%H:%M:%S', 'now')
);

INSERT OR IGNORE INTO Channels (
    ResType, ResourceName, ResourceDesc, DtCreation, AppID
)
SELECT
    'channel',
    'channel1',
    'Channel required by assignment',
    strftime('%Y-%m-%dT%H:%M:%S', 'now'),
    Id
FROM Applications
WHERE ResourceName = 'app1';

INSERT OR IGNORE INTO DataRecords (
    ResType, ResourceName, ContentType, Content, DtCreation, DtExpiration, ChannelID
)
SELECT
    'data-record',
    'dr1',
    'application/json',
    '{"humidity":45}',
    strftime('%Y-%m-%dT%H:%M:%S', 'now'),
    '',
    ch.Id
FROM Channels ch
INNER JOIN Applications app ON ch.AppID = app.Id
WHERE app.ResourceName = 'app1'
  AND ch.ResourceName = 'channel1';

INSERT OR IGNORE INTO Subscriptions (
    ResType, ResourceName, EVT, Endpoint, DtCreation, DtExpiration, ChannelID
)
SELECT
    'subscription',
    'sub1',
    1,
    'http://localhost:9090/notifications',
    strftime('%Y-%m-%dT%H:%M:%S', 'now'),
    '',
    ch.Id
FROM Channels ch
INNER JOIN Applications app ON ch.AppID = app.Id
WHERE app.ResourceName = 'app1'
  AND ch.ResourceName = 'channel1';