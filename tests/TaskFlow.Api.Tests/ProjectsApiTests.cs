using System.Net;
using TaskFlow.Api.Dtos;

namespace TaskFlow.Api.Tests;

public sealed class ProjectsApiTests : IDisposable
{
    private readonly TaskFlowApiFactory _factory = new();
    private readonly HttpClient _client;

    public ProjectsApiTests() => _client = _factory.CreateClient();

    public void Dispose() => _factory.Dispose();

    private async Task<ProjectDto> CreateProjectAsync(string name)
    {
        var response = await _client.PostJsonAsync("/api/projects", new { name });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadAsync<ProjectDto>();
    }

    [Fact]
    public async Task GetAll_returns_the_seeded_project()
    {
        var projects = await (await _client.GetAsync("/api/projects")).ReadAsync<List<ProjectDto>>();

        var project = Assert.Single(projects);
        Assert.Equal("Portfolio", project.Name);
    }

    [Fact]
    public async Task Create_returns_201_with_location_and_trimmed_name()
    {
        var response = await _client.PostJsonAsync("/api/projects", new { name = "  Website  ", description = "Landing page" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.ReadAsync<ProjectDto>();
        Assert.Equal("Website", created.Name);
        Assert.EndsWith($"/api/projects/{created.Id}", response.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Duplicate_name_returns_409_problem_details()
    {
        await CreateProjectAsync("Website");

        var response = await _client.PostJsonAsync("/api/projects", new { name = "Website" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("")]
    [InlineData("x")]
    public async Task Invalid_name_returns_400(string name)
    {
        var response = await _client.PostJsonAsync("/api/projects", new { name });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Unknown_project_returns_404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/api/projects/999")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/api/projects/999/stats")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync("/api/projects/999")).StatusCode);
    }

    [Fact]
    public async Task Delete_removes_the_project_and_its_tasks()
    {
        var project = await CreateProjectAsync("Temporary");
        var task = await (await _client.PostJsonAsync("/api/tasks", new { title = "Task", projectId = project.Id })).ReadAsync<TaskDto>();

        var response = await _client.DeleteAsync($"/api/projects/{project.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/projects/{project.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/tasks/{task.Id}")).StatusCode);
    }

    [Fact]
    public async Task Stats_count_tasks_by_status_and_overdue()
    {
        var project = await CreateProjectAsync("Stats");
        var yesterday = DateTime.UtcNow.AddDays(-1);
        var tomorrow = DateTime.UtcNow.AddDays(1);

        await _client.PostJsonAsync("/api/tasks", new { title = "Overdue", dueDate = yesterday, projectId = project.Id });
        await _client.PostJsonAsync("/api/tasks", new { title = "Not yet due", dueDate = tomorrow, projectId = project.Id });
        var inProgress = await (await _client.PostJsonAsync("/api/tasks", new { title = "Working", projectId = project.Id })).ReadAsync<TaskDto>();
        var done = await (await _client.PostJsonAsync("/api/tasks", new { title = "Finished", dueDate = yesterday, projectId = project.Id })).ReadAsync<TaskDto>();
        await _client.PatchJsonAsync($"/api/tasks/{inProgress.Id}/status", new { status = "InProgress" });
        await _client.PatchJsonAsync($"/api/tasks/{done.Id}/status", new { status = "Done" });

        var stats = await (await _client.GetAsync($"/api/projects/{project.Id}/stats")).ReadAsync<ProjectStatsDto>();

        Assert.Equal(new ProjectStatsDto(project.Id, "Stats", Total: 4, Todo: 2, InProgress: 1, Done: 1, Overdue: 1, CompletionPercent: 25), stats);
    }

    [Fact]
    public async Task Stats_of_an_empty_project_are_zero()
    {
        var project = await CreateProjectAsync("Empty");

        var stats = await (await _client.GetAsync($"/api/projects/{project.Id}/stats")).ReadAsync<ProjectStatsDto>();

        Assert.Equal(0, stats.Total);
        Assert.Equal(0, stats.CompletionPercent);
    }
}
