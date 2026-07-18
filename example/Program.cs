using System.Text.Json.Serialization;
using BackgroundNinja;
using Microsoft.Extensions.Caching.Memory;
using Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddOpenApi()
    .AddLogging(x=>x.AddConsole())
    .AddSwaggerGen()
    .AddMemoryCache()
    .AddBackgroundWorker(
        new BackgroundOperation("*/2 * * * *", x =>
        {
            x.GetRequiredService<ILogger<BackgroundOperation>>().LogInformation("[{Timestamp}]: Sequential - Every 2 Minutes", DateTime.UtcNow.ToString("s"));
            x.GetRequiredService<IMemoryCache>().IncrementEntry(Counter.SequentialEvery2Minutes);
            return Task.CompletedTask;
        }),
        new BackgroundOperation(TimeSpan.FromSeconds(7), x =>
        {
            x.GetRequiredService<ILogger<BackgroundOperation>>().LogInformation("[{Timestamp}]: Sequential - Every 7 Seconds", DateTime.UtcNow.ToString("s"));
            x.GetRequiredService<IMemoryCache>().IncrementEntry(Counter.SequentialEvery7Seconds);
            return Task.CompletedTask;
        }),
        new BackgroundOperation(TimeSpan.FromSeconds(5), x =>
        {
            x.GetRequiredService<ILogger<BackgroundOperation>>().LogInformation("[{Timestamp}]: Parallel - Every 5 Seconds Instance 1", DateTime.UtcNow.ToString("s"));
            x.GetRequiredService<IMemoryCache>().IncrementEntry(Counter.ParallelEvery5SecondsInstance1);
            return Task.CompletedTask;
        }, RunMode.Parallel),
        new BackgroundOperation(TimeSpan.FromSeconds(5), x =>
        {
            x.GetRequiredService<ILogger<BackgroundOperation>>().LogInformation("[{Timestamp}]: Parallel - Every 5 Seconds Instance 2", DateTime.UtcNow.ToString("s"));
            x.GetRequiredService<IMemoryCache>().IncrementEntry(Counter.ParallelEvery5SecondsInstance2);
            return Task.CompletedTask;
        }, RunMode.Parallel)
    )
    
    //Adding a keyed instance of a worker that you can start and stop on demand via an endpoint
    .AddKeyedBackgroundWorker(1,
        new ("*/30 * * * * *", true, x =>
        {
            x.GetRequiredService<ILogger<BackgroundOperation>>().LogInformation("[{Timestamp}]: Independent - Every 30th Second", DateTime.UtcNow.ToString("s"));
            x.GetRequiredService<IMemoryCache>().IncrementEntry(Counter.IndependentEvery30ThSecond);
            return Task.CompletedTask;
        }, RunMode.Independent),
        new ("28 13 * * *", TimeZoneInfo.FindSystemTimeZoneById("Europe/Sofia"), x =>
        {
            x.GetRequiredService<ILogger<BackgroundOperation>>().LogInformation("[{Timestamp}]: Sequential - 13:28 With Timezone", DateTime.UtcNow.ToString("s"));
            x.GetRequiredService<IMemoryCache>().IncrementEntry(Counter.Sequential1328SofiaTime);
            return Task.CompletedTask;
        })
    )
    .ConfigureHttpJsonOptions(x => x.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Host.ConfigureHostOptions(x =>
    x.BackgroundServiceExceptionBehavior = BackgroundServiceExceptionBehavior.Ignore);

var app = builder.Build();
app.MapOpenApi();

app.UseSwagger()
    .UseSwaggerUI()
    .UseHttpsRedirection();

app.MapDelete("/Workers/{id}", 
        async (int id, IServiceProvider serviceProvider) =>
        {
            BackgroundWorkerService? worker = serviceProvider.GetKeyedService<BackgroundWorkerService>(id);
            if(worker is null) return Results.NotFound();
            await worker.StopAsync(CancellationToken.None);
            return Results.NoContent();
        })
    .WithDescription("Stops a keyed worker registered with the specified id.");

app.MapPost("/Workers/{id}",
        async (int id, IServiceProvider serviceProvider) =>
        {
            BackgroundWorkerService? worker = serviceProvider.GetKeyedService<BackgroundWorkerService>(id);
            if (worker is null) return Results.NotFound();
            await worker.StartAsync(CancellationToken.None);
            return Results.Ok();
        })
    .WithDescription("Starts a keyed worker registered with the specified id.");

app.MapGet("Workers/Counters",
        (IMemoryCache cache) =>
            Results.Ok(Enum.GetValues<Counter>().ToDictionary(x => x, cache.GetIncrementedEntry)))
    .WithDescription("Retrieves the value of a counter with the specified id from the memory cache.");

await app.RunAsync();


namespace Extensions
{
    internal static class ExtensionMethods
    {
        public static void IncrementEntry(this IMemoryCache cache, Counter key)
        {
            cache.TryGetValue(key, out int count);
            count++;
            cache.Set(key, count);
        }

        public static int GetIncrementedEntry(this IMemoryCache cache, Counter key) =>
            cache.TryGetValue(key, out int count) ? count : 0;
    }
}

internal enum Counter
{
    SequentialEvery2Minutes,
    SequentialEvery7Seconds,
    ParallelEvery5SecondsInstance1,
    ParallelEvery5SecondsInstance2,
    IndependentEvery30ThSecond,
    Sequential1328SofiaTime,
}