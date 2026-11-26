using TaskManagerApi.Dtos;
using TaskManagerApi.Enums;

namespace TaskManagerApi.Services;

/// <remarks>Methods that target a single task throw <see cref="Exceptions.NotFoundException"/> when it does not exist.</remarks>
public interface ITaskService
{
    Task<TaskResponse> CreateAsync(CreateTaskRequest request, CancellationToken cancellationToken);
    
    Task<TaskResponse> GetByIdAsync(int id, CancellationToken cancellationToken);
    
    Task<IReadOnlyList<TaskResponse>> GetAllAsync(TaskItemStatus? status, CancellationToken cancellationToken);
    
    Task<TaskResponse> UpdateAsync(int id, UpdateTaskRequest request, CancellationToken cancellationToken);
    
    Task DeleteAsync(int id, CancellationToken cancellationToken);
}
