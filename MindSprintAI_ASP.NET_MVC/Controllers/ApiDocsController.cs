using Microsoft.AspNetCore.Mvc;

namespace MindSprintAI_ASP.NET_MVC.Controllers;

// Trang thử REST API v1 (Swagger UI): cần đăng nhập; trang tự gắn mã chống giả mạo nên bấm "Try it out" gọi được cả POST/PUT/DELETE.
public class ApiDocsController : AppController
{
    [HttpGet("api-docs")]
    public IActionResult Index() => View();
}
