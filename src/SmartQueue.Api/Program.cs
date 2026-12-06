using SmartQueue.Application;
using SmartQueue.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Service Registration
builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

// Middleware Pipeline
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

// Endpoint Mapping
app.MapControllers();

app.Run();