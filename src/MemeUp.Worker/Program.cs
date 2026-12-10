using MemeUp.Worker;

var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();
builder.AddNpgsqlDataSource("memeup");

builder.Services.AddHostedService<PipelineWorker>();

var host = builder.Build();
host.Run();
