namespace MindSprintAI_ASP.NET_MVC.Data.Entities;

public enum DeviceChangeStatus { Pending = 1, Approved = 2, Denied = 3, Cancelled = 4 }
public enum ScreenLeaveKind { Hidden = 1, OtherWindow = 2, PageExit = 3, SignalLoss = 4 }

public class DeviceChangeRequest
{
    public long Id { get; set; }
    public long AttemptId { get; set; }
    public Attempt Attempt { get; set; } = null!;
    public string RequestingDeviceId { get; set; } = "";
    public string? Reason { get; set; }
    public DeviceChangeStatus Status { get; set; } = DeviceChangeStatus.Pending;
    public DateTime CreatedAt { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? DecidedById { get; set; }
    public string? LightHash { get; set; }
    public string? FullHash { get; set; }
    public string? NetworkPrefix { get; set; }
}

public class ScreenLeave
{
    public long Id { get; set; }
    public long AttemptId { get; set; }
    public Attempt Attempt { get; set; } = null!;
    public ScreenLeaveKind Kind { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? EndedAt { get; set; }
    public int DurationSeconds { get; set; }
    public bool Counted { get; set; }
    public bool ReportedOffline { get; set; }
}
