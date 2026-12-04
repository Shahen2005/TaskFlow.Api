namespace TaskFlow.Api.Models;

public enum TaskPriority
{
    Low = 1,
    Medium = 2,
    High = 3,
    Critical = 4
}

public enum TaskStatus
{
    Todo = 0,
    InProgress = 1,
    Done = 2
}

/// <summary>Base class for all entities (inheritance + encapsulation).</summary>
public abstract class BaseEntity
{
    public int Id { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}

public class Project : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    public ICollection<TaskItem> Tasks { get; set; } = new List<TaskItem>();
}

public class TaskItem : BaseEntity
{
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public TaskPriority Priority { get; set; } = TaskPriority.Medium;
    public TaskStatus Status { get; private set; } = TaskStatus.Todo;
    public DateTime? DueDate { get; set; }
    public DateTime? CompletedAt { get; private set; }

    public int ProjectId { get; set; }
    public Project? Project { get; set; }

    public bool IsOverdue => Status != TaskStatus.Done && DueDate.HasValue && DueDate.Value < DateTime.UtcNow;

    /// <summary>Domain logic lives in the entity: status transitions are validated here.</summary>
    public void ChangeStatus(TaskStatus newStatus)
    {
        if (Status == TaskStatus.Done && newStatus != TaskStatus.Done)
            throw new InvalidOperationException("A completed task cannot be reopened.");

        if (Status == newStatus) return;

        Status = newStatus;
        CompletedAt = newStatus == TaskStatus.Done ? DateTime.UtcNow : null;
        UpdatedAt = DateTime.UtcNow;
    }
}
