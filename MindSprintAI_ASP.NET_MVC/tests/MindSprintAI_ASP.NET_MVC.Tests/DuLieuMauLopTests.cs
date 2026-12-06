using System.Security.Claims;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.DependencyInjection;
using MindSprintAI_ASP.NET_MVC.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MindSprintAI_ASP.NET_MVC.Data.Entities;
using MindSprintAI_ASP.NET_MVC.Services;

namespace MindSprintAI_ASP.NET_MVC.Tests;

[Collection("db")]
public class DuLieuMauLopTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("demo-seed-").FullName;
    public void Dispose() { try { Directory.Delete(root, true); } catch (IOException) { } }

    private sealed class Env(string root) : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = root;
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "test";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = root;
        public string EnvironmentName { get; set; } = "Development";
    }

    private sealed class NoEmail : IEmailSender { public Task SendAsync(string to, string subject, string htmlBody) => Task.CompletedTask; }
    private sealed class NoTempData : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }

    private sealed class GateScopeFactory(IServiceScopeFactory inner) : IServiceScopeFactory
    {
        public readonly ManualResetEventSlim Gate = new(false);
        public IServiceScope CreateScope() { Gate.Wait(TimeSpan.FromMinutes(1)); return inner.CreateScope(); }
    }

    private static UserManager<ApplicationUser> Users(Data.AppDbContext db) => new(new UserStore<ApplicationUser>(db), Options.Create(new IdentityOptions()),
        new PasswordHasher<ApplicationUser>(), [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);

    private static async Task<DemoJobRunner.Status> ClickAsync(DemoJobRunner jobs, GateScopeFactory gate, string userId, Func<AdminController, IActionResult> action)
    {
        var http = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId)], "test")) };
        var controller = new AdminController(null!, null!, null!, null!, null!)
            { ControllerContext = new() { HttpContext = http }, TempData = new TempDataDictionary(http, new NoTempData()) };
        gate.Gate.Reset();
        Assert.IsType<RedirectToActionResult>(action(controller));
        http.Uninitialize();
        gate.Gate.Set();
        var deadline = DateTime.UtcNow.AddMinutes(5);
        while (jobs.Current is { Running: true } && DateTime.UtcNow < deadline) await Task.Delay(500);
        var status = jobs.Current!;
        Assert.False(status.Running, "Việc nền chưa xong sau 5 phút");
        Assert.False(status.Failed, status.Message);
        return status;
    }

    [Fact]
    public async Task DangTaoDuLieuMauThiTheoDoiNenBoQuaLuotCuaTaiKhoanMau()
    {
        using var h = new Harness(); var s = await h.ScenarioAsync();
        var real = await h.Attempts.StartAsync(s.Assignment.Id, s.Student, true);
        var demoId = await h.UserAsync("Học viên mẫu");
        var demoUser = (await h.Db.Users.FindAsync(demoId))!;
        demoUser.Email = $"thu-{Guid.NewGuid():N}@{ClassDemoSeedService.Domain}";
        await h.Db.SaveChangesAsync();
        try
        {
            await h.Classrooms.JoinByCodeAsync(s.ClassCode, demoId);
            var demo = await h.Attempts.StartAsync(s.Assignment.Id, demoId, true);
            long[] mine = [real.Id, demo.Id];
            foreach (var a in await h.Db.Attempts.Where(x => mine.Contains(x.Id)).ToListAsync())
            { a.MonitorScreen = true; a.DeviceConsentAt = a.StartedAt; a.DeadlineAt = h.Clock.UtcNow.AddMinutes(-1); }
            await h.Db.SaveChangesAsync();

            Assert.Equal(mine.Order(), (await ScreenMonitorWorker.DueAsync(h.Db, h.Clock.UtcNow, skipDemo: false)).Where(mine.Contains).Order());
            Assert.Equal([real.Id], (await ScreenMonitorWorker.DueAsync(h.Db, h.Clock.UtcNow, skipDemo: true)).Where(mine.Contains));
        }
        finally
        {
            h.Db.ChangeTracker.Clear();
            (await h.Db.Users.FindAsync(demoId))!.Email = $"{Guid.NewGuid():N}@test.vn";
            await h.Db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task TaoDuLieuMau_DuCacTruongHop_RoiXoaSach()
    {
        using var h = new Harness();
        var lecturer = await h.UserAsync("Giảng viên thử");
        using var users = Users(h.Db);
        var env = new Env(root);
        var links = new EmailLinks(new ConfigurationBuilder().Build(), new HttpContextAccessor());
        var store = new PaperFileStore(env, new ConfigurationBuilder().Build(), NullLogger<PaperFileStore>.Instance);
        var demo = new ClassDemoSeedService(h.Db, users, [new ChoiceGrader()], store, new NoEmail(), links, env, h.Clock);
        var services = new ServiceCollection();
        services.AddScoped(_ => new Harness());
        services.AddScoped(sp => Users(sp.GetRequiredService<Harness>().Db));
        services.AddScoped(sp => new ClassDemoSeedService(sp.GetRequiredService<Harness>().Db, sp.GetRequiredService<UserManager<ApplicationUser>>(),
            [new ChoiceGrader()], store, new NoEmail(), links, env, h.Clock));
        services.AddScoped(sp => { var hh = sp.GetRequiredService<Harness>(); var um = sp.GetRequiredService<UserManager<ApplicationUser>>();
            return new AccountDeletionService(hh.Db, um, new NoEmail(), SecurityRound1Fixtures.Emails(hh, um, new NoEmail(), links), h.Clock); });
        services.AddScoped(sp => sp.GetRequiredService<Harness>().Classrooms);
        services.AddScoped(sp => sp.GetRequiredService<Harness>().Assignments);
        services.AddScoped(sp => sp.GetRequiredService<Harness>().Library);
        await using var provider = services.BuildServiceProvider();
        var gate = new GateScopeFactory(provider.GetRequiredService<IServiceScopeFactory>());
        var jobs = new DemoJobRunner(gate, NullLogger<DemoJobRunner>.Instance);

        var seeded = await ClickAsync(jobs, gate, lecturer, c => c.SeedClassDemo(jobs));
        Assert.Contains("36 học viên mẫu, 2 giảng viên mẫu, 4 lớp", seeded.Message);
        Assert.NotNull(seeded.Password);
        Assert.True(File.Exists(Path.Combine(root, "App_Data", ClassDemoSeedService.AccountsFile)));
        h.Db.ChangeTracker.Clear();

        var rooms = await h.Db.Classrooms.Where(c => c.Name.EndsWith(ClassDemoSeedService.ClassSuffix) && c.Members.Any(m => m.UserId == lecturer)).ToListAsync();
        Assert.Equal(3, rooms.Count);
        var members = await h.Db.ClassMembers.Where(m => rooms.Select(x => x.Id).Contains(m.ClassroomId) && m.Role == ClassRole.Student).ToListAsync();
        Assert.Equal(2, members.Count(m => m.Status == ClassMemberStatus.PendingApproval));
        Assert.Equal(1, members.Count(m => m.Status == ClassMemberStatus.Left));
        Assert.Single(rooms, c => !c.LeaderboardEnabled);

        var list = await h.Db.Assignments.Where(a => rooms.Select(x => x.Id).Contains(a.ClassroomId!.Value)).ToListAsync();
        Assert.Contains(list, a => a.Mode == AssignmentMode.Test && a.ScoresPublishedAt != null);
        Assert.Contains(list, a => a.Mode == AssignmentMode.Test && a.TestStartedAt != null && a.ScoresPublishedAt == null);
        Assert.Contains(list, a => a.Mode == AssignmentMode.Test && a.TestStartedAt == null);
        Assert.Contains(list, a => a.Form == AssignmentForm.FlashcardOnly);
        Assert.Contains(list, a => a.Form == AssignmentForm.Combined);
        var paper = Assert.Single(list, a => a.Form == AssignmentForm.Document);
        Assert.True(await h.Db.RetakeRequests.AnyAsync(x => list.Select(a => a.Id).Contains(x.Participant.AssignmentId) && x.Status == RetakeRequestStatus.Used));
        Assert.True(await h.Db.Participants.AnyAsync(p => list.Select(a => a.Id).Contains(p.AssignmentId) && p.ExtraMinutes > 0));
        Assert.True(await h.Db.ScreenLeaves.AnyAsync(x => list.Select(a => a.Id).Contains(x.Attempt.Participant.AssignmentId)));
        var papers = await h.Db.PaperSubmissions.Where(s => s.Attempt.Participant.AssignmentId == paper.Id).ToListAsync();
        Assert.Contains(papers, s => s.Score != null);
        Assert.Contains(papers, s => s.Score == null);
        var gv01 = (await users.FindByEmailAsync("gv01@" + ClassDemoSeedService.Domain))!.Id;
        var gv02 = (await users.FindByEmailAsync("gv02@" + ClassDemoSeedService.Domain))!.Id;
        Assert.True(await h.Db.ClassMembers.AnyAsync(m => m.UserId == gv01 && m.Role == ClassRole.AssistantLecturer && m.Status == ClassMemberStatus.Active));
        Assert.Contains(papers, s => s.GradedById == gv01);
        var c4 = await h.Db.ClassMembers.Where(m => m.UserId == gv02 && m.Role == ClassRole.MainLecturer).Select(m => m.ClassroomId).SingleAsync();
        Assert.True(await h.Db.ClassMembers.CountAsync(m => m.ClassroomId == c4 && m.Role == ClassRole.Student) == 8);
        Assert.True(await h.Db.Invitations.AnyAsync(i => i.ClassroomId == c4 && i.Kind == InvitationKind.Transfer && i.Status == InvitationStatus.Pending));
        var demoIds = await h.Db.Users.Where(u => u.Email!.EndsWith("@" + ClassDemoSeedService.Domain)).Select(u => u.Id).ToListAsync();
        var chats = await h.Db.AiConversations.Include(c => c.Messages).ThenInclude(m => m.Citations).Where(c => demoIds.Contains(c.UserId)).ToListAsync();
        Assert.True(chats.Count >= 15, chats.Count + " hội thoại");
        Assert.Contains(chats, c => c.QuestionId != null);
        var sources = await h.Db.SourceTexts.Where(s => chats.Select(c => c.StudySetId).Contains(s.StudySetId)).ToDictionaryAsync(s => s.StudySetId, s => s.Content);
        Assert.All(chats.SelectMany(c => c.Messages.Where(m => m.Role == "assistant").SelectMany(m => m.Citations).Select(x => (c.StudySetId, x))),
            p => Assert.Equal(p.x.ExcerptText, sources[p.StudySetId][p.x.StartOffset..p.x.EndOffset]));
        Assert.True(await h.Db.Notebooks.CountAsync(n => demoIds.Contains(n.UserId) && n.Sources.Any() && n.Notes.Any()) >= 8);
        var notices = await h.Db.Notifications.Where(n => demoIds.Contains(n.UserId)).ToListAsync();
        Assert.Contains(notices, n => n.Type == NotificationType.Reminder && n.ReadAt != null);
        Assert.Contains(notices, n => n.Type == NotificationType.Reminder && n.ReadAt == null);
        Assert.Contains(notices, n => n.Type == NotificationType.Retake);
        Assert.Contains(notices, n => n.Type == NotificationType.ExtraMinutes);
        Assert.True(await h.Db.Attempts.Where(x => list.Select(a => a.Id).Contains(x.Participant.AssignmentId)).AllAsync(x => x.StartedAt <= h.Clock.UtcNow));

        var ranking = await new RankingService(h.Db, h.Classrooms).ForClassAsync(rooms.Single(c => c.Name.StartsWith("Lập trình Web")).Id, lecturer);
        Assert.True(ranking.Rows.Count >= 25);
        var first = await users.FindByEmailAsync("hv01@" + ClassDemoSeedService.Domain);
        Assert.True(await users.CheckPasswordAsync(first!, seeded.Password!));

        await Assert.ThrowsAsync<BusinessException>(() => demo.SeedAsync(lecturer));

        (await h.Db.Users.SingleAsync(u => u.Id == lecturer)).IsSystemAdmin = true;
        await h.Db.SaveChangesAsync();
        var removed = await ClickAsync(jobs, gate, lecturer, c => c.RemoveClassDemo(jobs));
        Assert.Contains("38 tài khoản mẫu", removed.Message);
        Assert.False(await h.Db.Classrooms.AnyAsync(c => c.Id == c4 && c.DeletedAt == null));
        h.Db.ChangeTracker.Clear();
        Assert.False(await demo.ExistsAsync(lecturer));
        Assert.False(await h.Db.Users.AnyAsync(u => u.Email != null && u.Email.EndsWith("@" + ClassDemoSeedService.Domain)));
        Assert.False(File.Exists(Path.Combine(root, "App_Data", ClassDemoSeedService.AccountsFile)));
    }
}
