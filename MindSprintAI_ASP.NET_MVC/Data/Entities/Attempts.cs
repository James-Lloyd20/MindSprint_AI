namespace MindSprintAI_ASP.NET_MVC.Data.Entities;

public class Attempt : IVersioned
{
    public DateTime? DeviceConsentAt { get; set; }
    public string? LightHash { get; set; }
    public string? FullHash { get; set; }
    public string? NetworkPrefix { get; set; }
    public bool MonitorScreen { get; set; }
    public int? AutoSubmitLeaves { get; set; }
    public DateTime? MonitorHeartbeatAt { get; set; }
    public DateTime? MonitorWindowAt { get; set; }
    public int MonitorEventCount { get; set; }
    public bool LeaveBellSent { get; set; }
    public List<DeviceChangeRequest> DeviceChanges { get; set; } = [];
    public List<ScreenLeave> ScreenLeaves { get; set; } = [];
    public CriticalLabel CriticalLabel { get; set; }
    public string? CriticalReasons { get; set; }
    public bool FailedCriticalQuestion { get; set; }
    public long Id { get; set; }
    public int Version { get; set; }
    public int ParticipantId { get; set; }
    public Participant Participant { get; set; } = null!;
    public int AttemptNumber { get; set; }
    public AttemptKind Kind { get; set; } = AttemptKind.Normal;
    public bool MadeAsGuest { get; set; }
    public bool ExcludeFromGradebook { get; set; }

    public int? RetakeRequestId { get; set; }
    public RetakeRequest? RetakeRequest { get; set; }

    public AttemptStatus Status { get; set; } = AttemptStatus.InProgress;
    public AttemptEndReason? EndReason { get; set; }
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? EndedAt { get; set; }

    public DateTime? DeadlineAt { get; set; }
    public string? ActiveDeviceId { get; set; }
    public DateTime? LastSeenAt { get; set; }
    public DateTime? DisconnectedAt { get; set; }

    private decimal _firstScore;
    public decimal? FirstScoreExact { get; set; }
    public decimal FirstScore { get => FirstScoreExact ?? _firstScore; set { _firstScore = value; FirstScoreExact = value; } }
    public decimal? PracticeScore { get; set; }
    public decimal MaxScore { get; set; }
    public int MasteredCount { get; set; }
    public DateTime? MasteryReachedAt { get; set; }

    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    public string? CancelledById { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<AttemptQuestion> Questions { get; set; } = [];
}

public class AttemptQuestion
{
    public long Id { get; set; }
    public long AttemptId { get; set; }
    public Attempt Attempt { get; set; } = null!;
    public int QuestionId { get; set; }
    public Question Question { get; set; } = null!;
    public int QuestionVersion { get; set; }
    public int DisplayOrder { get; set; }
    public string? OptionOrderJson { get; set; }
    public string SnapshotJson { get; set; } = "";
    public AttemptQuestionState State { get; set; } = AttemptQuestionState.Unanswered;
    public bool Flagged { get; set; }
    public int AnswerCount { get; set; }
    public bool IsMastered { get; set; }
    private decimal? _firstScore, _latestScore;
    public decimal? FirstScoreExact { get; set; }
    public decimal? LatestScoreExact { get; set; }
    public decimal? FirstScore { get => FirstScoreExact ?? _firstScore; set { _firstScore = value; FirstScoreExact = value; } }
    public decimal? LatestScore { get => LatestScoreExact ?? _latestScore; set { _latestScore = value; LatestScoreExact = value; } }
    public DateTime? TimerStartedAt { get; set; }
    public int? TimeLeftSeconds { get; set; }
    public string? DraftJson { get; set; }
    public DateTime? DraftSavedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<AnswerSubmission> Submissions { get; set; } = [];
}

public class AnswerSubmission
{
    public long Id { get; set; }
    public long AttemptQuestionId { get; set; }
    public AttemptQuestion AttemptQuestion { get; set; } = null!;

    public Guid ClientRequestId { get; set; }
    public string PayloadJson { get; set; } = "";
    public bool? IsCorrect { get; set; }
    private decimal? _score;
    public decimal? ScoreExact { get; set; }
    public decimal? Score { get => ScoreExact ?? _score; set { _score = value; ScoreExact = value; } }
    public bool IsFirstAnswer { get; set; }
    public bool IsFinal { get; set; }
    public bool PublishedToClass { get; set; }
    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;
}
