using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using MindSprintAI_ASP.NET_MVC.Data;
using MindSprintAI_ASP.NET_MVC.Data.Entities;

namespace MindSprintAI_ASP.NET_MVC.Services;

public record DeviceRow(long Id, string Label, DateTime FirstSeenAt, DateTime LastSeenAt,
    string? LastSignInIp, string? LastLocation, bool IsCurrent);
public record DevicePage(IReadOnlyList<DeviceRow> Devices);

public static class DeviceSession
{
    public const string Claim = "qem_device_session";
    public static long? Id(ClaimsPrincipal? principal)
    {
        var claims = principal?.FindAll(Claim).ToArray();
        return claims?.Length == 1 && long.TryParse(claims[0].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0 ? id : null;
    }

    public static void Preserve(ClaimsPrincipal? current, ClaimsPrincipal? fresh)
    {
        if (Id(current) is long id && fresh?.Identity is ClaimsIdentity identity
            && current!.FindFirstValue(ClaimTypes.NameIdentifier) == fresh.FindFirstValue(ClaimTypes.NameIdentifier))
        {
            foreach (var old in identity.FindAll(Claim).ToArray()) identity.RemoveClaim(old);
            identity.AddClaim(new(Claim, id.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public static IServiceCollection AddDeviceSessions(this IServiceCollection services)
    {
        services.AddScoped<DeviceSessionService>();
        services.Replace(ServiceDescriptor.Scoped<ISecurityStampValidator, DeviceSecurityStampValidator>());
        services.Configure<SecurityStampValidatorOptions>(o =>
        {
            o.ValidationInterval = TimeSpan.FromMinutes(1);
            o.OnRefreshingPrincipal = c =>
            {
                TwoFactorService.PreserveSignInTime(c.CurrentPrincipal, c.NewPrincipal);
                Preserve(c.CurrentPrincipal, c.NewPrincipal);
                return Task.CompletedTask;
            };
        });
        return services;
    }
}

public sealed class DeviceSessionService(AppDbContext db)
{
    public Task<bool> IsValidAsync(ClaimsPrincipal? principal)
    {
        var user = principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        var id = DeviceSession.Id(principal);
        return id == null || user == null ? Task.FromResult(false)
            : db.KnownDevices.AnyAsync(d => d.Id == id && d.UserId == user);
    }

    public async Task<DevicePage> ListAsync(string userId, ClaimsPrincipal principal)
    {
        if (principal.FindFirstValue(ClaimTypes.NameIdentifier) != userId) throw new ForbiddenException();
        var current = DeviceSession.Id(principal);
        return new(await db.KnownDevices.AsNoTracking().Where(d => d.UserId == userId)
            .OrderByDescending(d => d.LastSeenAt).ThenByDescending(d => d.Id)
            .Select(d => new DeviceRow(d.Id, d.Label, d.FirstSeenAt, d.LastSeenAt, d.LastSignInIp, d.LastLocation, d.Id == current)).ToListAsync());
    }

    public async Task DeleteAsync(string userId, ClaimsPrincipal principal, long? deviceId)
    {
        if (principal.FindFirstValue(ClaimTypes.NameIdentifier) != userId) throw new ForbiddenException();
        await using var tx = await db.Database.BeginTransactionAsync();
        await Tang7cLock.AcquireAsync(db, "device:" + userId);
        if (!await IsValidAsync(principal)) throw new ForbiddenException();
        var current = DeviceSession.Id(principal)!.Value;
        if (deviceId == current) throw new BusinessException("Không thể xóa thiết bị này. Hãy dùng Đăng xuất.");
        var targets = db.KnownDevices.Where(d => d.UserId == userId && d.Id != current);
        if (deviceId != null) targets = targets.Where(d => d.Id == deviceId);
        var deleted = await targets.ExecuteDeleteAsync();
        if (deviceId != null && deleted == 0) throw new ForbiddenException();
        db.Audit?.Add(deviceId == null ? AuditAction.OtherDevicesSignedOut : AuditAction.DeviceDeleted, "User", userId, userId);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }
}

public sealed class DeviceSecurityStampValidator(IOptions<SecurityStampValidatorOptions> options,
    SignInManager<ApplicationUser> signIn, ILoggerFactory logger, DeviceSessionService sessions)
    : SecurityStampValidator<ApplicationUser>(options, signIn, logger)
{
    protected override async Task<ApplicationUser?> VerifySecurityStamp(ClaimsPrincipal? principal)
    {
        if (!GuestAccess.IsGuest(principal) && DeviceSession.Id(principal) == null) return null;
        var user = await base.VerifySecurityStamp(principal);
        return user != null && (user.IsGuest || await sessions.IsValidAsync(principal)) ? user : null;
    }
}

public sealed class DeviceSessionHubFilter(DeviceSessionService sessions) : IHubFilter
{
    private async Task CheckAsync(HubCallerContext context)
    {
        if (GuestAccess.IsGuest(context.User)) return;
        if (await sessions.IsValidAsync(context.User)) return;
        context.Abort();
        throw new HubException("Bạn đã bị đăng xuất khỏi thiết bị này. Hãy đăng nhập lại.");
    }
    public async ValueTask<object?> InvokeMethodAsync(HubInvocationContext context, Func<HubInvocationContext, ValueTask<object?>> next)
    {
        await CheckAsync(context.Context);
        return await next(context);
    }
    public async Task OnConnectedAsync(HubLifetimeContext context, Func<HubLifetimeContext, Task> next)
    {
        await CheckAsync(context.Context);
        await next(context);
    }
}
