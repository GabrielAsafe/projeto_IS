using Microsoft.AspNetCore.Mvc;
using ApplicationSOLID;
using DatabaseSOLID;


namespace ApplicationSOLID.Controllers;

[ApiController]
[Route("api/solid")]
public class ApplicationController : ControllerBase
{

    private SOLIDDatabase _database;

    public ApplicationController()
    {
        _database = new SOLIDDatabase();
    }

    [HttpGet("{name}")]
    public IActionResult GetByName([FromRoute] String name)
    {

        var application = _database.GetApplicationsByName(name);
        if (application is null)
        {
            return NotFound();
        }

        return Ok(application);
    }

    [HttpPost()]
    public async Task<IActionResult> Create([FromBody] Application application)
    {

        try
        {
            if (application.ResType != "application")
            {
                return BadRequest("Invalid res-type");
            }

            if (_database.GetApplicationsByName(application.ResourceName) != null || string.IsNullOrWhiteSpace(application.ResourceName))
            {
                application.ResourceName = "app-" + (_database.GetAllApplications().Count + 1);
            }

            string resourceName = await _database.CreateApplication(application);

            application.ResourceName = resourceName;
            return CreatedAtAction(nameof(GetByName), new { name = application.ResourceName }, application);


        }
        catch (System.Exception)
        {

            return BadRequest();
        }

    }

    [HttpPut("{resourceName}")]
    public IActionResult Update([FromRoute] String resourceName, [FromBody] Application application)
    {


        int result = _database.UpdateApplication(resourceName, application);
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
    public IActionResult Delete([FromRoute] String resourceName)
    {
        int result = _database.DeleteApplication(resourceName);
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