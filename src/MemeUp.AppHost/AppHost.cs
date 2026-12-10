var builder = DistributedApplication.CreateBuilder(args);

// PostgreSQL with pgvector: one database for app data and embeddings (ADR-0006).
var postgres = builder.AddPostgres("postgres")
    .WithImage("pgvector/pgvector", "pg17")
    .WithDataVolume("memeup-postgres-data")
    .WithLifetime(ContainerLifetime.Persistent);

var db = postgres.AddDatabase("memeup");

var api = builder.AddDotnetProject("api", "../MemeUp.Api")
    .WithReference(db)
    .WaitFor(db)
    .WithHttpHealthCheck("/health");

builder.AddDotnetProject("worker", "../MemeUp.Worker")
    .WithReference(db)
    .WaitFor(db);

builder.AddJavaScriptApp("web", "../web", runScriptName: "start")
    .WithReference(api)
    .WaitFor(api)
    .WithHttpEndpoint(env: "PORT")
    .WithExternalHttpEndpoints();

builder.Build().Run();
