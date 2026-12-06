using Microsoft.EntityFrameworkCore;
using SmartQueue.Api.ExceptionHandling;
using SmartQueue.Api.Health;
using SmartQueue.Application;
using SmartQueue.Infrastructure;
using SmartQueue.Infrastructure.Persistence;

var migrate = args is ["--migrate"];
var builder = WebApplication.CreateBuilder(migrate ? [] : args);

// Service Registration
builder.Services.AddControllers();
builder.Services.AddOpenApi();

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHealthChecks().AddCheck<PostgreSqlReadinessCheck>(
    "postgresql", timeout: TimeSpan.FromSeconds(3));

var app = builder.Build();

if (migrate)
{
    await using (app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<QueueDbContext>();
        await db.Database.MigrateAsync();
    }

    return;
}

// Middleware Pipeline
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint(
            "/openapi/v1.json",
            "Smart Queue API v1");

        options.RoutePrefix = "swagger";
        options.DocumentTitle = "Smart Queue API";
    });
}

if (app.Configuration.GetValue("HttpsRedirection:Enabled", true))
    app.UseHttpsRedirection();

app.MapHealthChecks("/health/ready");
app.MapControllers();

app.Run();

public partial class Program { }
