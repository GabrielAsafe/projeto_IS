-- Sample data for the schema created by SOLIDDatabase.InitializeAsync.
PRAGMA foreign_keys = ON;

INSERT INTO Applications (ResType, ResourceName, ResourceDesc, DtCreation)
VALUES (
    'application',
    'app1',
    'Application required by assignment',
    strftime('%Y-%m-%dT%H:%M:%S', 'now')
);

INSERT INTO Channels (ResType, ResourceName, ResourceDesc, DtCreation, AppID)
VALUES (
    'channel',
    'channel1',
    'Channel required by assignment',
    strftime('%Y-%m-%dT%H:%M:%S', 'now'),
    (SELECT Id FROM Applications WHERE ResourceName = 'app1')
);

INSERT INTO DataRecords (
    ResType, ResourceName, ContentType, Content, DtCreation, DtExpiration, ChannelID
)
VALUES (
    'data-record',
    'dr1',
    'application/json',
    '{"humidity":45}',
    strftime('%Y-%m-%dT%H:%M:%S', 'now'),
    '',
    (
        SELECT ch.Id
        FROM Channels ch
        JOIN Applications app ON ch.AppID = app.Id
        WHERE app.ResourceName = 'app1' AND ch.ResourceName = 'channel1'
    )
);

INSERT INTO Subscriptions (
    ResType, ResourceName, EVT, Endpoint, DtCreation, DtExpiration, ChannelID
)
VALUES (
    'subscription',
    'sub1',
    1,
    'http://localhost:9090/notifications',
    strftime('%Y-%m-%dT%H:%M:%S', 'now'),
    '',
    (
        SELECT ch.Id
        FROM Channels ch
        JOIN Applications app ON ch.AppID = app.Id
        WHERE app.ResourceName = 'app1' AND ch.ResourceName = 'channel1'
    )
);

-- Subscription without expiration for testing subscription operations.
INSERT INTO Subscriptions (
    ResType, ResourceName, EVT, Endpoint, DtCreation, DtExpiration, ChannelID
)
SELECT
    'subscription',
    'sub-delete',
    2,
    'http://localhost:9090/notifications',
    strftime('%Y-%m-%dT%H:%M:%S', 'now'),
<<<<<<< HEAD
    '',
    ch.Id
FROM Channels ch
JOIN Applications app ON ch.AppID = app.Id
WHERE app.ResourceName = 'app1'
  AND ch.ResourceName = 'channel1';

-- Data record that expires shortly after seeding.
INSERT INTO DataRecords (
    ResType, ResourceName, ContentType, Content, DtCreation, DtExpiration, ChannelID
)
SELECT
    'data-record',
=======
    NULL
FROM channels ch
JOIN applications app
    ON ch.application_id = app.id
WHERE app.resource_name = 'app1'
  AND ch.resource_name = 'channel1';




INSERT INTO data_records(
    channel_id,
    resource_name,
    content_type,
    content,
    created_at,
    expires_at
)
SELECT
    ch.id,
>>>>>>> origin/Sensor_Vale_Simlation
    'dr-expiration-test',
    'text/plain',
    '25',
    strftime('%Y-%m-%dT%H:%M:%S', 'now'),
<<<<<<< HEAD
    strftime('%Y-%m-%dT%H:%M:%S', 'now', '+20 seconds'),
    ch.Id
FROM Channels ch
JOIN Applications app ON ch.AppID = app.Id
WHERE app.ResourceName = 'app1'
  AND ch.ResourceName = 'channel1';

-- Subscription that expires shortly after seeding.
INSERT INTO Subscriptions (
    ResType, ResourceName, EVT, Endpoint, DtCreation, DtExpiration, ChannelID
)
SELECT
    'subscription',
    'sub2',
    2,
    'http://localhost:9090/notifications',
    strftime('%Y-%m-%dT%H:%M:%S', 'now'),
    strftime('%Y-%m-%dT%H:%M:%S', 'now', '+20 seconds'),
    ch.Id
FROM Channels ch
JOIN Applications app ON ch.AppID = app.Id
WHERE app.ResourceName = 'app1'
  AND ch.ResourceName = 'channel1';
=======
    strftime('%Y-%m-%dT%H:%M:%S', 'now', '+20 seconds')
FROM channels ch
JOIN applications app
    ON ch.application_id = app.id
WHERE app.resource_name = 'app1'
  AND ch.resource_name = 'channel1';


  --subscrição para testar criações 
INSERT INTO subscriptions(channel_id,resource_name,evt,endpoint,created_at,expires_at)
VALUES((SELECT ch.id FROM channels ch 
        JOIN applications app ON ch.application_id=app.id 
        WHERE app.resource_name='app1' AND ch.resource_name='channel1'),
        'sub2',2,'http://localhost:9090/notifications', 
        strftime('%Y-%m-%dT%H:%M:%S', 'now'),
    strftime('%Y-%m-%dT%H:%M:%S', 'now', '+20 seconds'));
>>>>>>> origin/Sensor_Vale_Simlation
