using System.Net;

namespace MindSprintAI_ASP.NET_MVC.Services;

public static class ErrorPage
{
    public static string Html(string requestId) =>
        "<!DOCTYPE html><html lang=\"vi\"><head><meta charset=\"utf-8\" />"
        + "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\" />"
        + $"<title>Có lỗi xảy ra - {WebUtility.HtmlEncode(Brand.Name)}</title>"
        + "<link rel=\"stylesheet\" href=\"/lib/bootstrap/dist/css/bootstrap.min.css\" /></head>"
        + "<body><main class=\"container py-4\" style=\"max-width:40rem\">"
        + $"<p><a href=\"/\" class=\"fw-bold text-decoration-none\">{WebUtility.HtmlEncode(Brand.Name)}</a></p>"
        + "<h1 class=\"h3 text-danger\">Có lỗi xảy ra.</h1>"
        + "<p class=\"text-danger\">Chưa thực hiện được thao tác của bạn.</p>"
        + $"<p><strong>Mã tra cứu lỗi:</strong> <code>{WebUtility.HtmlEncode(requestId)}</code></p>"
        + "<p>Hãy thử lại. Nếu vẫn lỗi, gửi mã tra cứu lỗi ở trên cho quản trị viên.</p>"
        + "<p><a href=\"/\">Về trang chủ</a></p></main></body></html>";

    public static readonly string NotFoundHtml =
        "<!DOCTYPE html><html lang=\"vi\"><head><meta charset=\"utf-8\" />"
        + "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\" />"
        + $"<title>Không tìm thấy trang - {WebUtility.HtmlEncode(Brand.Name)}</title>"
        + "<link rel=\"stylesheet\" href=\"/lib/bootstrap/dist/css/bootstrap.min.css\" /></head>"
        + "<body><main class=\"container py-4\" style=\"max-width:40rem\">"
        + $"<p><a href=\"/\" class=\"fw-bold text-decoration-none\">{WebUtility.HtmlEncode(Brand.Name)}</a></p>"
        + "<h1 class=\"h3\">Không tìm thấy trang này.</h1>"
        + "<p>Địa chỉ có thể đã gõ sai, hoặc trang đã bị xóa.</p>"
        + "<p><a href=\"/\">Về trang chủ</a></p></main></body></html>";

    public static readonly string ForbiddenHtml =
        "<!DOCTYPE html><html lang=\"vi\"><head><meta charset=\"utf-8\" />"
        + "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\" />"
        + $"<title>Không có quyền - {WebUtility.HtmlEncode(Brand.Name)}</title>"
        + "<link rel=\"stylesheet\" href=\"/lib/bootstrap/dist/css/bootstrap.min.css\" /></head>"
        + "<body><main class=\"container py-4\" style=\"max-width:40rem\">"
        + $"<p><a href=\"/\" class=\"fw-bold text-decoration-none\">{WebUtility.HtmlEncode(Brand.Name)}</a></p>"
        + "<h1 class=\"h3\">Bạn không có quyền xem trang này.</h1>"
        + "<p>Trang này chỉ dành cho người có vai trò phù hợp, ví dụ quản trị viên hoặc giảng viên của lớp.</p>"
        + "<p><a href=\"/\">Về trang chủ</a></p></main></body></html>";

    public static bool WantsStatusPage(HttpContext context) =>
        context.Response.StatusCode is StatusCodes.Status404NotFound or StatusCodes.Status403Forbidden
        && (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method))
        && context.Request.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase)
        && !new[] { "/css", "/js", "/lib", "/img", "/hubs" }.Any(p => context.Request.Path.StartsWithSegments(p));

    public static async Task WriteStatusPageAsync(HttpContext context)
    {
        context.Response.ContentType = "text/html; charset=utf-8";
        await context.Response.WriteAsync(context.Response.StatusCode == StatusCodes.Status403Forbidden ? ForbiddenHtml : NotFoundHtml);
    }

    public static async Task WriteAsync(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "text/html; charset=utf-8";
        context.Response.Headers.CacheControl = "no-store";
        await context.Response.WriteAsync(Html(AuditLog.RequestId(context)));
    }
}
