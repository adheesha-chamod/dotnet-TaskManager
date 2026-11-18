using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TaskManagerApi.Data;
using TaskManagerApi.Dtos;
using TaskManagerApi.Exceptions;
using TaskManagerApi.Models;
using TaskManagerApi.Services;

namespace TaskManagerApi.Tests.Services;

public sealed class TaskServiceTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly TaskDbContext _db;
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 1, 1, 9, 0, 0, TimeSpan.Zero));
    private readonly CapturingLogger<TaskService> _logger = new();
    private readonly TaskService _service;

    public TaskServiceTests()
    {
        _connection.Open();
        _db = new TaskDbContext(new DbContextOptionsBuilder<TaskDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();
        _service = new TaskService(_db, _time, _logger);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private static CreateTaskRequest NewTask(string title = "Task") => new(title, null, null);

    [Fact]
    public async Task Create_TrimsTitle_DefaultsToTodo_AndSetsTimestamps()
    {
        var created = await _service.CreateAsync(
            new CreateTaskRequest("  Write docs  ", "desc", _time.GetUtcNow().AddDays(7)), default);

        Assert.True(created.Id > 0);
        Assert.Equal("Write docs", created.Title);
        Assert.Equal(TaskItemStatus.Todo, created.Status);
        Assert.Equal(_time.GetUtcNow(), created.CreatedAt);
        Assert.Equal(created.CreatedAt, created.UpdatedAt);
    }

    [Fact]
    public async Task GetAll_ReturnsTasksOrderedById_AndFiltersByStatus()
    {
        var first = await _service.CreateAsync(NewTask("one"), default);
        await _service.CreateAsync(NewTask("two"), default);
        await _service.UpdateAsync(first.Id, new UpdateTaskRequest("one", null, TaskItemStatus.Done, null), default);

        var all = await _service.GetAllAsync(null, default);
        var done = await _service.GetAllAsync(TaskItemStatus.Done, default);
        var inProgress = await _service.GetAllAsync(TaskItemStatus.InProgress, default);

        Assert.Equal(["one", "two"], all.Select(t => t.Title));
        Assert.Equal(first.Id, Assert.Single(done).Id);
        Assert.Empty(inProgress);
    }

    [Fact]
    public async Task GetById_ReturnsTask()
    {
        var created = await _service.CreateAsync(NewTask(), default);

        var found = await _service.GetByIdAsync(created.Id, default);

        Assert.Equal(created, found);
    }

    [Fact]
    public async Task Update_ChangesFields_AndAdvancesOnlyUpdatedAt()
    {
        var created = await _service.CreateAsync(NewTask(), default);
        _time.Advance(TimeSpan.FromHours(1));

        var updated = await _service.UpdateAsync(
            created.Id, new UpdateTaskRequest(" Renamed ", "d", TaskItemStatus.InProgress, null), default);

        Assert.Equal("Renamed", updated.Title);
        Assert.Equal("d", updated.Description);
        Assert.Equal(TaskItemStatus.InProgress, updated.Status);
        Assert.Equal(created.CreatedAt, updated.CreatedAt);
        Assert.Equal(created.CreatedAt.AddHours(1), updated.UpdatedAt);
        Assert.Equal(updated, await _service.GetByIdAsync(created.Id, default));
    }

    [Fact]
    public async Task Delete_RemovesTask()
    {
        var created = await _service.CreateAsync(NewTask(), default);

        await _service.DeleteAsync(created.Id, default);

        Assert.Empty(await _service.GetAllAsync(null, default));
    }

    [Fact]
    public async Task GetById_WhenMissing_LogsWarningAndThrowsNotFound()
    {
        var ex = await Assert.ThrowsAsync<NotFoundException>(() => _service.GetByIdAsync(42, default));

        Assert.Contains("42", ex.Message);
        var entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Contains("42", entry.Message);
    }

    [Fact]
    public async Task Update_WhenMissing_ThrowsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() =>
            _service.UpdateAsync(42, new UpdateTaskRequest("x", null, TaskItemStatus.Todo, null), default));
    }

    [Fact]
    public async Task Delete_WhenMissing_ThrowsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.DeleteAsync(42, default));
    }

    private sealed class FakeTimeProvider(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now += by;
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Entries.Add((logLevel, formatter(state, exception)));
    }
}
