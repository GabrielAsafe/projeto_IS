using DatabaseSOLID;
using Microsoft.AspNetCore.Mvc;
using ApplicationSOLID.Services;

namespace ApplicationSOLID.Controllers;

[ApiController]
[Route("api/solid")]
[Produces("application/json")]
public class ApplicationController : ControllerBase
{
    private readonly SOLIDDatabase _database;
    private readonly ISolidDiscoveryService _discovery;

    public ApplicationController(SOLIDDatabase database, ISolidDiscoveryService discovery)
    {
        _database = database;
        _discovery = discovery;
    }


    /// <summary>
    /// Discovers resources recursively from the root.
    /// </summary>
    /// <param name="discoveryType">
    /// application, channel, data-record or subscription.
    /// </param>
    [HttpGet]
    [ProducesResponseType(typeof(List<string>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    //header é obrigatório porque o enunciado proíbe o GET genérico de todos os recursos
    public async Task<IActionResult> DiscoverRoot(
        [FromHeader(Name = "solid-discovery")]
        [System.ComponentModel.DataAnnotations.Required]
        string discoveryType)
    {
        if (string.IsNullOrWhiteSpace(discoveryType))
        {
            return BadRequest(new
            {
                error = "The 'solid-discovery' header is required."
            });
        }

        var discovery = await _discovery.GetDiscoveryAsync(
            discoveryType.Trim());

        return Ok(discovery);
    }
    
    /// <summary>
    /// Gets an application or discovers its descendants.
    /// </summary>
    /// <param name="name">Application name.</param>
    /// <param name="discoveryType">
    /// application, channel, data-record or subscription.
    /// </param>
    [HttpGet("{name}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByName(
        [FromRoute] string name,
        [FromHeader(Name = "solid-discovery")]
        string? discoveryType = null)
    {
        var application =
            await _database.GetApplicationByNameAsync(name);

        if (application is null)
            return NotFound(new
            {
                error = $"Application '{name}' not found."
            });

        if (discoveryType is not null)
        {
            if (discoveryType.Trim() == "application")
            {
                return Ok(new List<string>());
            }

            var discovery = await _discovery.GetDiscoveryAsync(
                discoveryType.Trim(), name);

            return Ok(discovery);
        }

        return Ok(application);
    }

    
    /// <summary>Creates a new application resource. Auto-generates resource-name if empty or already taken.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(Application), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] Application request)
    {
        if (request.ResType != "application")
            return BadRequest(new { error = "Invalid res-type. Expected 'application'." });

        try
        {
            var created = await _database.CreateApplicationAsync(request.ResourceName?.Trim(), request.ResourceDesc);
            return Created($"/api/solid/{Uri.EscapeDataString(created.ResourceName)}", created);
        }
        catch (Exception)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to create application." });
        }
    }

    /// <summary>Update a application resource.</summary>
    [HttpPut("{resourceName}")]
    [ProducesResponseType(typeof(Application), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update([FromRoute] string resourceName, [FromBody] Application request)
    {
        if (request.ResType != "application")
            return BadRequest(new { error = "Invalid res-type. Expected 'application'." });

        if (!string.IsNullOrWhiteSpace(request.ResourceName) && request.ResourceName != resourceName)
            return BadRequest(new { error = "Changing resource-name via PUT is not allowed." });

        var updated = await _database.UpdateApplicationAsync(resourceName, request.ResourceDesc);
        if (updated is null)
            return NotFound(new { error = $"Application '{resourceName}' not found." });

        return Ok(updated);
    }

    /// <summary>Deletes a application resource.</summary>
    [HttpDelete("{resourceName}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete([FromRoute] string resourceName)
    {
        var deleted = await _database.DeleteApplicationAsync(resourceName);
        if (!deleted)
            return NotFound(new { error = $"Application '{resourceName}' not found." });

        return NoContent();
    }
}