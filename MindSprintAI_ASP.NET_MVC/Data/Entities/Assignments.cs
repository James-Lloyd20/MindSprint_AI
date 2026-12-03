namespace MindSprintAI_ASP.NET_MVC.Data.Entities;

public class Assignment : IVersioned
{
    public bool DeviceLock { get; set; }
    public bool MonitorScreen { get; set; }
    public int? AutoSubmitLeaves { get; set; }
    public FlashcardMode FlashcardMode { get; set; }
    public decimal? CriticalThreshold { get; set; }
    public bool CriticalQuestionsEnabled { get; set; }
    public string CriticalQuestionIdsJson { get; set; } = "[]";
    public bool IgnoreQuestionTimers { get; set; }
    public int Id { get; set; }
    public int? ClassroomId { get; set; }
    public Classroom? Classroom { get; set; }
    public string CreatedById { get; set; } = "";
    public int? QuizId { get; set; }
    public Quiz? Quiz { get; set; }
    public int? StudySetId { get; set; }

    public string? PaperTitle { get; set; }
    public string? PaperFileName { get; set; }
    public string? PaperStoredName { get; set; }
    public DateTime? PaperUploadedAt { get; set; }

    public AssignmentMode Mode { get; set; } = AssignmentMode.Practice;
    public AssignmentForm Form { get; set; } = AssignmentForm.QuizOnly;
    public RequiredParts RequiredParts { get; set; } = RequiredParts.Quiz;

    public DateTime? OpensAt { get; set; }
    public DateTime? DueAt { get; set; }
    public int? DurationMinutes { get; set; }
    public DateTime? TestStartedAt { get; set; }
    public DateTime? TestEndsAt { get; set; }

    public int? MaxAttempts { get; set; }
    public int? MasteryThreshold { get; set; }
    public int? AnswersPerQuestion { get; set; }
    public bool ScoreRetries { get; set; }
    public ScoreSelection ScoreSelection { get; set; } = ScoreSelection.Highest;
    public ScoreScale ScoreScale { get; set; } = ScoreScale.Ten;
    public RoundingMode Rounding { get; set; } = RoundingMode.TwoDecimals;
    public decimal? PassMark { get; set; }

    public bool ShuffleQuestions { get; set; }
    public bool ShuffleOptions { get; set; }

    public AudiencePolicy AudiencePolicy { get; set; } = AudiencePolicy.IncludeLateJoiners;
    public StrangerPolicy StrangerPolicy { get; set; } = StrangerPolicy.Reject;

    public bool AllowAiAssistant { get; set; } = true;
    public bool AllowAiAfterTest { get; set; }
    public bool AllowFlashcardsAfterDue { get; set; } = true;
    public bool AllowQuizSelfReview { get; set; }
    public bool AllowCardSelfReview { get; set; }
    public bool AllowOfflineCards { get; set; }

    public DateTime? ScoresPublishedAt { get; set; }
    public DateTime? AnswersPublishedAt { get; set; }
    public DateTime? SurveyResultsPublishedAt { get; set; }

    public AssignmentStatus Status { get; set; } = AssignmentStatus.Open;
    public DateTime? ClosedAt { get; set; }
    public CloseReason? CloseReason { get; set; }
    public DateTime? ReportDeletedAt { get; set; }
    public DateTime? ArchivedAt { get; set; }

    public int Version { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<Participant> Participants { get; set; } = [];
    public List<Regrade> Regrades { get; set; } = [];
}

public class AssignmentChange
{
    public long Id { get; set; }
    public int AssignmentId { get; set; }
    public Assignment Assignment { get; set; } = null!;
    public string ChangedById { get; set; } = "";
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
    public string Field { get; set; } = "";
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public string? Reason { get; set; }
}

public class Participant
{
    public FlashcardMode FlashcardMode { get; set; }
    public int Id { get; set; }
    public int AssignmentId { get; set; }
    public Assignment Assignment { get; set; } = null!;
    public string? UserId { get; set; }
    public ApplicationUser? User { get; set; }

    public int? GuestId { get; set; }
    public Guest? Guest { get; set; }
    public string? GuestDisplayName { get; set; }
    public DateTime? GuestStartedAt { get; set; }

    public bool IsStranger { get; set; }
    public ApprovalStatus ApprovalStatus { get; set; } = ApprovalStatus.NotRequired;

    public int ExtraMinutes { get; set; }
    public string? ExtraMinutesReason { get; set; }
    public int ExtraAttempts { get; set; }
    public string? ExtraAttemptsReason { get; set; }

    public CompletionStatus CompletionStatus { get; set; } = CompletionStatus.NotStarted;
    public CompletionLabels CompletionLabels { get; set; }
    public bool MasteryReached { get; set; }
    public DateTime? CardsCompletionFinalizedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<Attempt> Attempts { get; set; } = [];
    public List<RetakeRequest> RetakeRequests { get; set; } = [];
}

public class RetakeRequest
{
    public int Id { get; set; }
    public int ParticipantId { get; set; }
    public Participant Participant { get; set; } = null!;
    public string Reason { get; set; } = "";
    public RetakeRequestStatus Status { get; set; } = RetakeRequestStatus.Pending;
    public DateTime? WindowStartsAt { get; set; }
    public DateTime? WindowEndsAt { get; set; }
    public string? DecidedById { get; set; }
    public DateTime? DecidedAt { get; set; }
    public bool AnswersWerePublished { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
