using Cronos;

namespace BackgroundNinja;

internal class ScheduledOperation : BackgroundOperation
{
    internal bool ShouldRun { get; set; }
    internal DateTimeOffset NextRun { get; set; }
    internal DateTimeOffset LastRun { get; set; }

    private readonly TimeProvider _timeProvider;

    internal ScheduledOperation(BackgroundOperation operation, TimeProvider timeProvider) : base(operation)
    {
        _timeProvider = timeProvider;
        LastRun = _timeProvider.GetUtcNow();
        CalculateNextRun();
    }
    internal void CalculateNextRun()
    {
        if (CycleSpan is not null)
        {
            NextRun = LastRun + (CycleSpan ?? TimeSpan.Zero);
        }

        if (Cron is null)
            return;
        
        CronExpression cron = CronExpression.Parse(Cron, CronHasSeconds ? CronFormat.IncludeSeconds: CronFormat.Standard);
        NextRun = cron.GetNextOccurrence(_timeProvider.GetUtcNow(), CronTimeZone) ?? DateTimeOffset.MaxValue;
            
        //Occasionally, we might run into a millisecond difference issue that causes
        //the Cronos to return the occurence which is one behind the one we are
        //interested in. Since the minimum level of precision is seconds, not
        //milliseconds, we do the check below to catch these cases and use the
        //right occurence.
            
        if ((NextRun - LastRun).TotalSeconds <= 1)
        {
            NextRun = cron.GetNextOccurrence(NextRun, CronTimeZone) ?? DateTimeOffset.MaxValue;
        }
    }
}