using System.ComponentModel.DataAnnotations;
using TaskManagerApi.Models;

namespace TaskManagerApi.Dtos;

// MVC validates records through their constructor parameters, so attributes go on the parameters.
public record CreateTaskRequest(
    [Required, StringLength(200, MinimumLength = 1)] string Title,
    [StringLength(2000)] string? Description,
    DateTimeOffset? DueDate);

public record UpdateTaskRequest(
    [Required, StringLength(200, MinimumLength = 1)] string Title,
    [StringLength(2000)] string? Description,
    [EnumDataType(typeof(TaskItemStatus))] TaskItemStatus Status,
    DateTimeOffset? DueDate);
