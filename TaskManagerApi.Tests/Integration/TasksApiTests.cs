using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using TaskManagerApi.Dtos;
using TaskManagerApi.Exceptions;
using TaskManagerApi.Enums;
using TaskManagerApi.Services;

namespace TaskManagerApi.Tests.Integration;

public sealed class TasksApiTests : IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    // xUnit creates a new instance of this class per test, so each test gets its own host and empty database.
    private readonly TaskApiFactory _factory = new();

    public void Dispose()
    {
        _factory.Dispose();
    }

    private HttpClient NewClient()
    {
        return _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    // A client whose task service always throws the given exception, to test error responses.
    private HttpClient NewClientThatThrows(Exception exception, ILoggerProvider? logProvider = null)
    {
        return _factory
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureServices(services =>
                {
                    services.RemoveAll<ITaskService>();
                    services.AddScoped<ITaskService>(_ => new ThrowingTaskService(exception));
                });
                if (logProvider is not null)
                {
                    builder.ConfigureLogging(logging => logging.AddProvider(logProvider));
                }
            })
            .CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    // Records every log entry so tests can assert on logging.
    private sealed class ListLoggerProvider : ILoggerProvider
    {
        public List<(LogLevel Level, string Message, Exception? Exception)> Entries { get; } = [];

        public ILogger CreateLogger(string categoryName)
        {
            return new ListLogger(Entries);
        }

        public void Dispose()
        {
        }

        private sealed class ListLogger(List<(LogLevel, string, Exception?)> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull
            {
                return null;
            }

            public bool IsEnabled(LogLevel logLevel)
            {
                return true;
            }

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                lock (entries)
                {
                    entries.Add((logLevel, formatter(state, exception), exception));
                }
            }
        }
    }

    private sealed class ThrowingTaskService(Exception exception) : ITaskService
    {
        public Task<TaskResponse> CreateAsync(CreateTaskRequest request, CancellationToken ct)
        {
            throw exception;
        }

        public Task<TaskResponse> GetByIdAsync(int id, CancellationToken ct)
        {
            throw exception;
        }

        public Task<IReadOnlyList<TaskResponse>> GetAllAsync(TaskItemStatus? status, CancellationToken ct)
        {
            throw exception;
        }

        public Task<TaskResponse> UpdateAsync(int id, UpdateTaskRequest request, CancellationToken ct)
        {
            throw exception;
        }

        public Task DeleteAsync(int id, CancellationToken ct)
        {
            throw exception;
        }
    }

    private static async Task<TaskResponse> CreateAsync(HttpClient client, string title = "Task")
    {
        var response = await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest { Title = title }, Json);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TaskResponse>(Json))!;
    }

    [Fact]
    public async Task Create_ReturnsCreatedWithLocationAndDefaultStatus()
    {
        var client = NewClient();

        var response = await client.PostAsJsonAsync(
            "/api/tasks", new CreateTaskRequest { Title = "  Write docs  ", Description = "desc" }, Json);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var task = (await response.Content.ReadFromJsonAsync<TaskResponse>(Json))!;
        Assert.Equal("Write docs", task.Title);
        Assert.Equal(TaskItemStatus.Todo, task.Status);
        Assert.EndsWith($"/api/Tasks/{task.Id}", response.Headers.Location!.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task Create_WithMissingTitle_ReturnsValidationProblem(string? title)
    {
        var client = NewClient();

        var response = await client.PostAsJsonAsync("/api/tasks", new { title }, Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetById_ReturnsTask_AndNotFoundForUnknownId()
    {
        var client = NewClient();
        var created = await CreateAsync(client);

        var found = await client.GetAsync($"/api/tasks/{created.Id}");
        var missing = await client.GetAsync("/api/tasks/9999");

        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task NotFound_ReturnsProblemDetailsWithTraceId()
    {
        var client = NewClient();

        var response = await client.GetAsync("/api/tasks/9999");

        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = (await response.Content.ReadFromJsonAsync<JsonElement>(Json));
        Assert.Equal(404, body.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrEmpty(body.GetProperty("title").GetString()));
        Assert.Contains("9999", body.GetProperty("detail").GetString());
        Assert.False(string.IsNullOrEmpty(body.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task BadRequestException_ReturnsProblemDetailsWithItsMessage()
    {
        var client = NewClientThatThrows(new BadRequestException("Due date cannot be in the past."));

        var response = await client.GetAsync("/api/tasks");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Json);
        Assert.Equal(400, body.GetProperty("status").GetInt32());
        Assert.Equal("Due date cannot be in the past.", body.GetProperty("detail").GetString());
    }

    [Theory]
    [InlineData(401)]
    [InlineData(403)]
    public async Task UnauthorizedAndForbiddenExceptions_MapToTheirStatusWithDefaultMessage(int status)
    {
        Exception exception = status == 401 ? new UnauthorizedException() : new ForbiddenException();
        var client = NewClientThatThrows(exception);

        var response = await client.GetAsync("/api/tasks");

        Assert.Equal(status, (int)response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Json);
        Assert.False(string.IsNullOrEmpty(body.GetProperty("title").GetString()));
        Assert.Equal(exception.Message, body.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task UnexpectedException_ReturnsGenericProblemDetailsWithoutLeakingMessage()
    {
        var client = NewClientThatThrows(new InvalidOperationException("secret internal detail"));

        var response = await client.GetAsync("/api/tasks");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var text = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("secret internal detail", text);
        var body = JsonDocument.Parse(text).RootElement;
        Assert.Equal(500, body.GetProperty("status").GetInt32());
        Assert.Equal("An unexpected error occurred", body.GetProperty("title").GetString());
        Assert.False(string.IsNullOrEmpty(body.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task UnexpectedException_IsLoggedAtErrorLevel()
    {
        var logs = new ListLoggerProvider();
        var boom = new InvalidOperationException("boom");
        var client = NewClientThatThrows(boom, logs);

        await client.GetAsync("/api/tasks");

        Assert.Contains(logs.Entries, e => e.Level == LogLevel.Error && ReferenceEquals(e.Exception, boom));
    }

    [Fact]
    public async Task ValidationFailure_ReturnsProblemDetailsWithFieldErrors()
    {
        var client = NewClient();

        var response = await client.PostAsJsonAsync("/api/tasks", new { title = "" }, Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = (await response.Content.ReadFromJsonAsync<JsonElement>(Json));
        Assert.Equal(400, body.GetProperty("status").GetInt32());
        Assert.True(body.GetProperty("errors").TryGetProperty("Title", out _));
        Assert.False(string.IsNullOrEmpty(body.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task GetAll_FiltersByStatus()
    {
        var client = NewClient();
        var first = await CreateAsync(client, "one");
        await CreateAsync(client, "two");
        await client.PutAsJsonAsync(
            $"/api/tasks/{first.Id}", new UpdateTaskRequest { Title = "one", Status = TaskItemStatus.Done }, Json);

        var all = await client.GetFromJsonAsync<List<TaskResponse>>("/api/tasks", Json);
        var done = await client.GetFromJsonAsync<List<TaskResponse>>("/api/tasks?status=Done", Json);

        Assert.Equal(2, all!.Count);
        Assert.Equal(first.Id, Assert.Single(done!).Id);
    }

    [Fact]
    public async Task Update_ChangesFields_AndReturnsNotFoundForUnknownId()
    {
        var client = NewClient();
        var created = await CreateAsync(client);
        var update = new UpdateTaskRequest
        {
            Title = "Renamed",
            Description = "d",
            Status = TaskItemStatus.InProgress
        };

        var ok = await client.PutAsJsonAsync($"/api/tasks/{created.Id}", update, Json);
        var missing = await client.PutAsJsonAsync("/api/tasks/9999", update, Json);

        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var task = (await ok.Content.ReadFromJsonAsync<TaskResponse>(Json))!;
        Assert.Equal("Renamed", task.Title);
        Assert.Equal(TaskItemStatus.InProgress, task.Status);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Update_WithInvalidStatus_ReturnsBadRequest()
    {
        var client = NewClient();
        var created = await CreateAsync(client);

        var response = await client.PutAsJsonAsync(
            $"/api/tasks/{created.Id}", new { title = "x", status = "Bogus" }, Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Delete_RemovesTask_AndReturnsNotFoundWhenRepeated()
    {
        var client = NewClient();
        var created = await CreateAsync(client);

        var first = await client.DeleteAsync($"/api/tasks/{created.Id}");
        var second = await client.DeleteAsync($"/api/tasks/{created.Id}");
        var get = await client.GetAsync($"/api/tasks/{created.Id}");

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, second.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
    }
}
