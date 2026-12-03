namespace MindSprintAI_ASP.NET_MVC.Data.Entities;

public enum KanbanStatus { Todo = 0, Doing = 1, Done = 2 }

public enum KanbanPriority { Low = 0, Medium = 1, High = 2 }

public class KanbanTask
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public KanbanPriority Priority { get; set; } = KanbanPriority.Medium;
    public KanbanStatus Status { get; set; } = KanbanStatus.Todo;
    public int Position { get; set; }
    public DateTime? DueDate { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
