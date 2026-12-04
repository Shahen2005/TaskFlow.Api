using TaskFlow.Api.Models;
using TaskStatus = TaskFlow.Api.Models.TaskStatus;

namespace TaskFlow.Api.Tests;

public class TaskItemTests
{
    [Fact]
    public void Completing_a_task_sets_CompletedAt()
    {
        var task = new TaskItem();

        task.ChangeStatus(TaskStatus.Done);

        Assert.Equal(TaskStatus.Done, task.Status);
        Assert.NotNull(task.CompletedAt);
        Assert.NotNull(task.UpdatedAt);
    }

    [Theory]
    [InlineData(TaskStatus.Todo)]
    [InlineData(TaskStatus.InProgress)]
    public void Completed_task_cannot_be_reopened(TaskStatus newStatus)
    {
        var task = new TaskItem();
        task.ChangeStatus(TaskStatus.Done);

        Assert.Throws<InvalidOperationException>(() => task.ChangeStatus(newStatus));
        Assert.Equal(TaskStatus.Done, task.Status);
    }

    [Fact]
    public void Setting_the_same_status_changes_nothing()
    {
        var task = new TaskItem();
        task.ChangeStatus(TaskStatus.Done);
        var completedAt = task.CompletedAt;
        var updatedAt = task.UpdatedAt;

        task.ChangeStatus(TaskStatus.Done);

        Assert.Equal(completedAt, task.CompletedAt);
        Assert.Equal(updatedAt, task.UpdatedAt);
    }

    [Fact]
    public void Task_is_overdue_only_when_past_due_and_not_done()
    {
        var task = new TaskItem { DueDate = DateTime.UtcNow.AddDays(-1) };
        Assert.True(task.IsOverdue);

        task.ChangeStatus(TaskStatus.Done);
        Assert.False(task.IsOverdue);

        Assert.False(new TaskItem { DueDate = DateTime.UtcNow.AddDays(1) }.IsOverdue);
        Assert.False(new TaskItem().IsOverdue);
    }
}
