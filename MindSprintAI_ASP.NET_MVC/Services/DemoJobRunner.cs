namespace MindSprintAI_ASP.NET_MVC.Services;

public sealed class DemoJobRunner(IServiceScopeFactory scopes, ILogger<DemoJobRunner> log)
{
    public sealed record Status(string Label, string UserId, bool Running, string? Message, string? Password, bool Failed, DateTime At);

    private readonly object gate = new();
    public Status? Current { get; private set; }

    public bool TryStart(string label, string userId, Func<IServiceProvider, string, Task<(string Message, string? Password)>> work)
    {
        lock (gate)
        {
            if (Current is { Running: true }) return false;
            Current = new(label, userId, true, null, null, false, DateTime.UtcNow);
        }
        _ = Task.Run(async () =>
        {
            Status done;
            try
            {
                using var scope = scopes.CreateScope();
                var (message, password) = await work(scope.ServiceProvider, userId);
                done = new(label, userId, false, message, password, false, DateTime.UtcNow);
            }
            catch (Exception ex)
            {
                log.LogError(ex, "Việc dữ liệu mẫu {Label} thất bại", label);
                done = new(label, userId, false, ex is BusinessException ? ex.Message : "Có lỗi khi chạy. Xem nhật ký hệ thống.", null, true, DateTime.UtcNow);
            }
            lock (gate) Current = done;
        });
        return true;
    }
}
