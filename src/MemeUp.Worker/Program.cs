using MemeUp.AI.Routing;
using MemeUp.Core.Grading;
using MemeUp.Core.Memes.Pipeline;
using MemeUp.Core.Persistence;
using MemeUp.Worker;

var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();
builder.AddMemeUpDatabase();
builder.AddMemeUpAI();
builder.Services.AddMemePipeline(builder.Configuration);

builder.Services.AddHostedService<PipelineWorker>();
builder.Services.AddScoped<GradeCacheCleanup>();
builder.Services.AddHostedService<GradeCacheCleanupWorker>();

var host = builder.Build();
host.Run();
