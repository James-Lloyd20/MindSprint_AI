using System.Security.Claims;

namespace MindSprintAI_ASP.NET_MVC.Services;

public static class LegalPolicy
{
    public const int CurrentVersion = 1;
    public const string Claim = "qem_policy";

    public static int? AcceptedVersion(ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue(Claim), out var v) ? v : null;

    public static bool NeedsAcceptance(ClaimsPrincipal user) =>
        user.Identity?.IsAuthenticated == true && (AcceptedVersion(user) ?? 0) < CurrentVersion;
}

public sealed record LegalInfo(string OwnerName, string ContactEmail, string EffectiveDate, string Domain)
{
    public static LegalInfo From(IConfiguration config)
    {
        static string Or(string? value, string blank) => string.IsNullOrWhiteSpace(value) ? blank : value.Trim();
        var host = Uri.TryCreate(config["App:BaseUrl"], UriKind.Absolute, out var uri) ? uri.Host : null;
        return new(Or(config["Legal:OwnerName"], "[ĐIỀN: họ tên]"),
            Or(config["Legal:ContactEmail"], "[ĐIỀN: email liên hệ]"),
            Or(config["Legal:EffectiveDate"], "[ĐIỀN: ngày hiệu lực]"),
            Or(host, "[ĐIỀN: tên miền]"));
    }
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class AllowWithoutPolicyAttribute : Attribute;
