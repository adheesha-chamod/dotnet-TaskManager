using Microsoft.EntityFrameworkCore;
using TaskManagerApi.Models;

namespace TaskManagerApi.Data;

public class TaskDbContext(DbContextOptions<TaskDbContext> options) : DbContext(options)
{
    public DbSet<TaskItem> Tasks => Set<TaskItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TaskItem>(entity =>
        {
            entity.Property(t => t.Title).HasMaxLength(200).IsRequired();
            entity.Property(t => t.Description).HasMaxLength(2000);
            entity.Property(t => t.Status).HasConversion<string>().HasMaxLength(20);

            // MySQL's default datetime has no fractional seconds; precision 6 keeps what the API returns.
            entity.Property(t => t.DueDate).HasPrecision(6);
            entity.Property(t => t.CreatedAt).HasPrecision(6);
            entity.Property(t => t.UpdatedAt).HasPrecision(6);
        });
    }
}
