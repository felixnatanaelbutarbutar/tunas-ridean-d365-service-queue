using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using TunasRidean.ServiceQueue.Host.Data;
using TunasRidean.ServiceQueue.Host.Hubs;
using TunasRidean.ServiceQueue.Host.Jobs;
using TunasRidean.ServiceQueue.Host.Middleware;
using TunasRidean.ServiceQueue.Host.Services;
using TunasRidean.ServiceQueue.MockIdmsApi.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new()
    {
        Title = "Tunas Ridean Dynamics 365 Service Queue Runtime & Mock IDMS API",
        Version = "v1",
        Description = "Local Microsoft Dynamics 365 Dataverse-compatible Custom APIs, Operational Endpoints, Monitor TV Feed, and Embedded Mock IDMS."
    });
});

var dataDir = Path.Combine(builder.Environment.ContentRootPath, "App_Data");
Directory.CreateDirectory(dataDir);
var connStr = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? $"Data Source={Path.Combine(dataDir, "servicequeue.db")}";

builder.Services.AddDbContext<ServiceQueueDbContext>(opt => opt.UseSqlite(connStr));
builder.Services.AddSignalR();
builder.Services.AddHttpClient("IdmsClient", c => c.Timeout = TimeSpan.FromSeconds(8));
builder.Services.AddSingleton<MockIdmsStore>();
builder.Services.AddSingleton<IIdmsGateway, HybridIdmsGateway>();
builder.Services.AddScoped<ServiceQueueManager>();
builder.Services.AddHostedService<QueueMaintenanceHostedService>();
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.SetIsOriginAllowed(_ => true).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ServiceQueueDbContext>();
    await DbSeeder.SeedAsync(db);
}

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseCors();
app.UseSwagger();
app.UseSwaggerUI();

// Serve Dual-Mode D365 WebResources (supports both local dev relative folder and Docker container ./WebResources)
var containerWebResources = Path.Combine(builder.Environment.ContentRootPath, "WebResources");
var devWebResources = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "..", "TunasRidean.ServiceQueue.WebResources"));
var webResourcesPath = Directory.Exists(containerWebResources) ? containerWebResources : devWebResources;
if (Directory.Exists(webResourcesPath))
{
    var fileProvider = new PhysicalFileProvider(webResourcesPath);
    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = fileProvider });
    app.UseStaticFiles(new StaticFileOptions { FileProvider = fileProvider });
}

app.MapControllers();
app.MapHub<QueueHub>("/hubs/queue");

app.Run();

public partial class Program { }
