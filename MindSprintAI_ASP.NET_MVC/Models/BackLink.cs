using Microsoft.AspNetCore.Http;

namespace MindSprintAI_ASP.NET_MVC.Models;

public static class BackLink
{
    public static string Url(HttpRequest request, string fallback)
    {
        if (!Uri.TryCreate(request.Headers.Referer.ToString(), UriKind.Absolute, out var referer)) return fallback;
        var sameHost = string.Equals(referer.Scheme, request.Scheme, StringComparison.OrdinalIgnoreCase)
            && string.Equals(referer.Authority, request.Host.Value, StringComparison.OrdinalIgnoreCase);
        var path = referer.PathAndQuery;
        var samePage = string.Equals(referer.AbsolutePath, (request.PathBase + request.Path).Value, StringComparison.OrdinalIgnoreCase);
        return sameHost && !samePage && path.StartsWith('/') && !path.StartsWith("//") ? path : fallback;
    }
}
