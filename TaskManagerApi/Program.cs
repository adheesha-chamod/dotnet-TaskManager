using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.EntityFrameworkCore;
using TaskManagerApi.Data;
using TaskManagerApi.ErrorHandling;
using TaskManagerApi.Services;

namespace TaskManagerApi;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // Add services to the container.

        builder.Services.AddControllers()
            .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
            .ConfigureApiBehaviorOptions(options =>
                // Same ValidationProblemDetails body as the default 400 response, plus a warning log.
                options.InvalidModelStateResponseFactory = context =>
                {
                    var logger = context.HttpContext.RequestServices
                        .GetRequiredService<ILoggerFactory>().CreateLogger("RequestValidation");
                    logger.LogWarning(
                        "Request validation failed for {Method} {Path}: {Errors}",
                        context.HttpContext.Request.Method,
                        context.HttpContext.Request.Path,
                        context.ModelState.Where(e => e.Value?.Errors.Count > 0).Select(e => e.Key));

                    var problem = context.HttpContext.RequestServices
                        .GetRequiredService<ProblemDetailsFactory>()
                        .CreateValidationProblemDetails(
                            context.HttpContext,
                            context.ModelState,
                            detail: "One or more fields are invalid. See the 'errors' property for details.");
                    return new BadRequestObjectResult(problem) { ContentTypes = { "application/problem+json" } };
                });

        // Exception handlers run in registration order; the first one that returns true wins.
        builder.Services.AddExceptionHandler<NotFoundExceptionHandler>();
        builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
        builder.Services.AddProblemDetails();

        // MySQL via Oracle's official EF Core provider. The connection string comes from configuration
        // (appsettings*.json, user-secrets or the ConnectionStrings__TaskDb environment variable).
        var connectionString = builder.Configuration.GetConnectionString("TaskDb")
            ?? throw new InvalidOperationException("Connection string 'TaskDb' is not configured.");
        builder.Services.AddDbContext<TaskDbContext>(options => options.UseMySQL(connectionString));

        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddScoped<ITaskService, TaskService>();
        // Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
        builder.Services.AddOpenApi();

        var app = builder.Build();

        // Configure the HTTP request pipeline.
        app.UseExceptionHandler();
        app.UseStatusCodePages();

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
        }

        app.UseHttpsRedirection();

        app.MapControllers();

        app.Run();
    }
}
