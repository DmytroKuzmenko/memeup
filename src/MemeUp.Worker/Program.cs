using MemeUp.AI.Routing;
using MemeUp.Core.Memes.Pipeline;
using MemeUp.Core.Persistence;
using MemeUp.Worker;

var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();
builder.AddMemeUpDatabase();
builder.AddMemeUpAI();
builder.Services.AddMemePipeline(builder.Configuration);

builder.Services.AddHostedService<PipelineWorker>();

var host = builder.Build();
host.Run();
