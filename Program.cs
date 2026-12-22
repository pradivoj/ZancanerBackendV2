using Microsoft.OpenApi.Models;
using Microsoft.OpenApi.Models;
using BackendV2.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers();

// Add CORS policy to allow Swagger UI to call the API during development
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

// Register DbLogService and IDbLogService
builder.Services.AddScoped<IDbLogService, DbLogService>();

// Register TOTVS Data Sync Service
builder.Services.AddScoped<ITOTVSDataSyncService, TOTVSDataSyncService>();

// Register IHttpClientFactory
builder.Services.AddHttpClient();

// Register Health Checks
builder.Services.AddHealthChecks()
    .AddCheck<TOTVSApiHealthCheck>("totvs_api", tags: new[] { "totvs", "external" });

// Register recurring hosted services
builder.Services.AddHostedService<RecurringHostedService>();
builder.Services.AddHostedService<TotvsRecurringHostedService>();

// Add Swagger/OpenAPI
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "BackendV2 API", Version = "v1" });

    // Include XML comments if available
    var xmlFile = System.IO.Path.ChangeExtension(System.Reflection.Assembly.GetExecutingAssembly().Location, ".xml");
    if (System.IO.File.Exists(xmlFile)) c.IncludeXmlComments(xmlFile);
});

var app = builder.Build();

// Configure the HTTP request pipeline.
var enableSwaggerInProduction = builder.Configuration.GetValue<bool>("Swagger:EnableInProduction");
if (app.Environment.IsDevelopment() || enableSwaggerInProduction)
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "BackendV2 API v1"));
}

app.UseHttpsRedirection();

// Enable CORS
app.UseCors("AllowAll");

app.UseAuthorization();

// Map health check endpoints
app.MapHealthChecks("/health");
app.MapHealthChecks("/health/totvs", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = (check) => check.Tags.Contains("totvs")
});

app.MapControllers();
app.Run();
