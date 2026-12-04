using Microsoft.EntityFrameworkCore;
using TaskFlow.Api.Data;
using TaskFlow.Api.Dtos;
using TaskFlow.Api.Models;

namespace TaskFlow.Api.Services;

public interface ITaskService
{
    Task<PagedResult<TaskDto>> GetAsync(TaskQuery query, CancellationToken ct);
    Task<TaskDto> GetByIdAsync(int id, CancellationToken ct);
    Task<TaskDto> CreateAsync(CreateTaskDto dto, CancellationToken ct);
    Task<TaskDto> UpdateAsync(int id, UpdateTaskDto dto, CancellationToken ct);
    Task<TaskDto> ChangeStatusAsync(int id, ChangeStatusDto dto, CancellationToken ct);
    Task DeleteAsync(int id, CancellationToken ct);
}

public class TaskService : ITaskService
{
    private readonly AppDbContext _db;
    private readonly ILogger<TaskService> _logger;

    public TaskService(AppDbContext db, ILogger<TaskService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<PagedResult<TaskDto>> GetAsync(TaskQuery q, CancellationToken ct)
    {
        IQueryable<TaskItem> query = _db.Tasks.AsNoTracking();

        // Filtering
        if (q.ProjectId.HasValue) query = query.Where(t => t.ProjectId == q.ProjectId);
        if (q.Status.HasValue) query = query.Where(t => t.Status == q.Status);
        if (q.Priority.HasValue) query = query.Where(t => t.Priority == q.Priority);
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var term = q.Search.Trim();
            query = query.Where(t => t.Title.Contains(term) || (t.Description != null && t.Description.Contains(term)));
        }

        // Sorting
        query = (q.SortBy.ToLowerInvariant(), q.Descending) switch
        {
            ("duedate", false) => query.OrderBy(t => t.DueDate),
            ("duedate", true) => query.OrderByDescending(t => t.DueDate),
            ("priority", false) => query.OrderBy(t => t.Priority),
            ("priority", true) => query.OrderByDescending(t => t.Priority),
            ("title", false) => query.OrderBy(t => t.Title),
            ("title", true) => query.OrderByDescending(t => t.Title),
            (_, false) => query.OrderBy(t => t.CreatedAt),
            _ => query.OrderByDescending(t => t.CreatedAt)
        };

        // Paging
        var total = await query.CountAsync(ct);
        var items = await query
            .Skip((q.Page - 1) * q.PageSize)
            .Take(q.PageSize)
            .ToListAsync(ct);

        return new PagedResult<TaskDto>(items.Select(t => t.ToDto()).ToList(), q.Page, q.PageSize, total);
    }

    public async Task<TaskDto> GetByIdAsync(int id, CancellationToken ct) =>
        (await FindAsync(id, ct)).ToDto();

    public async Task<TaskDto> CreateAsync(CreateTaskDto dto, CancellationToken ct)
    {
        if (!await _db.Projects.AnyAsync(p => p.Id == dto.ProjectId, ct))
            throw new NotFoundException(nameof(Project), dto.ProjectId);

        var task = new TaskItem
        {
            Title = dto.Title.Trim(),
            Description = dto.Description,
            Priority = dto.Priority ?? TaskPriority.Medium,
            DueDate = dto.DueDate,
            ProjectId = dto.ProjectId
        };

        _db.Tasks.Add(task);
        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Task {TaskId} created in project {ProjectId}", task.Id, task.ProjectId);

        return task.ToDto();
    }

    public async Task<TaskDto> UpdateAsync(int id, UpdateTaskDto dto, CancellationToken ct)
    {
        var task = await FindAsync(id, ct);
        task.Title = dto.Title.Trim();
        task.Description = dto.Description;
        task.Priority = dto.Priority ?? task.Priority;
        task.DueDate = dto.DueDate;
        task.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        return task.ToDto();
    }

    public async Task<TaskDto> ChangeStatusAsync(int id, ChangeStatusDto dto, CancellationToken ct)
    {
        var task = await FindAsync(id, ct);
        try
        {
            task.ChangeStatus(dto.Status);
        }
        catch (InvalidOperationException ex)
        {
            throw new ConflictException(ex.Message);
        }

        await _db.SaveChangesAsync(ct);
        return task.ToDto();
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var task = await FindAsync(id, ct);
        _db.Tasks.Remove(task);
        await _db.SaveChangesAsync(ct);
    }

    private async Task<TaskItem> FindAsync(int id, CancellationToken ct) =>
        await _db.Tasks.FirstOrDefaultAsync(t => t.Id == id, ct)
        ?? throw new NotFoundException("Task", id);
}
