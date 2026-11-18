using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using TaskManagerApi.Dtos;
using TaskManagerApi.Models;

namespace TaskManagerApi.Tests.Integration;

public class TasksApiTests : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly WebApplicationFactory<Program> _factory;

    public TasksApiTests(WebApplicationFactory<Program> factory) => _factory = factory;

    // Each test gets its own host and its own uniquely named in-memory database, so it starts empty.
    private HttpClient NewClient() => _factory
        .WithWebHostBuilder(builder => builder.UseSetting(
            "ConnectionStrings:TaskDb", $"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared"))
        .CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static async Task<TaskResponse> CreateAsync(HttpClient client, string title = "Task")
    {
        var response = await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest(title, null, null), Json);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TaskResponse>(Json))!;
    }

    [Fact]
    public async Task Create_ReturnsCreatedWithLocationAndDefaultStatus()
    {
        var client = NewClient();

        var response = await client.PostAsJsonAsync(
            "/api/tasks", new CreateTaskRequest("  Write docs  ", "desc", null), Json);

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
        Assert.Equal("Resource not found", body.GetProperty("title").GetString());
        Assert.Contains("9999", body.GetProperty("detail").GetString());
        Assert.False(string.IsNullOrEmpty(body.GetProperty("traceId").GetString()));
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
        Assert.Contains("errors", body.GetProperty("detail").GetString());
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
            $"/api/tasks/{first.Id}", new UpdateTaskRequest("one", null, TaskItemStatus.Done, null), Json);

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
        var update = new UpdateTaskRequest("Renamed", "d", TaskItemStatus.InProgress, null);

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
