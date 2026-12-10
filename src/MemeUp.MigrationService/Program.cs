using MemeUp.Core.Accounts;
using MemeUp.Core.Persistence;
using MemeUp.MigrationService;

var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();
builder.AddMemeUpDatabase();
builder.Services.AddMemeUpIdentityCore();

builder.Services.AddHostedService<MigrationWorker>();
builder.Services.AddOpenTelemetry().WithTracing(t => t.AddSource(MigrationWorker.ActivitySourceName));

builder.Build().Run();
