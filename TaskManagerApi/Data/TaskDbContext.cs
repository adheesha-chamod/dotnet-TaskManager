using Microsoft.EntityFrameworkCore;
using TaskManagerApi.Models;

namespace TaskManagerApi.Data;

public class TaskDbContext(DbContextOptions<TaskDbContext> options) : DbContext(options)
{
    public DbSet<TaskItem> TaskItems => Set<TaskItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Table and column names are set explicitly in lowercase snake_case, the usual MySQL convention.
        modelBuilder.Entity<TaskItem>(entity =>
        {
            entity.ToTable("task_items");

            entity.Property(t => t.Id).HasColumnName("id");
            entity.Property(t => t.Title).HasColumnName("title").HasMaxLength(200).IsRequired();
            entity.Property(t => t.Description).HasColumnName("description").HasMaxLength(2000);
            entity.Property(t => t.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);

            // MySQL's default datetime has no fractional seconds; precision 6 keeps what the API returns.
            entity.Property(t => t.DueDate).HasColumnName("due_date").HasPrecision(6);
            entity.Property(t => t.CreatedAt).HasColumnName("created_at").HasPrecision(6);
            entity.Property(t => t.UpdatedAt).HasColumnName("updated_at").HasPrecision(6);
        });
    }
}
