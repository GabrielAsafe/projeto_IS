using ApplicationSOLID.Services;
using DatabaseSOLID;
using Microsoft.AspNetCore.Mvc;

namespace ChannelSOLID.Controllers;

[ApiController]
[Route("api/solid/{appName}")]
[Produces("application/json")]
public class ChannelController : ControllerBase
{
    private readonly SOLIDDatabase _database;
    private readonly ISolidDiscoveryService _discovery;

    public ChannelController(SOLIDDatabase database, ISolidDiscoveryService discovery)
    {
        _database = database;
        _discovery = discovery;
    }

    /// <summary>
    /// Gets a channel or discovers its descendants.
    /// </summary>
    /// <param name="appName">Application name.</param>
    /// <param name="name">Channel name.</param>
    /// <param name="discoveryType">
    /// application, channel, data-record or subscription.
    /// </param>
    [HttpGet("{name}")]
    [ProducesResponseType(typeof(Channel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    //O [FromHeader] permite ao ASP.NET identificar explicitamente o parâmetro recebido no cabeçalho HTTP
    public async Task<IActionResult> GetByName(
        [FromRoute] string appName,
        [FromRoute] string name,
        [FromHeader(Name = "solid-discovery")]
        string? discoveryType = null)
    {
        var channel = await _database
            .GetChannelByNameAsync(appName, name);

        if (channel is null)
            return NotFound(new
            {
                error = $"Channel '{name}' under application '{appName}' not found."
            });

        if (discoveryType is not null)
        {
            if (discoveryType.Trim() is "application" or "channel")
            {
                return Ok(new List<string>());
            }

            var discovery = await _discovery.GetDiscoveryAsync(
                discoveryType.Trim(), appName, name);

            return Ok(discovery);
        }

        return Ok(channel);
    }

    /// <summary>Creates a new Channel resource. Auto-generates resource-name if empty or already taken.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(Channel), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Create([FromRoute] string appName, [FromBody] Channel request)
    {
        if (request.ResType != "channel")
            return BadRequest(new { error = "Invalid res-type. Expected 'channel'." });

        try
        {
            var created = await _database.CreateChannelAsync(appName, request.ResourceName?.Trim(), request.ResourceDesc);
            if (created is null)
                return NotFound(new { error = $"Parent application '{appName}' not found." });

            return Created(
                $"/api/solid/{Uri.EscapeDataString(appName)}/{Uri.EscapeDataString(created.ResourceName)}",
                created);
        }
        catch (Exception)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to create channel." });
        }
    }

    /// <summary>Update a Channel resource.</summary>
    [HttpPut("{resourceName}")]
    [ProducesResponseType(typeof(Channel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update([FromRoute] string appName, [FromRoute] string resourceName, [FromBody] Channel request)
    {
        if (request.ResType != "channel")
            return BadRequest(new { error = "Invalid res-type. Expected 'channel'." });

        if (!string.IsNullOrWhiteSpace(request.ResourceName) && request.ResourceName != resourceName)
            return BadRequest(new { error = "Changing resource-name via PUT is not allowed." });

        var updated = await _database.UpdateChannelAsync(appName, resourceName, request.ResourceDesc);
        if (updated is null)
            return NotFound(new { error = $"Channel '{resourceName}' under application '{appName}' not found." });

        return Ok(updated);
    }

    /// <summary>Deletes a Channel resource.</summary>
    [HttpDelete("{resourceName}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete([FromRoute] string appName, [FromRoute] string resourceName)
    {
        var deleted = await _database.DeleteChannelAsync(appName, resourceName);
        if (!deleted)
            return NotFound(new { error = $"Channel '{resourceName}' under application '{appName}' not found." });

        return NoContent();
    }
}