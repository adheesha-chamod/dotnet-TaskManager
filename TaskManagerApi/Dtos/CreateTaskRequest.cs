using System.ComponentModel.DataAnnotations;

namespace TaskManagerApi.Dtos;

public class CreateTaskRequest
{
    [Required, StringLength(200, MinimumLength = 1)]
    public string Title { get; set; } = string.Empty;

    [StringLength(2000)]
    public string? Description { get; set; }

    public DateTimeOffset? DueDate { get; set; }
}
