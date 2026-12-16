var builder = DistributedApplication.CreateBuilder(args);

// PostgreSQL with pgvector: one database for app data and embeddings (ADR-0006).
var postgres = builder.AddPostgres("postgres")
    .WithImage("pgvector/pgvector", "pg17")
    .WithDataVolume("memeup-postgres-data")
    .WithLifetime(ContainerLifetime.Persistent);

var db = postgres.AddDatabase("memeup");

// API (uploads) and Worker (Pipeline) must see the same media folder.
var mediaRoot = Path.GetFullPath(Path.Combine(builder.AppHostDirectory, "..", "..", ".media"));

// Applies migrations (and the dev seed), then exits. Everything else waits for it.
var migrations = builder.AddDotnetProject("migrations", "../MemeUp.MigrationService")
    .WithReference(db)
    .WaitFor(db);

var api = builder.AddDotnetProject("api", "../MemeUp.Api")
    .WithReference(db)
    .WithEnvironment("Media__RootPath", mediaRoot)
    .WaitForCompletion(migrations)
    .WithHttpHealthCheck("/health");

builder.AddDotnetProject("worker", "../MemeUp.Worker")
    .WithReference(db)
    .WithEnvironment("Media__RootPath", mediaRoot)
    .WaitForCompletion(migrations);

builder.AddJavaScriptApp("web", "../web", runScriptName: "start")
    .WithReference(api)
    .WaitFor(api)
    .WithHttpEndpoint(env: "PORT")
    .WithExternalHttpEndpoints();

builder.Build().Run();
