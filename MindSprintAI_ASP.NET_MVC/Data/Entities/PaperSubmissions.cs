namespace MindSprintAI_ASP.NET_MVC.Data.Entities;

public class PaperSubmission
{
    public long AttemptId { get; set; }
    public Attempt Attempt { get; set; } = null!;
    public string Text { get; set; } = "";
    public DateTime? SavedAt { get; set; }
    public decimal? Score { get; set; }
    public string? Comment { get; set; }
    public string? GradedById { get; set; }
    public DateTime? GradedAt { get; set; }
    public List<PaperFile> Files { get; set; } = [];
}

public class PaperFile
{
    public long Id { get; set; }
    public long AttemptId { get; set; }
    public PaperSubmission Submission { get; set; } = null!;
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long SizeBytes { get; set; }
    public string StoredName { get; set; } = "";
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}
