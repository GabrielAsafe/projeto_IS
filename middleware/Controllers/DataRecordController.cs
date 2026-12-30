using DatabaseSOLID;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using DataRecordSOLID;
using SubscriptionSOLID;
using ApplicationSOLID.Services;
using middleware.Services;

namespace DataRecordSOLID.Controllers;

[ApiController]
[Route("api/solid/{appName}/{channelName}")]
[Produces("application/json")]
public class DataRecordController : ControllerBase
{
    private readonly SOLIDDatabase _database;
    private readonly IDataRecordService _dataRecords;
    private readonly ISolidDiscoveryService _discovery;

    private readonly ILogger<DataRecordController> _logger;

    public DataRecordController(
        SOLIDDatabase database,
        IDataRecordService dataRecords,
        ISolidDiscoveryService discovery,
        ILogger<DataRecordController> logger)
    {
        _database = database;
        _dataRecords = dataRecords;
        _discovery = discovery;
        _logger = logger;
    }

    /// <summary>Gets a data record.</summary>
    [HttpGet("{recordName}", Name = "GetDataRecordByName")]
    [ProducesResponseType(typeof(DataRecord), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByName(
    [FromRoute] string appName,
    [FromRoute] string channelName,
    [FromRoute] string recordName,
    [FromHeader(Name = "solid-discovery")] string? discovery = null)
    {
        var record = await _database.GetDataRecordByNameAsync(
        appName, channelName, recordName);

        if (record is null)
            return NotFound(new
            {
                error = $"Data record '{recordName}' under channel '{channelName}' in app '{appName}' not found."
            });

        if (discovery is not null)
        {
            return Ok(new List<string>());
        }

        return Ok(record);
    }

    /// <summary>
    /// Creates a new data-record or subscription resource.
    /// Auto-generates resource-name if empty or already taken.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(DataRecord), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Create(
        [FromRoute] string appName,
        [FromRoute] string channelName,
        [FromBody] JsonElement request)
    {
        // ERR02 - Validar existência e tipo do res-type
        if (request.ValueKind != JsonValueKind.Object ||
            !request.TryGetProperty("res-type", out var resTypeProperty) ||
            resTypeProperty.ValueKind != JsonValueKind.String)
        {
            return BadRequest(new
            {
                error = "A string 'res-type' is required."
            });
        }

        var resType = resTypeProperty.GetString();

        // Validar os tipos permitidos dentro de um channel
        if (resType != "data-record" && resType != "subscription")
        {
            return BadRequest(new
            {
                error = "Invalid res-type. Expected 'data-record' or 'subscription'."
            });
        }

        // ERR04 - Validar dt-expiration para ambos os recursos
        if (request.TryGetProperty("dt-expiration", out var expiration))
        {
            if (expiration.ValueKind != JsonValueKind.String)
            {
                return BadRequest(new
                {
                    error = "dt-expiration must be a string."
                });
            }

            var expirationValue = expiration.GetString();

            if (!string.IsNullOrEmpty(expirationValue) &&
                (!expirationValue.Contains('T') ||
                !expiration.TryGetDateTimeOffset(out _)))
            {
                return BadRequest(new
                {
                    error = "dt-expiration must be a valid ISO 8601 date-time or empty."
                });
            }
        }

        try
        {
            // Criar DataRecord
            if (resType == "data-record")
            {
                var record = request.Deserialize<DataRecord>();

                if (record is null)
                    return BadRequest(new
                    {
                        error = "Invalid data-record body."
                    });

                var created = await _dataRecords.CreateDRAsync(
                    appName,
                    channelName,
                    record);

                if (created is null)
                    return NotFound(new
                    {
                        error = $"Channel '{channelName}' under application '{appName}' not found."
                    });

                return Created(
                    $"/api/solid/{Uri.EscapeDataString(appName)}/{Uri.EscapeDataString(channelName)}/{Uri.EscapeDataString(created.ResourceName)}",
                    created);
            }

            // Criar Subscription
            var subscription = request.Deserialize<Subscription>();

            if (subscription is null)
                return BadRequest(new
                {
                    error = "Invalid subscription body."
                });

            // Validar evento
            if (subscription.EVT != 1 && subscription.EVT != 2)
            {
                return BadRequest(new
                {
                    error = "evt only accepts values 1 and 2."
                });
            }

            // ERR03 - Validar endpoint HTTP, HTTPS ou MQTT
            if (!Uri.TryCreate(subscription.Endpoint,
                            UriKind.Absolute, out var uri)
                || string.IsNullOrWhiteSpace(uri.Host)
                || (uri.Scheme != "http"
                    && uri.Scheme != "https"
                    && uri.Scheme != "mqtt"))
            {
                return BadRequest(new
                {
                    error = "Invalid subscription endpoint."
                });
            }

            var createdSubscription =
                await _database.CreateSubscriptionAsync(
                    appName,
                    channelName,
                    subscription.ResourceName?.Trim() ?? "",
                    subscription.EVT,
                    subscription.Endpoint,
                    subscription.DtExpiration);

            if (createdSubscription is null)
                return NotFound(new
                {
                    error = $"Channel '{channelName}' under application '{appName}' not found."
                });

            return Created(
                $"/api/solid/{Uri.EscapeDataString(appName)}/{Uri.EscapeDataString(channelName)}/subs/{Uri.EscapeDataString(createdSubscription.ResourceName)}",
                createdSubscription);
        }
        catch (JsonException e)
        {
            _logger.LogWarning(
                e,
                "Invalid request body for resource type {ResourceType}.",
                resType);

            return BadRequest(new
            {
                error = $"Invalid {resType} body."
            });
        }
        catch (Exception e)
        {
            _logger.LogError(
                e,
                "Failed to create resource of type {ResourceType}.",
                resType);

            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new { error = "Failed to create resource." });
        }
    }


    /// <summary>Deletes a data-record or subscription resource.</summary>
    [HttpDelete("{resourceName}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteDataRecord(
        [FromRoute] string appName,
        [FromRoute] string channelName,
        [FromRoute] string resourceName)
    {
        var deleted = await _dataRecords.DeleteDRAsync(
            appName,
            channelName,
            resourceName);
        if (deleted is null)
            return NotFound(new { error = $"Data Record '{resourceName}' under channel '{channelName}' not found." });

        return NoContent();
    }
}