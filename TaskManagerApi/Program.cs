using System.Text.Json.Serialization;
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
            .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
        builder.Services.AddProblemDetails();

        // MySQL via Oracle's official EF Core provider. The connection string comes from configuration
        // (appsettings*.json or the ConnectionStrings__TaskDb environment variable).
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
