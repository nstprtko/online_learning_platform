using Microsoft.AspNetCore.Mvc;

namespace OnlineLearningPlatform.Assessment.Presentation.Controllers;

[ApiController]
[Route("api/v1/[controller]")]
public class AssessmentsController : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok(new { message = "Assessment service is working!" });
}