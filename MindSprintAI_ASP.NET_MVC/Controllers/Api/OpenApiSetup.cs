namespace MindSprintAI_ASP.NET_MVC.Controllers.Api;

// Tài liệu REST API v1 (OpenAPI): chỉ các đường dẫn /api; xem ở trang /api-docs.
public static class OpenApiSetup
{
    public static IServiceCollection AddMindSprintOpenApi(this IServiceCollection services) => services.AddOpenApi("v1", o =>
    {
        o.ShouldInclude = d => d.RelativePath?.StartsWith("api/", StringComparison.OrdinalIgnoreCase) == true;
        o.AddDocumentTransformer((doc, _, _) =>
        {
            doc.Info = new() { Title = "MindSprint AI REST API", Version = "v1",
                Description = "Xác thực bằng phiên đăng nhập của trang web; POST/PUT/PATCH/DELETE gửi header RequestVerificationToken. Lỗi theo ProblemDetails (RFC 7807)." };
            return Task.CompletedTask;
        });
    });
}
