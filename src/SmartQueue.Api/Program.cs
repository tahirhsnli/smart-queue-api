using SmartQueue.Api.ExceptionHandling;
using SmartQueue.Application;
using SmartQueue.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Service Registration
builder.Services.AddControllers();
builder.Services.AddOpenApi();

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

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

app.UseHttpsRedirection();

app.MapControllers();

app.Run();