using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using MindSprintAI_ASP.NET_MVC.Controllers.Api;
using MindSprintAI_ASP.NET_MVC.Data.Entities;
using MindSprintAI_ASP.NET_MVC.Services;

namespace MindSprintAI_ASP.NET_MVC.Tests;

// REST API v1 (người dùng chốt mức A, 03/12/2026): lỗi theo ProblemDetails, phân trang/tìm kiếm, và gọi đúng service.
public class RestApiPureTests
{
    private sealed class Probe : ApiBase
    {
        public static PageResult<int> Page(int count, int page, int size) => Paged(Enumerable.Range(1, count), page, size);
        public static bool Match(string text, string q) => Matches(text, q);
    }

    [Theory]
    [InlineData(45, 2, 20, 20, 21, 3)]
    [InlineData(45, 9, 20, 5, 41, 3)]      // trang quá lớn → trang cuối
    [InlineData(5, 1, 500, 5, 1, 1)]       // pageSize bị kẹp ở 100
    [InlineData(0, 1, 20, 0, 0, 1)]
    public void PhanTrang_KepTrangVaKichThuoc(int count, int page, int size, int items, int first, int pages)
    {
        var r = Probe.Page(count, page, size);
        Assert.Equal(items, r.Items.Count);
        if (items > 0) Assert.Equal(first, r.Items[0]);
        Assert.Equal((count, pages), (r.Total, r.TotalPages));
        Assert.True(r.PageSize <= ApiBase.MaxPageSize);
    }

    [Theory]
    [InlineData("Bùi Thanh Hương", "huong", true)]
    [InlineData("Đặng Quốc Huy", "dang quoc", true)]
    [InlineData("SQL căn bản", "", true)]
    [InlineData("SQL căn bản", "java", false)]
    public void TimKiem_KhongPhanBietDauVaHoaThuong(string text, string q, bool expected) => Assert.Equal(expected, Probe.Match(text, q));

    private static ExceptionContext Context(Exception ex, bool api)
    {
        var http = new DefaultHttpContext();
        var action = new ActionDescriptor { EndpointMetadata = api ? [new ApiControllerAttribute()] : [] };
        return new ExceptionContext(new ActionContext(http, new RouteData(), action), []) { Exception = ex };
    }

    [Theory]
    [InlineData("Tên bộ học không được để trống.", false, 400)]
    [InlineData("Không tìm thấy bộ học.", false, 404)]
    [InlineData("x", true, 403)]
    public void LoiApi_TraProblemDetailsDungMa(string message, bool forbidden, int status)
    {
        var ctx = Context(forbidden ? new ForbiddenException() : new BusinessException(message), api: true);
        new BusinessExceptionFilter(new TempDataDictionaryFactory(new SessionStateTempDataProvider(null!))).OnException(ctx);
        var result = Assert.IsType<ObjectResult>(ctx.Result);
        Assert.Equal(status, result.StatusCode);
        var problem = Assert.IsType<ProblemDetails>(result.Value);
        Assert.Equal(status, problem.Status);
        Assert.Contains("application/problem+json", result.ContentTypes);
        if (!forbidden) Assert.Equal(message, problem.Detail);
        Assert.True(ctx.ExceptionHandled);
    }

    [Fact]
    public void LoiTrangWeb_KhongDoiThanhProblemDetails()
    {
        var ctx = Context(new BusinessException("Lỗi form"), api: false);
        ctx.HttpContext.Request.Headers.Accept = "application/json";
        new BusinessExceptionFilter(new TempDataDictionaryFactory(new SessionStateTempDataProvider(null!))).OnException(ctx);
        Assert.IsType<BadRequestObjectResult>(ctx.Result); // trang web vẫn nhận {error} như cũ
    }
}

[Collection("db")]
public class RestApiDbTests
{
    private static T As<T>(T controller, string userId) where T : ControllerBase
    {
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext
            { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId)], "test")) } };
        return controller;
    }

    [Fact]
    public async Task BoHoc_TaoTimLocVaChanNguoiKhac()
    {
        using var h = new Harness();
        var me = await h.UserAsync("Minh"); var other = await h.UserAsync("Lan");
        var api = As(new StudySetsApiController(h.Library, new TrashService(h.Db, h.Classrooms, h.Clock)), me);
        var created = Assert.IsType<CreatedAtActionResult>((await api.Create(new("SQL căn bản", "CSDL"))).Result);
        Assert.Equal(201, created.StatusCode ?? 201);
        await api.Create(new("Từ vựng IT", "Tiếng Anh"));
        Assert.Equal(["SQL căn bản"], (await api.List("sql", null)).Items.Select(s => s.Title));
        Assert.Equal(["Từ vựng IT"], (await api.List(null, "tiếng anh")).Items.Select(s => s.Title));
        var id = ((StudySetDto)created.Value!).Id;
        await Assert.ThrowsAsync<ForbiddenException>(() => As(new StudySetsApiController(h.Library, new TrashService(h.Db, h.Classrooms, h.Clock)), other).Get(id));
    }

    [Fact]
    public async Task CongViec_TaoChuyenCotVaLocTheoCot()
    {
        using var h = new Harness();
        var me = await h.UserAsync("Minh");
        var api = As(new TasksApiController(new KanbanService(h.Db)), me);
        var created = Assert.IsType<CreatedResult>((await api.Create(new("Ôn REST", null, null, KanbanPriority.High))).Result);
        var task = (TaskDto)created.Value!;
        Assert.Equal(("Todo", "High"), (task.Status, task.Priority));
        Assert.Equal("Doing", (await api.Move(task.Id, new(KanbanStatus.Doing, 0))).Status);
        Assert.Single((await api.List(null, KanbanStatus.Doing)).Items);
        Assert.Empty((await api.List(null, KanbanStatus.Todo)).Items);
    }
}
