namespace MindSprintAI_ASP.NET_MVC.Data.Entities;

public enum StudyTopic { Mixed = 0, English = 1, Programming = 2, General = 3 }

public class StudySlot
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
       public DayOfWeek DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public StudyTopic Topic { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
