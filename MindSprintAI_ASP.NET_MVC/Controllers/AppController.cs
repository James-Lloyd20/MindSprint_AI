using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MindSprintAI_ASP.NET_MVC.Controllers;

[Authorize]
public abstract class AppController : Controller
{
    protected string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    protected void Success(string message) => TempData["Success"] = message;

    protected Task RecordRejectionAsync(Exception exception) =>
        HttpContext.RequestServices?.GetService<Services.AuditLog>()?.RejectedAsync(exception) ?? Task.CompletedTask;

    protected async Task<IActionResult> KeepFormOnErrorAsync(Func<Task<IActionResult>> action, Func<Task<IActionResult>> showAgain)
    {
        try { return await action(); }
        catch (Services.BusinessException ex)
        {
            await RecordRejectionAsync(ex);
            HttpContext.RequestServices?.GetService<Data.AppDbContext>()?.ChangeTracker.Clear();
            TempData["Error"] = ex.Message;
            ModelState.AddModelError(string.Empty, ex.Message);
            return await showAgain();
        }
    }
}
