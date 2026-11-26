using Microsoft.EntityFrameworkCore;
using TaskManagerApi.Data;
using TaskManagerApi.Dtos;
using TaskManagerApi.Enums;
using TaskManagerApi.Exceptions;
using TaskManagerApi.Models;

namespace TaskManagerApi.Services;

public class TaskService(TaskDbContext db, TimeProvider timeProvider, ILogger<TaskService> logger) : ITaskService
{
    public async Task<TaskResponse> CreateAsync(CreateTaskRequest request, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var task = new TaskItem
        {
            Title = request.Title.Trim(),
            Description = request.Description,
            DueDate = request.DueDate,
            CreatedAt = now,
            UpdatedAt = now
        };

        db.TaskItems.Add(task);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(task);
    }

    public async Task<TaskResponse> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        var task = await GetOrThrowAsync(id, cancellationToken);
        return ToResponse(task);
    }

    public async Task<IReadOnlyList<TaskResponse>> GetAllAsync(
        TaskItemStatus? status, CancellationToken cancellationToken)
    {
        var query = db.TaskItems.AsNoTracking();
        if (status is not null)
        {
            query = query.Where(t => t.Status == status);
        }

        var tasks = await query.OrderBy(t => t.Id).ToListAsync(cancellationToken);
        return tasks.Select(ToResponse).ToList();
    }

    public async Task<TaskResponse> UpdateAsync(
        int id, UpdateTaskRequest request, CancellationToken cancellationToken)
    {
        var task = await GetOrThrowAsync(id, cancellationToken);

        task.Title = request.Title.Trim();
        task.Description = request.Description;
        task.Status = request.Status;
        task.DueDate = request.DueDate;
        task.UpdatedAt = timeProvider.GetUtcNow();

        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(task);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken)
    {
        var task = await GetOrThrowAsync(id, cancellationToken);
        db.TaskItems.Remove(task);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<TaskItem> GetOrThrowAsync(int id, CancellationToken cancellationToken)
    {
        var task = await db.TaskItems.FindAsync([id], cancellationToken);
        if (task is null)
        {
            logger.LogWarning("Task {TaskId} was not found", id);
            throw new NotFoundException($"Task {id} was not found.");
        }

        return task;
    }

    // Mapping lives here, not in the DTO, so DTOs stay independent of the entity.
    private static TaskResponse ToResponse(TaskItem task)
    {
        return new TaskResponse
        {
            Id = task.Id,
            Title = task.Title,
            Description = task.Description,
            Status = task.Status,
            DueDate = task.DueDate,
            CreatedAt = task.CreatedAt,
            UpdatedAt = task.UpdatedAt
        };
    }
}
