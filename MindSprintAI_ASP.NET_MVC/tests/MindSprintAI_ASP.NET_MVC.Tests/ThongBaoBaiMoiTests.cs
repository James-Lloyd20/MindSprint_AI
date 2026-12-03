using Microsoft.EntityFrameworkCore;
using MindSprintAI_ASP.NET_MVC.Data.Entities;
using MindSprintAI_ASP.NET_MVC.Services;

namespace MindSprintAI_ASP.NET_MVC.Tests;

// Người dùng chốt 03/12/2026: báo chuông "bài mới" — bài ôn tập lúc GV giao, bài kiểm tra lúc GV bấm Bắt đầu; chỉ học viên được giao.
[Collection("db")]
public class ThongBaoBaiMoiTests
{
    private static Task<List<Notification>> NewAsync(Harness h, string userId) =>
        h.Db.Notifications.AsNoTracking().Where(n => n.UserId == userId && n.Type == NotificationType.NewAssignment).ToListAsync();

    [Fact]
    public async Task GiaoBaiOnTap_HocVienNhanThongBaoCoHanVaLinkBai_GiangVienKhongNhan()
    {
        using var h = new Harness();
        var s = await h.ScenarioAsync();
        var mine = Assert.Single(await NewAsync(h, s.Student));
        var payload = NotificationService.Payload(mine);
        Assert.Equal($"/Learn/Assignment/{s.Assignment.Id}", payload.Url);
        Assert.Equal(s.Assignment.Id, payload.AssignmentId);
        Assert.StartsWith("Bài mới: Quiz 1", payload.Text);
        Assert.Contains("hạn", payload.Text);
        Assert.Null(mine.ReadAt);
        Assert.Empty(await NewAsync(h, s.Lecturer));
    }

    [Fact]
    public async Task BaiCoGioMoTrongTuongLai_ThongBaoGhiGioMo()
    {
        using var h = new Harness();
        var s = await h.ScenarioAsync();
        var later = await h.Assignments.CreatePracticeAsync(s.Room.Id, s.Quiz.Id,
            new PracticeSettings(h.Clock.UtcNow.AddDays(1), h.Clock.UtcNow.AddDays(3), 3), s.Lecturer);
        var text = (await NewAsync(h, s.Student)).Select(NotificationService.Payload).Single(p => p.AssignmentId == later.Id).Text;
        Assert.Contains($"mở lúc {VnTime.Format(later.OpensAt)}", text);
    }

    [Fact]
    public async Task BaiKiemTra_ChiBaoKhiGiangVienBamBatDau()
    {
        using var h = new Harness();
        var s = await h.ScenarioAsync();
        var test = await h.Assignments.CreateTestAsync(s.Room.Id, s.Quiz.Id, new(null, 45), s.Lecturer);
        Assert.DoesNotContain(await NewAsync(h, s.Student), n => NotificationService.Payload(n).AssignmentId == test.Id);

        await h.Assignments.StartTestAsync(test.Id, s.Lecturer);
        var started = (await NewAsync(h, s.Student)).Select(NotificationService.Payload).Single(p => p.AssignmentId == test.Id);
        Assert.StartsWith("Bài kiểm tra đã bắt đầu: Quiz 1", started.Text);
        Assert.Contains("45 phút", started.Text);
    }

    [Fact]
    public async Task HocVienDaRoiLop_KhongNhanThongBaoBaiMoi()
    {
        using var h = new Harness();
        var s = await h.ScenarioAsync();
        var member = await h.Db.ClassMembers.SingleAsync(m => m.ClassroomId == s.Room.Id && m.UserId == s.Student);
        member.Status = ClassMemberStatus.Removed;
        await h.Db.SaveChangesAsync();
        var next = await h.Assignments.CreatePracticeAsync(s.Room.Id, s.Quiz.Id, new PracticeSettings(null, h.Clock.UtcNow.AddDays(2), 3), s.Lecturer);
        Assert.DoesNotContain(await NewAsync(h, s.Student), n => NotificationService.Payload(n).AssignmentId == next.Id);
    }
}
