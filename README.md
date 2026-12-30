# SOLID — Service-Oriented Layer for Interoperable Data

Integration of Systems · 2026/2027 · ESTG, Polytechnic of Leiria

SOLID is a .NET 10 middleware that stores applications, channels, data records and subscriptions in SQLite. Clients use the REST API to manage resources and discover paths. The middleware sends HTTP and MQTT notifications when records are created or deleted.

The irrigation simulation has two applications. MoistureSensor publishes a humidity reading every second. WaterValve opens below the configured threshold and closes at or above it. It records notifications in XML and validates them against the [notification schema](Simulation/Schemas/notifications.xsd).

## Regression tests

The [RegressionV2 suite](Test/RegressionV2/regression.py) contains **34 test cases**. Run the four profiles below from the repository root. The commands use Bash and assume that the services run on the same machine.

| Profile | Cases | What it checks |
| --- | ---: | --- |
| Offline | 8 | SQLite integrity, required sample, SQL reconstruction, constraints, timestamps, stored humidity and XSD |
| Middleware and MQTT | 21 | CRUD, immutable resources, discovery, automatic names, invalid requests, expiration, HTTP and MQTT delivery, OpenAPI routes and headers |
| WaterValve | 4 | Threshold boundaries, XML persistence and validation, configuration and rejection of requests without a resource |
| MoistureSensor | 1 | Publication frequency and humidity range |
| **Total** | **34** | |

### Setup

Install the .NET 10 SDK, Python 3.10 or later, and a local MQTT broker such as Mosquitto. Install the Python dependencies for XSD and MQTT checks in the terminal you will use for tests.

```bash
dotnet build SOLID.slnx
python3 -m venv .venv
source .venv/bin/activate
python -m pip install -r Test/RegressionV2/requirements-optional.txt
```

Keep the virtual environment local. If you open a new test terminal, run `source .venv/bin/activate` again.

### 1. Check the sample database and XSD

No running services are required.

```bash
python Test/RegressionV2/regression.py --offline --json resultados-offline.json
```

The runner opens [Data/database.db](Data/database.db) read-only and runs [schema.sql](Data/schema.sql) and [seed.sql](Data/seed.sql) in memory. The required sample contains `app1/channel1/dr1` and `app1/channel1/subs/sub1`. The sample has no sensor history, so `DB07` is expected to skip. The live sensor check runs in step 4.

Three additional tests exercise the HTTP callback receiver independently of the 34 project cases.

```bash
python Test/RegressionV2/test_callback.py -v
```

### 2. Test the middleware, HTTP callbacks and MQTT

**Use a separate database for integration tests.** The API tests create and delete resources. The sensor also writes measurements. Stop any previous middleware instance before starting another one.

In a separate terminal, run the middleware against the ignored development database. Leave it running through step 4.

```bash
ConnectionStrings__DefaultConnection="Data Source=$PWD/Data/dev.db" \
  dotnet run --project middleware/middleware.csproj --no-launch-profile -- --urls http://localhost:8765
```

Open [Swagger UI](http://localhost:8765/swagger/index.html) to inspect the API. If no broker is listening on port 1883, start one in another terminal and leave it running.

```bash
mosquitto -v
```

In the test terminal, run the middleware profile.

```bash
python Test/RegressionV2/regression.py --api \
  --mqtt mqtt://localhost:1883 --json resultados-api.json
```

The runner starts its own temporary HTTP callback receiver. The MQTT test subscribes to the channel topic and checks both creation and deletion payloads. This command discovers 26 cases and skips the five simulation cases covered below. `DOC01` checks routes and the `solid-discovery` header. Inspect the response models separately in Swagger UI.

### 3. Test WaterValve with a custom threshold

Keep MoistureSensor stopped during this step so random measurements cannot change the valve state. In another terminal, start a dedicated WaterValve instance with a threshold of 55%. The default is 40%.

```bash
Valve__Threshold=55 dotnet run --project Simulation/WaterValve/WaterValve.csproj \
  --no-launch-profile -- --urls http://localhost:5238
```

In the test terminal, confirm that `/status` reports a threshold of 55 before running the four valve tests.

```bash
curl -fsS http://localhost:5238/status
python Test/RegressionV2/regression.py --valve http://localhost:5238 \
  --xml Simulation/WaterValve/bin/Debug/net10.0/notifications.xml \
  --expected-threshold 55 --pattern VAL --json resultados-valve.json
```

The test publishes controlled readings through SOLID. At 54% the valve should open. At 55% it should close. The XML check reads the entire history, so use a separate test instance if you need to preserve an existing history. For a Release build, adjust the XML path accordingly.

### 4. Test live sensor measurements

Keep the middleware and valve running. Start the sensor in a separate terminal.

```bash
dotnet run --project Simulation/MoistureSensor/MoistureSensor.csproj
```

Once the sensor starts publishing, run the following command in the test terminal.

```bash
python Test/RegressionV2/regression.py --sensor --pattern SENSOR01 --json resultados-sensor.json
```

The runner waits up to 10 seconds for at least four new readings, checks that values are between 0 and 100 inclusive, and accepts intervals of 0.5–2 seconds between recorded timestamps. Stop the sensor with Ctrl+C before repeating the valve tests.

## Recorded results

The following results combine separate local runs on Fedora with .NET 10. They are a recorded baseline, not a live CI status.

| Profile | Passed | Failed | Errors | Skipped within profile |
| --- | ---: | ---: | ---: | ---: |
| Offline | 7 | 0 | 0 | 1 |
| Middleware and MQTT | 21 | 0 | 0 | 0 |
| WaterValve | 4 | 0 | 0 | 0 |
| MoistureSensor | 1 | 0 | 0 | 0 |
| **Unique cases** | **33** | **0** | **0** | **1** |

The five simulation skips reported by step 2 are counted under their own profiles once executed. The three callback receiver self-tests passed separately.

## Troubleshooting and focused checks

| Symptom | Check |
| --- | --- |
| Connection refused on port 8765 or 5238 | Confirm that the corresponding service is running and listening on the configured URL. Building the solution alone does not start it. |
| MQTT test fails | Check that a broker accepts local connections on port 1883 and that the active Python environment contains Paho MQTT 2.x. |
| DB02 or DB04 fails | Check the required resource paths and compare the sample with the SQL scripts. Use `Data/dev.db` for live tests. |
| VAL03 skips | Pass `--expected-threshold` with the value configured when starting WaterValve. |

To repeat a single check, select its ID with `--pattern`.

```bash
python Test/RegressionV2/regression.py --api --pattern DOC01
python Test/RegressionV2/regression.py --mqtt mqtt://localhost:1883 --pattern N03
python Test/RegressionV2/regression.py --help
```

Use `case_counts` in the generated JSON files to count unique outcomes. One failed case may contain several failing subtests. The runner exits with status 1 when a test fails or raises an error. For manual API checks, see the [cURL examples](Test/RegressionV2/curl-crud.sh).
