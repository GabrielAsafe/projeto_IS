using ApplicationSOLID.Services;
using DatabaseSOLID;
using Microsoft.AspNetCore.Mvc;

namespace SubscriptionSOLID.Controllers;

[ApiController]
[Route("api/solid/{appName}/{channelName}/subs")]
[Produces("application/json")]
public class SubscriptionsController : ControllerBase
{
    private readonly SOLIDDatabase _database;
    private readonly ISolidDiscoveryService _discovery;

    public SubscriptionsController(SOLIDDatabase database, ISolidDiscoveryService discovery)
    {
        _database = database;
        _discovery = discovery;
    }

    /// <summary>Gets a subscription.</summary>
    [HttpGet("{subName}", Name = "GetSubscriptionByName")]
    [ProducesResponseType(typeof(Subscription), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByName(
        [FromRoute] string appName,
        [FromRoute] string channelName,
        [FromRoute] string subName,
        [FromHeader(Name = "solid-discovery")] string? discovery = null)
    {
        var record = await _database.GetSubscriptionByNameAsync(
            appName, channelName, subName);

        if (record is null)
            return NotFound(new
            {
                error = $"Subscription '{subName}' under channel '{channelName}' in app '{appName}' not found."
            });

        if (discovery is not null)
        {
            return Ok(new List<string>());
        }

        return Ok(record);
    }

    // <summary>Creates a new subscription resource.</summary>
    // [HttpPost]
    // [ProducesResponseType(typeof(Subscription), StatusCodes.Status201Created)]
    // [ProducesResponseType(StatusCodes.Status400BadRequest)]
    // [ProducesResponseType(StatusCodes.Status404NotFound)]
    // public async Task<IActionResult> Create(
    //     [FromRoute] string appName,
    //     [FromRoute] string channelName,
    //     [FromBody] Subscription request)
    // {
    //     if (request.ResType != "subscription")
    //         return BadRequest(new { error = "Invalid res-type. Expected 'subscription'." });

    //     try
    //     {
    //         var created = await _database.CreateSubscriptionAsync(
    //             appName,
    //             channelName,
    //             request.ResourceName.Trim(),
    //             request.EVT,
    //             request.Endpoint,
    //             request.DtExpiration);
    //         if (created is null)
    //             return NotFound(new { error = $"Channel '{channelName}' under application '{appName}' not found." });

    //         return CreatedAtAction(
    //             nameof(GetByName),
    //             new { appName, channelName, subName = created.ResourceName },
    //             created);
    //     }
    //     catch (Exception)
    //     {
    //         return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to create subscription." });
    //     }
    // }

    // <summary>Deletes a data-record resource.</summary>
    [HttpDelete("{resourceName}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(
        [FromRoute] string appName,
        [FromRoute] string channelName,
        [FromRoute] string resourceName)
    {
        var deleted = await _database.DeleteSubscriptionAsync(appName, channelName, resourceName);
        if (!deleted)
            return NotFound(new { error = $"Subscription '{resourceName}' under channel '{channelName}' not found." });

        return NoContent();
    }
}