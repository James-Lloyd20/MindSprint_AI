using Microsoft.EntityFrameworkCore;
using MindSprintAI_ASP.NET_MVC.Data;

namespace MindSprintAI_ASP.NET_MVC.Services;

public static class RetentionCleanup
{
    public static readonly TimeSpan DeviceIdle = TimeSpan.FromDays(183);
    public static readonly TimeSpan UnfinishedSignUp = TimeSpan.FromDays(7);

    public static async Task<int> RunAsync(AppDbContext db, DateTime now, CancellationToken ct = default)
    {
        var deviceCutoff = now - DeviceIdle;
        var devices = await db.KnownDevices.Where(d => d.LastSeenAt < deviceCutoff).ExecuteDeleteAsync(ct);

        var signUpCutoff = now - UnfinishedSignUp;
        var signUps = await db.Users.Where(u => !u.IsGuest && !u.EmailConfirmed && u.PasswordHash == null && u.DeletedAt == null
                && u.CreatedAt < signUpCutoff
                && !db.UserLogins.Any(l => l.UserId == u.Id) && !db.UserPasskeys.Any(p => p.UserId == u.Id)
                && !db.ClassMembers.Any(m => m.UserId == u.Id) && !db.Participants.Any(p => p.UserId == u.Id)
                && !db.StudySets.Any(s => s.OwnerId == u.Id) && !db.Guests.Any(g => g.UserId == u.Id || g.MergedIntoUserId == u.Id)
                && !db.KnownDevices.Any(d => d.UserId == u.Id) && !db.Notifications.Any(n => n.UserId == u.Id)
                && !db.Reminders.Any(r => r.UserId == u.Id) && !db.UserApiKeys.Any(k => k.UserId == u.Id)
                && !db.AccountLocks.Any(l => l.UserId == u.Id) && !db.AdminRoleChanges.Any(r => r.TargetUserId == u.Id || r.AdminId == u.Id)
                && !db.Invitations.Any(i => i.RecipientId == u.Id || i.InviterId == u.Id))
            .ExecuteDeleteAsync(ct);
        return devices + signUps;
    }
}
