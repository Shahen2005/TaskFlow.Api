using System.Net;
using System.Text.Json;
using TaskFlow.Api.Dtos;
using TaskFlow.Api.Models;
using TaskStatus = TaskFlow.Api.Models.TaskStatus;

namespace TaskFlow.Api.Tests;

public sealed class TasksApiTests : IDisposable
{
    private const int SeededProjectId = 1;

    private readonly TaskFlowApiFactory _factory = new();
    private readonly HttpClient _client;

    public TasksApiTests() => _client = _factory.CreateClient();

    public void Dispose() => _factory.Dispose();

    private async Task<TaskDto> CreateTaskAsync(object body)
    {
        var response = await _client.PostJsonAsync("/api/tasks", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadAsync<TaskDto>();
    }

    private Task<TaskDto> CreateTaskAsync(string title, string? priority = null) =>
        priority is null
            ? CreateTaskAsync(new { title, projectId = SeededProjectId })
            : CreateTaskAsync(new { title, priority, projectId = SeededProjectId });

    [Fact]
    public async Task Create_returns_201_and_the_task_can_be_read_back()
    {
        var response = await _client.PostJsonAsync("/api/tasks", new { title = "Write tests", priority = "High", projectId = SeededProjectId });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.ReadAsync<TaskDto>();
        var loaded = await (await _client.GetAsync(response.Headers.Location)).ReadAsync<TaskDto>();
        Assert.Equal(created, loaded);
        Assert.Equal(TaskPriority.High, loaded.Priority);
        Assert.Equal(TaskStatus.Todo, loaded.Status);
    }

    [Fact]
    public async Task Priority_defaults_to_Medium()
    {
        var task = await CreateTaskAsync("No priority");

        Assert.Equal(TaskPriority.Medium, task.Priority);
    }

    [Theory]
    [InlineData("""{"title":"Zero","priority":0,"projectId":1}""")]
    [InlineData("""{"title":"Too big","priority":99,"projectId":1}""")]
    [InlineData("""{"title":"Unknown","priority":"Urgent","projectId":1}""")]
    [InlineData("""{"title":"","projectId":1}""")]
    [InlineData("""{"title":"No project"}""")]
    public async Task Invalid_task_returns_400(string json)
    {
        var response = await _client.PostAsync("/api/tasks", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Task_for_unknown_project_returns_404()
    {
        var response = await _client.PostJsonAsync("/api/tasks", new { title = "Orphan", projectId = 999 });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Dates_are_returned_in_UTC_after_a_round_trip()
    {
        var task = await CreateTaskAsync(new { title = "Dated", dueDate = "2030-01-15T03:00:00+03:00", projectId = SeededProjectId });

        var json = await (await _client.GetAsync($"/api/tasks/{task.Id}")).Content.ReadAsStringAsync();
        var dueDate = JsonDocument.Parse(json).RootElement.GetProperty("dueDate").GetString();

        Assert.Equal("2030-01-15T00:00:00Z", dueDate);
    }

    [Fact]
    public async Task Update_changes_fields_and_keeps_priority_when_omitted()
    {
        var task = await CreateTaskAsync("Old title", "High");

        var response = await _client.PutJsonAsync($"/api/tasks/{task.Id}", new { title = "New title", description = "Details" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.ReadAsync<TaskDto>();
        Assert.Equal("New title", updated.Title);
        Assert.Equal("Details", updated.Description);
        Assert.Equal(TaskPriority.High, updated.Priority);
    }

    [Fact]
    public async Task Status_workflow_completes_and_blocks_reopening()
    {
        var task = await CreateTaskAsync("Workflow");

        var done = await (await _client.PatchJsonAsync($"/api/tasks/{task.Id}/status", new { status = "Done" })).ReadAsync<TaskDto>();
        var doneAgain = await (await _client.PatchJsonAsync($"/api/tasks/{task.Id}/status", new { status = "Done" })).ReadAsync<TaskDto>();
        var reopen = await _client.PatchJsonAsync($"/api/tasks/{task.Id}/status", new { status = "Todo" });

        Assert.Equal(TaskStatus.Done, done.Status);
        Assert.NotNull(done.CompletedAt);
        Assert.Equal(done.CompletedAt, doneAgain.CompletedAt);
        Assert.Equal(HttpStatusCode.Conflict, reopen.StatusCode);
    }

    [Theory]
    [InlineData("""{"status":99}""")]
    [InlineData("""{"status":"Finished"}""")]
    [InlineData("{}")]
    public async Task Invalid_status_returns_400(string json)
    {
        var task = await CreateTaskAsync("Status");

        var response = await _client.PatchAsync($"/api/tasks/{task.Id}/status", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var unchanged = await (await _client.GetAsync($"/api/tasks/{task.Id}")).ReadAsync<TaskDto>();
        Assert.Equal(TaskStatus.Todo, unchanged.Status);
    }

    [Fact]
    public async Task Get_filters_searches_sorts_and_pages()
    {
        await CreateTaskAsync("Fix login bug", "Critical");
        await CreateTaskAsync("Write docs", "Low");
        await CreateTaskAsync("Fix footer bug", "High");
        var finished = await CreateTaskAsync("Fix old bug", "Medium");
        await _client.PatchJsonAsync($"/api/tasks/{finished.Id}/status", new { status = "Done" });

        var page1 = await (await _client.GetAsync("/api/tasks?search=bug&status=Todo&sortBy=priority&descending=true&pageSize=1&page=1")).ReadAsync<PagedResult<TaskDto>>();
        var page2 = await (await _client.GetAsync("/api/tasks?search=bug&status=Todo&sortBy=priority&descending=true&pageSize=1&page=2")).ReadAsync<PagedResult<TaskDto>>();

        Assert.Equal(2, page1.TotalCount);
        Assert.Equal(2, page1.TotalPages);
        Assert.Equal("Fix login bug", Assert.Single(page1.Items).Title);
        Assert.Equal("Fix footer bug", Assert.Single(page2.Items).Title);
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("page=2147483647")]
    [InlineData("pageSize=101")]
    [InlineData("status=Unknown")]
    public async Task Invalid_query_returns_400(string query)
    {
        var response = await _client.GetAsync($"/api/tasks?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Delete_removes_the_task()
    {
        var task = await CreateTaskAsync("Delete me");

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/tasks/{task.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/tasks/{task.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"/api/tasks/{task.Id}")).StatusCode);
    }

    [Fact]
    public async Task Not_found_is_reported_as_problem_details()
    {
        var response = await _client.GetAsync("/api/tasks/999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.ReadAsync<Microsoft.AspNetCore.Mvc.ProblemDetails>();
        Assert.Equal(404, problem.Status);
        Assert.Contains("999", problem.Detail);
    }
}
