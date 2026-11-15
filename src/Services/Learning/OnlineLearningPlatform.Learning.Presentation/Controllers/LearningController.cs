using Microsoft.AspNetCore.Mvc;

namespace OnlineLearningPlatform.Learning.Presentation.Controllers;

[ApiController]
[Route("api/v1/[controller]")]
public class LearningController : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok(new { message = "Learning service is working!" });
}