using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using TaskFlow.Api.Models;
using TaskStatus = TaskFlow.Api.Models.TaskStatus;

namespace TaskFlow.Api.Dtos;

// ---------- Projects ----------
public record ProjectDto(int Id, string Name, string? Description, int TotalTasks, int CompletedTasks);

public record CreateProjectDto(
    [Required, StringLength(100, MinimumLength = 2)] string Name,
    [StringLength(500)] string? Description);

// ---------- Tasks ----------
public record TaskDto(
    int Id,
    string Title,
    string? Description,
    TaskPriority Priority,
    TaskStatus Status,
    DateTime? DueDate,
    DateTime? CompletedAt,
    bool IsOverdue,
    int ProjectId);

public record CreateTaskDto(
    [Required, StringLength(200, MinimumLength = 2)] string Title,
    [StringLength(2000)] string? Description,
    [EnumDataType(typeof(TaskPriority))] TaskPriority? Priority,
    DateTime? DueDate,
    [Range(1, int.MaxValue)] int ProjectId);

public record UpdateTaskDto(
    [Required, StringLength(200, MinimumLength = 2)] string Title,
    [StringLength(2000)] string? Description,
    [EnumDataType(typeof(TaskPriority))] TaskPriority? Priority,
    DateTime? DueDate);

// JsonRequired: without it a missing "status" would silently become Todo (the enum default).
public record ChangeStatusDto([property: JsonRequired][EnumDataType(typeof(TaskStatus))] TaskStatus Status);

// ---------- Query / paging ----------
public class TaskQuery
{
    public int? ProjectId { get; set; }
    public TaskStatus? Status { get; set; }
    public TaskPriority? Priority { get; set; }
    public string? Search { get; set; }
    public string SortBy { get; set; } = "createdAt";   // createdAt | dueDate | priority | title
    public bool Descending { get; set; } = true;

    // Upper bound keeps (Page - 1) * PageSize within int range.
    [Range(1, 1_000_000)] public int Page { get; set; } = 1;
    [Range(1, 100)] public int PageSize { get; set; } = 10;
}

public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
}

public record ProjectStatsDto(int ProjectId, string ProjectName, int Total, int Todo, int InProgress, int Done, int Overdue, double CompletionPercent);

// ---------- Mapping ----------
public static class MappingExtensions
{
    public static TaskDto ToDto(this TaskItem t) =>
        new(t.Id, t.Title, t.Description, t.Priority, t.Status, t.DueDate, t.CompletedAt, t.IsOverdue, t.ProjectId);
}
