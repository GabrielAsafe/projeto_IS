using Microsoft.AspNetCore.Mvc;
using ChannelSOLID;
using DatabaseSOLID;


namespace ChannelSOLID.Controllers;

[ApiController]
[Route("api/solid/{appName}")]
public class ChannelController : ControllerBase
{

    private SOLIDDatabase _database;

    public ChannelController()
    {
        _database = new SOLIDDatabase();
    }

    [HttpGet("{name}")]
    public IActionResult GetByName([FromRoute] String appName, [FromRoute] String name)
    {

        var channel = _database.GetChannelByName(appName, name);
        if (channel is null)
        {
            return NotFound();
        }

        return Ok(channel);
    }

    [HttpPost()]
    public async Task<IActionResult> Create([FromRoute] String appName, [FromBody] Channel channel)
    {

        try
        {
            if (channel.ResType != "channel")
            {
                return BadRequest("Invalid res-type");
            }

            if (_database.GetChannelByName(appName, channel.ResourceName) != null || string.IsNullOrWhiteSpace(channel.ResourceName))
            {
                channel.ResourceName = "channel-" + (_database.GetAllChannels(appName).Count + 1);
            }

            string resourceName = await _database.CreateChannel(appName, channel);

            channel.ResourceName = resourceName;
            return CreatedAtAction(nameof(GetByName), new { name = channel.ResourceName }, channel);


        }
        catch (System.Exception)
        {

            return BadRequest();
        }

    }

    [HttpPut("{resourceName}")]
    public IActionResult Update([FromRoute] String appName, [FromRoute] String resourceName, [FromBody] Channel channel)
    {


        int result = _database.UpdateChannel(appName, resourceName, channel);
        if (result == 1)
        {
            return NoContent();
        }
        else
        {
            return BadRequest();
        }
    }

    [HttpDelete("{resourceName}")]
    public IActionResult Delete([FromRoute] String appName, [FromRoute] String resourceName)
    {
        int result = _database.DeleteChannel(appName, resourceName);
        if (result == 1)
        {
            return NoContent();
        }
        else
        {
            return BadRequest();
        }


    }

}