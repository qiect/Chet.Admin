using Chet.Admin.Application;
using Chet.Admin.Application.Configuration;
using Chet.Admin.Infrastructure;
using Chet.Admin.Worker;

var builder = Host.CreateApplicationBuilder(args);

var appSettings = builder.Configuration.GetSection("AppSettings").Get<AppSettings>() ?? new AppSettings();
builder.Services.AddSingleton(appSettings);

Directory.CreateDirectory(Path.Combine(Directory.GetCurrentDirectory(), "data"));

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration, appSettings);

builder.Services.Configure<AuditCleanupOptions>(builder.Configuration.GetSection("Worker:AuditCleanup"));
builder.Services.AddHostedService<AuditCleanupWorker>();

var host = builder.Build();
await host.RunAsync();
