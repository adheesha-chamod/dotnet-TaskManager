using TaskManagerApi.Enums;

namespace TaskManagerApi.Models;

public class TaskItem
{
    public int Id { get; init; }
    public required string Title { get; set; }
    public string? Description { get; set; }
    public TaskItemStatus Status { get; set; } = TaskItemStatus.Todo;
    public DateTimeOffset? DueDate { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; set; }
}
