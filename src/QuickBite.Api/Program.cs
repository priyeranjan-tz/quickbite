using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using QuickBite.Api.Infrastructure;
using QuickBite.Application;
using QuickBite.Infrastructure;
using QuickBite.Infrastructure.Persistence;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
        // Enums travel as readable strings ("MainCourse", "Placed"); numbers are rejected.
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// Storefront spec FR-24: the Angular app runs on another origin. Only the configured origins are allowed;
// with none configured no cross-origin access is granted.
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
{
    if (allowedOrigins.Length > 0)
        policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod();
}));

builder.Services.AddApplication(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

// CORS runs outside the exception handler so preflights are answered before anything else; the handler
// re-applies the policy itself because handling an exception clears the response headers.
app.UseCors();
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.MapControllers();

// Fresh-clone experience: apply migrations and (optionally) seed sample data before serving traffic.
await DatabaseInitializer.InitializeAsync(app.Services, app.Services.GetRequiredService<IOptions<DatabaseOptions>>().Value);

app.Run();

// Makes the entry point visible to WebApplicationFactory in the integration tests.
public partial class Program;

