using MindSprintAI_ASP.NET_MVC.Services;

namespace MindSprintAI_ASP.NET_MVC.Tests;

// Trang Quản trị: chọn số người mỗi trang (10/20/50) tách khỏi ô tìm; giá trị khác quay về 20.
[Collection("db")]
public class PhanTrangQuanTriTests
{
    [Theory]
    [InlineData(10, 1, 10, 3, 1)]
    [InlineData(10, 3, 5, 3, 3)]
    [InlineData(50, 1, 25, 1, 1)]
    [InlineData(20, 9, 5, 2, 2)]   // trang quá lớn → trang cuối
    [InlineData(7, 1, 20, 2, 1)]   // số dòng không cho phép → 20
    public async Task ChonSoNguoiMoiTrang(int size, int page, int rows, int pages, int shownPage)
    {
        using var h = new Harness();
        var admin = await h.UserAsync("Quản trị");
        (await h.Db.Users.FindAsync(admin))!.IsSystemAdmin = true; await h.Db.SaveChangesAsync();
        var prefix = "PhanTrang" + Guid.NewGuid().ToString("N")[..8];
        for (var i = 1; i <= 25; i++) await h.UserAsync($"{prefix}-{i:00}");

        var r = await new AdminService(h.Db, h.Clock).UsersAsync(admin, prefix, page, size);

        Assert.Equal(25, r.Total);
        Assert.Equal(rows, r.Rows.Count);
        Assert.Equal((pages, shownPage), (r.TotalPages, r.Page));
        Assert.Equal(AdminService.CleanPageSize(size), r.PageSize);
        Assert.All(r.Rows, x => Assert.StartsWith(prefix, x.User.DisplayName));
    }
}
