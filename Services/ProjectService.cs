using Microsoft.EntityFrameworkCore;
using TaskFlow.Api.Data;
using TaskFlow.Api.Dtos;
using TaskFlow.Api.Models;
using TaskStatus = TaskFlow.Api.Models.TaskStatus;

namespace TaskFlow.Api.Services;

public interface IProjectService
{
    Task<IReadOnlyList<ProjectDto>> GetAllAsync(CancellationToken ct);
    Task<ProjectDto> GetByIdAsync(int id, CancellationToken ct);
    Task<ProjectDto> CreateAsync(CreateProjectDto dto, CancellationToken ct);
    Task DeleteAsync(int id, CancellationToken ct);
    Task<ProjectStatsDto> GetStatsAsync(int id, CancellationToken ct);
}

public class ProjectService : IProjectService
{
    private readonly AppDbContext _db;

    public ProjectService(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<ProjectDto>> GetAllAsync(CancellationToken ct) =>
        await _db.Projects
            .AsNoTracking()
            .OrderBy(p => p.Name)
            .Select(p => new ProjectDto(
                p.Id, p.Name, p.Description,
                p.Tasks.Count,
                p.Tasks.Count(t => t.Status == TaskStatus.Done)))
            .ToListAsync(ct);

    public async Task<ProjectDto> GetByIdAsync(int id, CancellationToken ct) =>
        await _db.Projects
            .AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new ProjectDto(
                p.Id, p.Name, p.Description,
                p.Tasks.Count,
                p.Tasks.Count(t => t.Status == TaskStatus.Done)))
            .FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException(nameof(Project), id);

    public async Task<ProjectDto> CreateAsync(CreateProjectDto dto, CancellationToken ct)
    {
        var name = dto.Name.Trim();
        if (await _db.Projects.AnyAsync(p => p.Name == name, ct))
            throw new ConflictException($"Project '{name}' already exists.");

        var project = new Project { Name = name, Description = dto.Description };
        _db.Projects.Add(project);
        await _db.SaveChangesAsync(ct);

        return new ProjectDto(project.Id, project.Name, project.Description, 0, 0);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var project = await _db.Projects.FindAsync(new object[] { id }, ct)
                      ?? throw new NotFoundException(nameof(Project), id);
        _db.Projects.Remove(project);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<ProjectStatsDto> GetStatsAsync(int id, CancellationToken ct)
    {
        var project = await _db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct)
                      ?? throw new NotFoundException(nameof(Project), id);

        var now = DateTime.UtcNow;
        var tasks = await _db.Tasks
            .AsNoTracking()
            .Where(t => t.ProjectId == id)
            .Select(t => new { t.Status, t.DueDate })
            .ToListAsync(ct);

        int total = tasks.Count;
        int todo = tasks.Count(t => t.Status == TaskStatus.Todo);
        int inProgress = tasks.Count(t => t.Status == TaskStatus.InProgress);
        int done = tasks.Count(t => t.Status == TaskStatus.Done);
        int overdue = tasks.Count(t => t.Status != TaskStatus.Done && t.DueDate < now);
        double percent = total == 0 ? 0 : Math.Round(done * 100.0 / total, 1);

        return new ProjectStatsDto(id, project.Name, total, todo, inProgress, done, overdue, percent);
    }
}
