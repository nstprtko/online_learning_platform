using Microsoft.AspNetCore.Mvc;

namespace OnlineLearningPlatform.ProgressAndCertification.Presentation.Controllers;

[ApiController]
[Route("api/v1/[controller]")]
public class ProgressAndCertificationController : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok(new { message = "Progress and Certification service is working!" });
}