using BackgroundNinja;
using BackgroundNinjaTests.Fixtures;
using Cronos;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace BackgroundNinjaTests;

public class BackgroundWorkerServiceTests(WorkerTestsFixture fixture)
{
    [Theory]
    [InlineData(RunMode.Independent)]
    [InlineData(RunMode.Parallel)]
    [InlineData(RunMode.Sequential)]
    public async Task ExecuteAsync_SingleRunModeOperations_ShouldRunToSchedule(RunMode mode)
    {
        // Arrange
        
        string cron40 = "*/40 * * * * *";
        int exactTimestampDelayMs = 60030;
        
        DateTimeOffset exactTimestamp = DateTimeOffset.UtcNow
            .Truncate(TimeSpan.TicksPerSecond)
            .AddMilliseconds(exactTimestampDelayMs);
        
        string cronExactTimestamp = $"{exactTimestamp.Minute} {exactTimestamp.Hour} * * *";
        
        fixture.ServiceCollection
            .AddBackgroundWorker(
                new(TimeSpan.FromSeconds(10), x =>
                {
                    x.GetRequiredService<IMemoryCache>().AddOccurence(TestUtilities.GetCacheKey(mode, "10"));
                    return Task.CompletedTask;
                }, mode),
                new(cron40, true, x =>
                {
                    x.GetRequiredService<IMemoryCache>().AddOccurence(TestUtilities.GetCacheKey(mode, "40"));
                    return Task.CompletedTask;
                }, mode),
                new(cronExactTimestamp, x =>
                {
                    x.GetRequiredService<IMemoryCache>().AddOccurence(TestUtilities.GetCacheKey(mode, "Exact"));
                    return Task.CompletedTask;
                }, mode));
        
        ServiceProvider serviceProvider = fixture.ServiceCollection.BuildServiceProvider();
        IHostedService? worker = serviceProvider.GetService<IHostedService>();
        
        DateTimeOffset startTime = DateTimeOffset.UtcNow;
        DateTimeOffset endTime = DateTimeOffset.UtcNow;
        
        if (worker is not null)
        {
            await worker.StartAsync(CancellationToken.None);
            startTime = DateTimeOffset.UtcNow;
            await Task.Delay(TimeSpan.FromMilliseconds(exactTimestampDelayMs), CancellationToken.None);
            await worker.StopAsync(CancellationToken.None);
            endTime = DateTimeOffset.UtcNow;
        }
        
        //Assert
        
        Assert.NotNull(worker);
        IMemoryCache? memoryCache = serviceProvider.GetService<IMemoryCache>();
        Assert.NotNull(memoryCache);
        
        List<DateTimeOffset> occurrences10 = memoryCache.GetOccurrences(TestUtilities.GetCacheKey(mode, "10"));

        for(int i = 0; i<occurrences10.Count; i++)
        {
            if (i < occurrences10.Count - 1)
            {
                Assert.True(Math.Abs((occurrences10[i+1] - occurrences10[i]).TotalSeconds - 10) < 1);
            }
        }
        
        List<DateTimeOffset> occurrences40 = memoryCache.GetOccurrences(TestUtilities.GetCacheKey(mode, "40"));
        List<DateTimeOffset> expectedOccurrences40 = CronExpression
            .Parse(cron40, CronFormat.IncludeSeconds)
            .GetOccurrences(startTime, endTime, TimeZoneInfo.Utc)
            .ToList();

        Assert.True(occurrences40.AreActualAlignedWithExpectedOccurrences(expectedOccurrences40));
        
        List<DateTimeOffset> occurrencesExactMinute =
            memoryCache.GetOccurrences(TestUtilities.GetCacheKey(mode, "Exact"));
        
        List<DateTimeOffset> expectedOccurrencesExactMinute = CronExpression
            .Parse(cronExactTimestamp)
            .GetOccurrences(startTime, endTime, TimeZoneInfo.Utc)
            .ToList();

        Assert.True(occurrencesExactMinute.AreActualAlignedWithExpectedOccurrences(expectedOccurrencesExactMinute));

    }
    
    [Fact]
    public async Task ExecuteAsync_MixedRunModeOperations_ShouldRunToSchedule()
    {
        // Arrange
        
        string cronEveryMinute = "*/1 * * * *";
        string cronEach10Seconds = "*/10 * * * * *";
        int exactTimestampDelayMs = 90030;
        
        DateTimeOffset exactTimestamp = DateTimeOffset.UtcNow
            .Truncate(TimeSpan.TicksPerSecond)
            .AddMilliseconds(exactTimestampDelayMs);
        
        string cronExactMinute = $"{exactTimestamp.Minute} {exactTimestamp.Hour} * * *";
        
        fixture.ServiceCollection
            .AddBackgroundWorker(
                new(TimeSpan.FromSeconds(15), x =>
                {
                    x.GetRequiredService<IMemoryCache>().AddOccurence(TestUtilities.GetCacheKey(RunMode.Independent, "15"));
                    return Task.CompletedTask;
                }, RunMode.Independent),
                new(cronEveryMinute, x =>
                {
                    x.GetRequiredService<IMemoryCache>().AddOccurence(TestUtilities.GetCacheKey(RunMode.Parallel, "Every Minute"));
                    return Task.CompletedTask;
                }, RunMode.Parallel),
                new(cronExactMinute, x =>
                {
                    x.GetRequiredService<IMemoryCache>().AddOccurence(TestUtilities.GetCacheKey(RunMode.Sequential, "Minute"));
                    return Task.CompletedTask;
                }, RunMode.Sequential),
                new(cronEach10Seconds, true, x =>
                {
                    x.GetRequiredService<IMemoryCache>().AddOccurence(TestUtilities.GetCacheKey(RunMode.Sequential, "Each 10 Seconds"));
                    return Task.CompletedTask;
                }, RunMode.Sequential));
        
        ServiceProvider serviceProvider = fixture.ServiceCollection.BuildServiceProvider();
        IHostedService? worker = serviceProvider.GetService<IHostedService>();
        
        DateTimeOffset startTime = DateTimeOffset.UtcNow;
        DateTimeOffset endTime = DateTimeOffset.UtcNow;
        
        if (worker is not null)
        {
            await worker.StartAsync(CancellationToken.None);
            startTime = DateTimeOffset.UtcNow;
            await Task.Delay(TimeSpan.FromMilliseconds(exactTimestampDelayMs), CancellationToken.None);
            await worker.StopAsync(CancellationToken.None);
            endTime = DateTimeOffset.UtcNow;
        }
        
        //Assert
        
        Assert.NotNull(worker);
        IMemoryCache? memoryCache = serviceProvider.GetService<IMemoryCache>();
        Assert.NotNull(memoryCache);
        
        List<DateTimeOffset> occurrences15 = memoryCache.GetOccurrences(TestUtilities.GetCacheKey(RunMode.Independent, "15"));
        
        for(int i = 0; i<occurrences15.Count; i++)
        {
            if (i < occurrences15.Count - 1)
            {
                Assert.True(Math.Abs((occurrences15[i+1] - occurrences15[i]).TotalSeconds - 15) < 1);
            }
        }
        
        List<DateTimeOffset> occurrencesEveryMinute = memoryCache.GetOccurrences(TestUtilities.GetCacheKey(RunMode.Parallel,"Every Minute"));
        List<DateTimeOffset> expectedOccurrencesEveryMinute = CronExpression
            .Parse(cronEveryMinute)
            .GetOccurrences(startTime, endTime, TimeZoneInfo.Utc)
            .ToList();

        Assert.True(occurrencesEveryMinute.AreActualAlignedWithExpectedOccurrences(expectedOccurrencesEveryMinute));
        
        List<DateTimeOffset> occurrencesExactMinute = memoryCache.GetOccurrences(TestUtilities.GetCacheKey(RunMode.Sequential, "Minute"));
        List<DateTimeOffset> expectedOccurrencesExactMinute = CronExpression
            .Parse(cronExactMinute)
            .GetOccurrences(startTime, endTime, TimeZoneInfo.Utc)
            .ToList();

        Assert.True(occurrencesExactMinute.AreActualAlignedWithExpectedOccurrences(expectedOccurrencesExactMinute));
        
        List<DateTimeOffset> occurrencesEach10Seconds = memoryCache.GetOccurrences(TestUtilities.GetCacheKey(RunMode.Sequential, "Each 10 Seconds"));
        List<DateTimeOffset> expectedOccurrencesEach10Seconds = CronExpression
            .Parse(cronEach10Seconds, CronFormat.IncludeSeconds)
            .GetOccurrences(startTime, endTime, TimeZoneInfo.Utc)
            .ToList();

        Assert.True(occurrencesEach10Seconds.AreActualAlignedWithExpectedOccurrences(expectedOccurrencesEach10Seconds));

    }
}

internal static class TestUtilities
{
    internal static string GetCacheKey(RunMode mode, string key)
        => string.Concat(mode, key);
    
    internal static void AddOccurence(this IMemoryCache cache, string key)
    {
        cache.TryGetValue(key, out List<DateTimeOffset>? occurrences);
        occurrences ??= new List<DateTimeOffset>();
        occurrences.Add(DateTimeOffset.UtcNow);
        cache.Set(key, occurrences);
    }

    internal static List<DateTimeOffset> GetOccurrences(this IMemoryCache cache, string key) =>
        cache.TryGetValue(key, out List<DateTimeOffset>? occurrences) ? occurrences ?? new() : new ();
    
    internal static DateTimeOffset Truncate(this DateTimeOffset date, long resolution)
    {
        return new DateTimeOffset(date.Ticks - date.Ticks % resolution, TimeSpan.Zero);
    }

    internal static bool AreActualAlignedWithExpectedOccurrences(
        this List<DateTimeOffset> actualOccurrences,
        List<DateTimeOffset> expectedOccurrences)
        => actualOccurrences.TrueForAll(x => 
            expectedOccurrences.Any(y => Math.Abs((x - y).Seconds) < 1));
}