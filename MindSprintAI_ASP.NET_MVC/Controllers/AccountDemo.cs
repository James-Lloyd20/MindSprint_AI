using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MindSprintAI_ASP.NET_MVC.Data.Entities;
using MindSprintAI_ASP.NET_MVC.Services;

namespace MindSprintAI_ASP.NET_MVC.Controllers;

public partial class AccountController
{
    public const string DemoEmail = "demo@demo.local";

    public static bool CanUseDemo(bool isDevelopment, System.Net.IPAddress? remoteAddress) => CanShowDevLink(isDevelopment, remoteAddress);

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("account-post"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> DemoLogin([FromServices] TimeProvider clock, [FromServices] DemoSeedService seed, [FromServices] LoginService login)
    {
        if (!CanUseDemo(env.IsDevelopment(), HttpContext.Connection.RemoteIpAddress)) return NotFound();
        var user = await users.FindByEmailAsync(DemoEmail);
        if (user == null)
        {
            user = new ApplicationUser { UserName = DemoEmail, Email = DemoEmail, EmailConfirmed = true, DisplayName = "Tài khoản demo",
                CreatedAt = clock.GetUtcNow().UtcDateTime };
            var created = await users.CreateAsync(user);
            if (!created.Succeeded) throw new BusinessException("Chưa tạo được tài khoản demo. Hãy thử lại.");
        }
        await seed.SeedIfEmptyAsync(user.Id);
        var outcome = await login.CompleteAsync(user, remember: false);
        if (!outcome.Succeeded) throw new BusinessException(outcome.Error ?? "Chưa đăng nhập được tài khoản demo. Hãy thử lại.");
        return RedirectToAction("Index", "Home");
    }
}
