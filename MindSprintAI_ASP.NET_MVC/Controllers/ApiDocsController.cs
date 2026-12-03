using Microsoft.AspNetCore.Mvc;

namespace MindSprintAI_ASP.NET_MVC.Controllers;

public class ApiDocsController : AppController
{
    [HttpGet("api-docs")]
    public IActionResult Index() => View();
}
